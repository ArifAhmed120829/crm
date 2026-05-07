using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace CRM.Application.Services
{
    /// <summary>
    /// Subscribes to the Redis crm.notifications channel and dispatches each
    /// {LogId, Type} token to INotificationProcessor within a fresh DI scope.
    ///
    /// Crash-safe: any Pending logs not processed here will be recovered by
    /// NotificationRetryWorker on the next poll cycle.
    /// </summary>
    public class RedisNotificationSubscriberService : BackgroundService
    {
        private const string Channel = "crm.notifications";

        private readonly IConnectionMultiplexer _redis;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<RedisNotificationSubscriberService> _logger;

        public RedisNotificationSubscriberService(
            IConnectionMultiplexer redis,
            IServiceScopeFactory scopeFactory,
            ILogger<RedisNotificationSubscriberService> logger)
        {
            _redis = redis;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("RedisNotificationSubscriberService starting. Subscribing to channel {Channel}.", Channel);

            var subscriber = _redis.GetSubscriber();

            await subscriber.SubscribeAsync(Channel, async (channel, message) =>
            {
                if (stoppingToken.IsCancellationRequested)
                    return;

                NotificationMessageDto? messageData = null;

                try
                {
                    messageData = JsonSerializer.Deserialize<NotificationMessageDto>(
                        message.ToString(),
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex,
                        "Failed to deserialize Redis notification message. Raw content: {RawMessage}",
                        message.ToString());
                    return; // Do not crash the subscriber loop
                }

                if (messageData == null || messageData.LogId == Guid.Empty)
                {
                    _logger.LogError(
                        "Received malformed notification message (null or empty LogId). Raw content: {RawMessage}",
                        message.ToString());
                    return;
                }

                _logger.LogInformation(
                    "Received notification message for LogId={LogId} (type={Type}) from channel {Channel}.",
                    messageData.LogId, messageData.Type, Channel);

                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var processor = scope.ServiceProvider.GetRequiredService<INotificationProcessor>();
                    await processor.ProcessAsync(messageData.LogId, messageData.Type, string.Empty);
                }
                catch (Exception ex)
                {
                    // Do NOT crash the subscriber loop — the retry worker will recover this log.
                    _logger.LogError(ex,
                        "Error processing notification LogId={LogId}. It will be retried by the retry worker.",
                        messageData.LogId);
                }
            });

            // Keep the hosted service alive until the app shuts down.
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }

            _logger.LogInformation("RedisNotificationSubscriberService stopping.");
        }

        private sealed class NotificationMessageDto
        {
            public Guid LogId { get; set; }
            public string Type { get; set; } = string.Empty;
        }
    }
}
