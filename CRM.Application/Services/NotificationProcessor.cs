using System;
using System.Text.Json;
using System.Threading.Tasks;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Services
{
    public class NotificationProcessor : INotificationProcessor
    {
        private readonly AppDbContext _context;
        private readonly CrmNotificationService _innerService;
        private readonly ILogger<NotificationProcessor> _logger;

        public NotificationProcessor(
            AppDbContext context,
            CrmNotificationService innerService,
            ILogger<NotificationProcessor> logger)
        {
            _context = context;
            _innerService = innerService;
            _logger = logger;
        }

        public async Task ProcessAsync(Guid logId, string type, string payloadJsonFallback)
        {
            _logger.LogInformation($"Processing notification log: {logId}");

            var logEntry = await _context.NotificationLogs.FirstOrDefaultAsync(n => n.Id == logId);
            
            if (logEntry == null)
            {
                _logger.LogWarning($"Notification log {logId} not found.");
                return;
            }

            if (logEntry.Status == "Processed")
            {
                _logger.LogInformation($"Notification log {logId} is already processed. Skipping.");
                return;
            }

            try
            {
                await InvokeMethodAsync(logEntry.Type, logEntry.Payload);

                logEntry.Status = "Processed";
                logEntry.ProcessedAt = DateTime.UtcNow;
                logEntry.ErrorMessage = null;
                await _context.SaveChangesAsync();
                
                _logger.LogInformation($"Successfully processed notification {logId}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to process notification {logId}");
                logEntry.Status = "Failed";
                logEntry.RetryCount++;
                logEntry.ErrorMessage = ex.Message;
                await _context.SaveChangesAsync();
                throw;
            }
        }

        private async Task InvokeMethodAsync(string methodName, string payloadJson)
        {
            using var doc = JsonDocument.Parse(payloadJson);
            var root = doc.RootElement;

            switch (methodName)
            {
                case nameof(CrmNotificationService.CreateNotificationAsync):
                    await _innerService.CreateNotificationAsync(
                        GetGuid(root, "userId"), GetGuid(root, "companyId"),
                        GetString(root, "title"), GetString(root, "message"),
                        GetString(root, "type"), GetString(root, "category"),
                        GetString(root, "channels", "InApp"), GetNullableGuid(root, "relatedEntityId"),
                        GetString(root, "actionUrl"), GetNullableDateTime(root, "scheduledAt"));
                    break;
                case nameof(CrmNotificationService.NotifyActivityExpiringSoonAsync):
                    await _innerService.NotifyActivityExpiringSoonAsync(
                        GetGuid(root, "activityId"), GetString(root, "activityType"), GetString(root, "activitySubject"),
                        GetGuid(root, "leadId"), GetGuid(root, "userId"), GetGuid(root, "companyId"));
                    break;
                case nameof(CrmNotificationService.NotifyApprovalStatusAsync):
                    await _innerService.NotifyApprovalStatusAsync(
                        GetGuid(root, "leadId"), GetString(root, "leadName"), GetString(root, "status"),
                        GetString(root, "reason"), GetGuid(root, "userId"), GetGuid(root, "companyId"));
                    break;
                case nameof(CrmNotificationService.NotifyPendingApprovalActionAsync):
                    await _innerService.NotifyPendingApprovalActionAsync(
                        GetGuid(root, "activityId"), GetString(root, "category"), GetString(root, "type"),
                        GetBool(root, "isApproved"), GetString(root, "message"), GetGuid(root, "userId"), GetGuid(root, "companyId"));
                    break;
                case nameof(CrmNotificationService.NotifyReviewRequiredAsync):
                    await _innerService.NotifyReviewRequiredAsync(
                        GetGuid(root, "activityId"), GetString(root, "activityType"), GetString(root, "activityName"),
                        GetString(root, "sdrName"), GetNullableGuid(root, "leadId"), GetGuid(root, "companyId"));
                    break;
                case nameof(CrmNotificationService.SendWeeklyActivitySummaryAsync):
                    await _innerService.SendWeeklyActivitySummaryAsync(GetGuid(root, "companyId"));
                    break;
                case nameof(CrmNotificationService.NotifyStageChangeAsync):
                    await _innerService.NotifyStageChangeAsync(
                        GetGuid(root, "leadId"), GetString(root, "leadName"), GetString(root, "fromStage"),
                        GetString(root, "toStage"), GetGuid(root, "sdrUserId"), GetGuid(root, "companyId"));
                    break;
                case nameof(CrmNotificationService.NotifyLeadTurnedHotAsync):
                    await _innerService.NotifyLeadTurnedHotAsync(
                        GetGuid(root, "leadId"), GetString(root, "leadName"), GetGuid(root, "sdrUserId"), GetGuid(root, "companyId"));
                    break;
                case nameof(CrmNotificationService.NotifyInactiveLeadAsync):
                    await _innerService.NotifyInactiveLeadAsync(
                        GetGuid(root, "leadId"), GetString(root, "leadName"), GetInt(root, "inactiveDays"),
                        GetGuid(root, "userId"), GetGuid(root, "companyId"));
                    break;
                case nameof(CrmNotificationService.NotifyDealClosedAsync):
                    await _innerService.NotifyDealClosedAsync(
                        GetGuid(root, "dealId"), GetString(root, "dealSubject"), GetBool(root, "isWin"),
                        GetGuid(root, "leadId"), GetGuid(root, "sdrUserId"), GetGuid(root, "companyId"));
                    break;
                case nameof(CrmNotificationService.NotifyTaskCompletedAsync):
                    await _innerService.NotifyTaskCompletedAsync(
                        GetGuid(root, "taskId"), GetString(root, "taskName"), GetString(root, "completedByName"),
                        GetGuid(root, "leadId"), GetGuid(root, "companyId"));
                    break;
                case nameof(CrmNotificationService.NotifyDeadlineMissedAsync):
                    await _innerService.NotifyDeadlineMissedAsync(
                        GetGuid(root, "entityId"), GetString(root, "entityType"), GetString(root, "entityName"),
                        GetGuid(root, "leadId"), GetGuid(root, "userId"), GetGuid(root, "companyId"));
                    break;
                case nameof(CrmNotificationService.NotifyUpcomingMeetingAsync):
                    await _innerService.NotifyUpcomingMeetingAsync(
                        GetGuid(root, "meetingId"), GetString(root, "meetingSubject"), GetGuid(root, "leadId"),
                        GetGuid(root, "userId"), GetGuid(root, "companyId"));
                    break;
                case nameof(CrmNotificationService.NotifyCommentAddedAsync):
                    await _innerService.NotifyCommentAddedAsync(
                        GetGuid(root, "activityId"), GetString(root, "activityType"), GetString(root, "activityName"),
                        GetString(root, "senderName"), GetString(root, "senderRole"), GetGuid(root, "leadId"), GetGuid(root, "companyId"));
                    break;
                case nameof(CrmNotificationService.SendMonthlyInactiveLeadReportAsync):
                    await _innerService.SendMonthlyInactiveLeadReportAsync(GetGuid(root, "companyId"));
                    break;
                default:
                    throw new NotSupportedException($"Method {methodName} is not supported.");
            }
        }

        private Guid GetGuid(JsonElement el, string prop) => el.TryGetProperty(prop, out var val) && val.ValueKind != JsonValueKind.Null ? val.GetGuid() : Guid.Empty;
        private Guid? GetNullableGuid(JsonElement el, string prop) => el.TryGetProperty(prop, out var val) && val.ValueKind != JsonValueKind.Null ? val.GetGuid() : null;
        private string GetString(JsonElement el, string prop, string def = null) => el.TryGetProperty(prop, out var val) && val.ValueKind != JsonValueKind.Null ? val.GetString() : def;
        private bool GetBool(JsonElement el, string prop) => el.TryGetProperty(prop, out var val) && val.ValueKind != JsonValueKind.Null && val.GetBoolean();
        private int GetInt(JsonElement el, string prop) => el.TryGetProperty(prop, out var val) && val.ValueKind != JsonValueKind.Null ? val.GetInt32() : 0;
        private DateTime? GetNullableDateTime(JsonElement el, string prop) => el.TryGetProperty(prop, out var val) && val.ValueKind != JsonValueKind.Null ? val.GetDateTime() : null;
    }
}
