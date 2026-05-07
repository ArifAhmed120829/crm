using System;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace CRM.Application.Services
{
    /// <summary>
    /// Publishes a lightweight {LogId, Type} token to the Redis crm.notifications channel.
    /// Swallows Redis failures so the caller is never blocked — the NotificationRetryWorker
    /// will recover any Pending logs that were not delivered.
    /// </summary>
    public class RedisNotificationPublisher : INotificationPublisher
    {
        private const string Channel = "crm.notifications";

        private readonly IConnectionMultiplexer _redis;
        private readonly ILogger<RedisNotificationPublisher> _logger;

        public RedisNotificationPublisher(
            IConnectionMultiplexer redis,
            ILogger<RedisNotificationPublisher> logger)
        {
            _redis = redis;
            _logger = logger;
        }

        public async Task PublishAsync(Guid logId, string type)
        {
            var messageJson = JsonSerializer.Serialize(new { LogId = logId, Type = type });

            try
            {
                var db = _redis.GetDatabase();
                await db.PublishAsync(Channel, messageJson);
                _logger.LogInformation(
                    "Published notification {LogId} (type={Type}) to Redis channel {Channel}",
                    logId, type, Channel);
            }
            catch (Exception ex)
            {
                // Do NOT rethrow — the log is already Pending in the DB and will be retried.
                _logger.LogError(ex,
                    "Failed to publish notification {LogId} to Redis channel {Channel}. It will be retried by the retry worker.",
                    logId, Channel);
            }
        }
    }
}
