using System;
using System.Text.Json;
using System.Threading.Tasks;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Services
{
    /// <summary>
    /// Redis-backed implementation of ICrmNotificationService.
    /// Every call persists a NotificationLog to the DB first (source of truth),
    /// then publishes a lightweight {LogId, Type} token to Redis.
    /// If Redis is unavailable the log stays Pending and the retry worker recovers it.
    /// </summary>
    public class RedisCrmNotificationService : ICrmNotificationService
    {
        private readonly AppDbContext _context;
        private readonly INotificationPublisher _publisher;
        private readonly ILogger<RedisCrmNotificationService> _logger;

        public RedisCrmNotificationService(
            AppDbContext context,
            INotificationPublisher publisher,
            ILogger<RedisCrmNotificationService> logger)
        {
            _context = context;
            _publisher = publisher;
            _logger = logger;
        }

        /// <summary>
        /// Persists the notification intent to the DB, then fires the Redis token.
        /// DB write failure propagates to the caller; Redis failure is swallowed.
        /// </summary>
        private async Task PublishMethodCallAsync(string methodName, object arguments)
        {
            var logEntry = new NotificationLog
            {
                Id = Guid.NewGuid(),
                Type = methodName,
                Payload = JsonSerializer.Serialize(arguments),
                Status = "Pending",
                CreatedAt = DateTime.UtcNow
            };

            // DB write is the source of truth — if this fails, propagate to caller.
            _context.NotificationLogs.Add(logEntry);
            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Persisted NotificationLog {LogId} (type={Type}) to database",
                logEntry.Id, methodName);

            // Redis publish is best-effort — failure is logged and swallowed.
            await _publisher.PublishAsync(logEntry.Id, methodName);
        }

        public Task CreateNotificationAsync(Guid userId, Guid companyId, string title, string message, string type, string category, string channels = "InApp", Guid? relatedEntityId = null, string? actionUrl = null, DateTime? scheduledAt = null)
            => PublishMethodCallAsync(nameof(CreateNotificationAsync), new { userId, companyId, title, message, type, category, channels, relatedEntityId, actionUrl, scheduledAt });

        public Task NotifyActivityExpiringSoonAsync(Guid activityId, string activityType, string activitySubject, Guid leadId, Guid userId, Guid companyId)
            => PublishMethodCallAsync(nameof(NotifyActivityExpiringSoonAsync), new { activityId, activityType, activitySubject, leadId, userId, companyId });

        public Task NotifyApprovalStatusAsync(Guid leadId, string leadName, string status, string reason, Guid userId, Guid companyId)
            => PublishMethodCallAsync(nameof(NotifyApprovalStatusAsync), new { leadId, leadName, status, reason, userId, companyId });

        public Task NotifyPendingApprovalActionAsync(Guid activityId, string category, string type, bool isApproved, string message, Guid userId, Guid companyId)
            => PublishMethodCallAsync(nameof(NotifyPendingApprovalActionAsync), new { activityId, category, type, isApproved, message, userId, companyId });

        public Task NotifyReviewRequiredAsync(Guid activityId, string activityType, string activityName, string sdrName, Guid? leadId, Guid companyId)
            => PublishMethodCallAsync(nameof(NotifyReviewRequiredAsync), new { activityId, activityType, activityName, sdrName, leadId, companyId });

        public Task SendWeeklyActivitySummaryAsync(Guid companyId)
            => PublishMethodCallAsync(nameof(SendWeeklyActivitySummaryAsync), new { companyId });

        public Task NotifyStageChangeAsync(Guid leadId, string leadName, string fromStage, string toStage, Guid sdrUserId, Guid companyId)
            => PublishMethodCallAsync(nameof(NotifyStageChangeAsync), new { leadId, leadName, fromStage, toStage, sdrUserId, companyId });

        public Task NotifyLeadTurnedHotAsync(Guid leadId, string leadName, Guid sdrUserId, Guid companyId)
            => PublishMethodCallAsync(nameof(NotifyLeadTurnedHotAsync), new { leadId, leadName, sdrUserId, companyId });

        public Task NotifyInactiveLeadAsync(Guid leadId, string leadName, int inactiveDays, Guid userId, Guid companyId)
            => PublishMethodCallAsync(nameof(NotifyInactiveLeadAsync), new { leadId, leadName, inactiveDays, userId, companyId });

        public Task NotifyDealClosedAsync(Guid dealId, string dealSubject, bool isWin, Guid leadId, Guid sdrUserId, Guid companyId)
            => PublishMethodCallAsync(nameof(NotifyDealClosedAsync), new { dealId, dealSubject, isWin, leadId, sdrUserId, companyId });

        public Task NotifyTaskCompletedAsync(Guid taskId, string taskName, string completedByName, Guid leadId, Guid companyId)
            => PublishMethodCallAsync(nameof(NotifyTaskCompletedAsync), new { taskId, taskName, completedByName, leadId, companyId });

        public Task NotifyDeadlineMissedAsync(Guid entityId, string entityType, string entityName, Guid leadId, Guid userId, Guid companyId)
            => PublishMethodCallAsync(nameof(NotifyDeadlineMissedAsync), new { entityId, entityType, entityName, leadId, userId, companyId });

        public Task NotifyUpcomingMeetingAsync(Guid meetingId, string meetingSubject, Guid leadId, Guid userId, Guid companyId)
            => PublishMethodCallAsync(nameof(NotifyUpcomingMeetingAsync), new { meetingId, meetingSubject, leadId, userId, companyId });

        public Task NotifyCommentAddedAsync(Guid activityId, string activityType, string activityName, string senderName, string senderRole, Guid leadId, Guid companyId)
            => PublishMethodCallAsync(nameof(NotifyCommentAddedAsync), new { activityId, activityType, activityName, senderName, senderRole, leadId, companyId });

        public Task SendMonthlyInactiveLeadReportAsync(Guid companyId)
            => PublishMethodCallAsync(nameof(SendMonthlyInactiveLeadReportAsync), new { companyId });
    }
}
