using CRM.Core.Models;

namespace CRM.Application.Services
{
    /// <summary>
    /// Central notification service for all CRM notification types.
    /// Handles InApp, Push, and Email channels.
    /// </summary>
    public interface ICrmNotificationService
    {
        // ── Core notification creation ──
        Task CreateNotificationAsync(
            Guid userId, Guid companyId,
            string title, string message,
            string type, string category,
            string channels = "InApp",           // "InApp", "InApp,Push", "InApp,Push,Email"
            Guid? relatedEntityId = null,
            string? actionUrl = null,
            DateTime? scheduledAt = null);

        // ── Convenience methods for each notification scenario ──

        /// <summary>1. Lead/Activity expiring in 30 min (Push + Email + InApp)</summary>
        Task NotifyActivityExpiringSoonAsync(Guid activityId, string activityType, string activitySubject, Guid leadId, Guid userId, Guid companyId);

        /// <summary>2. Pending approval / Reject (InApp)</summary>
        Task NotifyApprovalStatusAsync(Guid leadId, string leadName, string status, string reason, Guid userId, Guid companyId);
        Task NotifyPendingApprovalActionAsync(Guid activityId, string category, string type, bool isApproved, string message, Guid userId, Guid companyId);
        Task NotifyReviewRequiredAsync(Guid activityId, string activityType, string activityName, string sdrName, Guid? leadId, Guid companyId);

        /// <summary>3. Weekly activity summary for admin (Email + InApp)</summary>
        Task SendWeeklyActivitySummaryAsync(Guid companyId);

        /// <summary>4. Stage change (InApp) — notifies both SDR and Admin</summary>
        Task NotifyStageChangeAsync(Guid leadId, string leadName, string fromStage, string toStage, Guid sdrUserId, Guid companyId);

        /// <summary>5. Lead turns HOT (InApp + Email) — notifies both SDR and Admin</summary>
        Task NotifyLeadTurnedHotAsync(Guid leadId, string leadName, Guid sdrUserId, Guid companyId);

        /// <summary>6. No activity under lead for 3-5 days (InApp)</summary>
        Task NotifyInactiveLeadAsync(Guid leadId, string leadName, int inactiveDays, Guid userId, Guid companyId);

        /// <summary>7. Deal closed win/lose (InApp) — notifies both SDR and Admin</summary>
        Task NotifyDealClosedAsync(Guid dealId, string dealSubject, bool isWin, Guid leadId, Guid sdrUserId, Guid companyId);

        /// <summary>8. Task completed (InApp + Push) — notifies Admin</summary>
        Task NotifyTaskCompletedAsync(Guid taskId, string taskName, string completedByName, Guid leadId, Guid companyId);

        /// <summary>9. Task/Lead deadline missed (InApp — RED priority)</summary>
        Task NotifyDeadlineMissedAsync(Guid entityId, string entityType, string entityName, Guid leadId, Guid userId, Guid companyId);

        /// <summary>10. Upcoming meeting in 20 min (Push + InApp)</summary>
        Task NotifyUpcomingMeetingAsync(Guid meetingId, string meetingSubject, Guid leadId, Guid userId, Guid companyId);

        /// <summary>11. Activity comment added (InApp) - notifies counterpart (SDR/Admin)</summary>
        Task NotifyCommentAddedAsync(Guid activityId, string activityType, string activityName, string senderName, string senderRole, Guid leadId, Guid companyId);

        /// <summary>12. Inactive lead monthly report (Email + InApp)</summary>
        Task SendMonthlyInactiveLeadReportAsync(Guid companyId);
    }
}
