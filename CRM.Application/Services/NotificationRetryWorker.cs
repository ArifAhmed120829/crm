using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Services
{
    /// <summary>
    /// Background worker that recovers Pending and Failed NotificationLog entries.
    ///
    /// Eligibility rules (exponential backoff):
    ///   - Pending:  CreatedAt older than 2^RetryCount minutes ago
    ///   - Failed:   RetryCount &lt; MaxRetries
    ///
    /// This ensures a log with RetryCount=0 is eligible after 1 min,
    /// RetryCount=1 after 2 min, RetryCount=2 after 4 min, etc.
    /// </summary>
    public class NotificationRetryWorker : BackgroundService
    {
        private const int MaxRetries = 5;
        private const int BatchSize = 50;
        private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<NotificationRetryWorker> _logger;

        public NotificationRetryWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<NotificationRetryWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("NotificationRetryWorker starting.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ProcessRetryQueueAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Unhandled error in NotificationRetryWorker poll cycle. Will retry next cycle.");
                }

                await Task.Delay(PollInterval, stoppingToken);
            }
        }

        private async Task ProcessRetryQueueAsync(CancellationToken stoppingToken)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var processor = scope.ServiceProvider.GetRequiredService<INotificationProcessor>();

            var now = DateTime.UtcNow;

            // Load candidates: Pending (any retry count) or Failed (under max retries).
            // We apply the exponential backoff threshold per-record after loading.
            var candidates = await context.NotificationLogs
                .Where(n =>
                    (n.Status == "Pending") ||
                    (n.Status == "Failed" && n.RetryCount < MaxRetries))
                .OrderBy(n => n.CreatedAt)
                .Take(BatchSize)
                .ToListAsync(stoppingToken);

            // Apply exponential backoff filter: eligible if age >= 2^RetryCount minutes
            var eligible = candidates
                .Where(n => now - n.CreatedAt >= TimeSpan.FromMinutes(Math.Pow(2, n.RetryCount)))
                .ToList();

            if (!eligible.Any())
                return;

            _logger.LogInformation(
                "NotificationRetryWorker found {Count} eligible notification log(s) to retry.",
                eligible.Count);

            foreach (var log in eligible)
            {
                if (stoppingToken.IsCancellationRequested)
                    break;

                try
                {
                    await processor.ProcessAsync(log.Id, log.Type, log.Payload);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex,
                        "Retry attempt {RetryCount} failed for NotificationLog {LogId}.",
                        log.RetryCount + 1, log.Id);
                }
            }
        }
    }
}
