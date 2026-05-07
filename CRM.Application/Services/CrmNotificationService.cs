using CRM.Core.Models;
using CRM.Core.Enums;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Services
{
    public class CrmNotificationService : ICrmNotificationService
    {
        private readonly AppDbContext _context;
        private readonly IEmailService _emailService;
        private readonly ILogger<CrmNotificationService> _logger;

        public CrmNotificationService(
            AppDbContext context,
            IEmailService emailService,
            ILogger<CrmNotificationService> logger)
        {
            _context = context;
            _emailService = emailService;
            _logger = logger;
        }

        // ── Core ──
        public async Task CreateNotificationAsync(
            Guid userId, Guid companyId,
            string title, string message,
            string type, string category,
            string channels = "InApp",
            Guid? relatedEntityId = null,
            string? actionUrl = null,
            DateTime? scheduledAt = null)
        {
            Console.WriteLine($"[CreateNotificationAsync] Creating notification - UserId: {userId}, Title: {title}, Channels: {channels}");
            
            var notification = new Notification
            {
                UserId = userId,
                CompanyId = companyId,
                Title = title,
                Message = message,
                Type = type,
                Category = category,
                Channel = channels,
                RelatedEntityId = relatedEntityId,
                ActionUrl = actionUrl,
                ScheduledAt = scheduledAt,
                IsRead = false,
                IsDismissed = false,
                DateAdded = DateTime.UtcNow
            };

            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();
            
            Console.WriteLine($"[CreateNotificationAsync] Notification saved to database - NotificationId: {notification.Id}");

            // Send email if channel includes Email
            if (channels.Contains("Email", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine($"[CreateNotificationAsync] Sending email notification to user: {userId}");
                await TrySendEmailNotificationAsync(userId, companyId, title, message, actionUrl);
            }
            
            Console.WriteLine($"[CreateNotificationAsync] Completed for user: {userId}");
        }

        private async Task TrySendEmailNotificationAsync(Guid userId, Guid companyId, string title, string message, string? actionUrl)
        {
            try
            {
                var user = await _context.Users
                    .Where(u => u.Id == userId && !u.IsDeleted)
                    .FirstOrDefaultAsync();

                if (user == null || string.IsNullOrEmpty(user.ContactEmail)) return;

                var baseUrl = Environment.GetEnvironmentVariable("APP_BASE_URL") ?? "https://droppoint.xyz/crm";
                var fullUrl = !string.IsNullOrEmpty(actionUrl) ? $"{baseUrl}{actionUrl}" : "";

                var emailBody = BuildNotificationEmailHtml(user.FullName ?? "User", title, message, fullUrl);
                await _emailService.SendNotificationEmailAsync(user.ContactEmail, $"CRM: {title}", emailBody, userId, companyId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send notification email for user {UserId}", userId);
            }
        }

        private async Task NotifyAdminsAsync(Guid companyId, string title, string message, string type, string category, string channels, Guid? relatedEntityId = null, string? actionUrl = null, Guid? leadId = null)
        {
            var adminIds = new List<Guid>();

            Console.WriteLine($"[NotifyAdminsAsync] Starting - CompanyId: {companyId}, LeadId: {leadId}, Type: {type}");

            if (leadId.HasValue)
            {
                // 1. Check if there's a LeadShare (the person who assigned it)
                var lastShare = await _context.LeadShares
                    .Where(ls => ls.LeadId == leadId.Value && ls.CompanyId == companyId && !ls.IsDeleted)
                    .OrderByDescending(ls => ls.SharedDate)
                    .FirstOrDefaultAsync();

                if (lastShare != null)
                {
                    adminIds.Add(lastShare.SharedByUserId);
                    Console.WriteLine($"[NotifyAdminsAsync] Found admin from LeadShare: {lastShare.SharedByUserId}");
                }
                else
                {
                    // 2. Fallback to Lead.CreatedByUserId if it's an admin
                    var lead = await _context.Leads.AsNoTracking().FirstOrDefaultAsync(l => l.Id == leadId.Value);
                    if (lead != null && !string.IsNullOrEmpty(lead.CreatedByUserId) && Guid.TryParse(lead.CreatedByUserId, out var creatorId))
                    {
                        var isAdmin = await _context.Users.AnyAsync(u => u.Id == creatorId && !u.IsDeleted && u.IsActive && (u.Role == UserRole.Admin || u.Role == UserRole.CMO || u.Role == UserRole.CSO));
                        if (isAdmin)
                        {
                            adminIds.Add(creatorId);
                            Console.WriteLine($"[NotifyAdminsAsync] Found admin from Lead.CreatedByUserId: {creatorId}");
                        }
                    }
                }
            }

            // If no specific admin found (or no leadId provided), notify ALL active admins in the company
            if (!adminIds.Any())
            {
                adminIds = await _context.Users
                    .Where(u => u.CompanyId == companyId && !u.IsDeleted && u.IsActive
                        && (u.Role == UserRole.Admin || u.Role == UserRole.CMO || u.Role == UserRole.CSO))
                    .Select(u => u.Id)
                    .ToListAsync();
                
                Console.WriteLine($"[NotifyAdminsAsync] No specific admin found, notifying ALL {adminIds.Count} admins in company");
            }

            Console.WriteLine($"[NotifyAdminsAsync] Total admins to notify: {adminIds.Count}");

            foreach (var adminId in adminIds)
            {
                Console.WriteLine($"[NotifyAdminsAsync] Creating notification for admin: {adminId}");
                await CreateNotificationAsync(adminId, companyId, title, message, type, category, channels, relatedEntityId, actionUrl);
            }
            
            Console.WriteLine($"[NotifyAdminsAsync] Completed - Notified {adminIds.Count} admins");
        }

        // ── 1. Activity Expiring Soon (30 min) ──
        public async Task NotifyActivityExpiringSoonAsync(Guid activityId, string activityType, string activitySubject, Guid leadId, Guid userId, Guid companyId)
        {
            var title = $"{activityType} Ending Soon";
            var message = $"\"{activitySubject}\" is ending within 30 minutes.";
            var actionUrl = $"/Lead/Pipeline/{leadId}?activityId={activityId}";

            await CreateNotificationAsync(userId, companyId, title, message,
                "ActivityExpiring", "Deadline", "InApp,Push,Email",
                activityId, actionUrl);
        }

        // ── 2. Approval Status (Pending/Reject) ──
        public async Task NotifyApprovalStatusAsync(Guid leadId, string leadName, string status, string reason, Guid userId, Guid companyId)
        {
            var message = $"Your stage change request for \"{leadName}\" is pending approval.";
            
            if (status == "Rejected") {
                message = $"Your stage change request for \"{leadName}\" was rejected. Reason: {reason}";
            } else if (status == "Approved") {
                message = $"Your stage change request for \"{leadName}\" was approved!";
            }

            var title = $"Approval {status}";
            var actionUrl = $"/Lead/Pipeline/{leadId}";

            await CreateNotificationAsync(userId, companyId, title, message,
                "Approval", "Approval", "InApp",
                leadId, actionUrl);
        }

        public async Task NotifyPendingApprovalActionAsync(Guid activityId, string category, string type, bool isApproved, string message, Guid userId, Guid companyId)
        {
            var title = $"{type} {(isApproved ? "Approved" : "Rejected")}";
            
            Console.WriteLine($"[NotifyPendingApprovalActionAsync] Notifying SDR - UserId: {userId}, Type: {type}, Approved: {isApproved}");
            
            // Send InApp + Push notification (for both approval and rejection)
            await CreateNotificationAsync(userId, companyId, title, message,
                "ApprovalResult", category, "InApp,Push",
                activityId, null);
            
            Console.WriteLine($"[NotifyPendingApprovalActionAsync] InApp + Push notification sent");
            
            // Send Email notification for rejection
            if (!isApproved)
            {
                try
                {
                    var user = await _context.Users.FindAsync(userId);
                    if (user != null && !string.IsNullOrEmpty(user.ContactEmail))
                    {
                        var emailSubject = $"Activity Rejected: {type}";
                        var emailBody = $@"
                            <h2>Activity Rejection Notification</h2>
                            <p>Dear {user.FullName ?? "User"},</p>
                            <p>{message}</p>
                            <p>Please review and update the activity as needed.</p>
                            <p>Best regards,<br/>CRM System</p>
                        ";
                        
                        await _emailService.SendNotificationEmailAsync(user.ContactEmail, emailSubject, emailBody);
                        Console.WriteLine($"[NotifyPendingApprovalActionAsync] Rejection email sent to: {user.ContactEmail}");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Failed to send rejection email: {ex.Message}");
                }
            }
            
            Console.WriteLine($"[NotifyPendingApprovalActionAsync] Completed for user: {userId}");
        }
 
        public async Task NotifyReviewRequiredAsync(Guid activityId, string activityType, string activityName, string sdrName, Guid? leadId, Guid companyId)
        {
            var title = "Activity Review Required";
            var message = $"{sdrName} has marked {activityType} \"{activityName}\" as done. Please review.";
            var actionUrl = "/Dashboard?section=pending-approval";
 
            Console.WriteLine($"[NotifyReviewRequiredAsync] Notifying admins - Activity: {activityId}, Type: {activityType}, SDR: {sdrName}, LeadId: {leadId}, CompanyId: {companyId}");
            
            // Notify responsible Admin with InApp, Push AND Email
            await NotifyAdminsAsync(companyId, title, message, "ActivityReview", "Approval", "InApp,Push,Email", activityId, actionUrl, leadId);
            
            Console.WriteLine($"[NotifyReviewRequiredAsync] Admin notification completed");
        }

        // ── 3. Weekly Activity Summary ──
        public async Task SendWeeklyActivitySummaryAsync(Guid companyId)
        {
            try
            {
                var weekAgo = DateTime.UtcNow.AddDays(-7);

                // Get all SDRs in the company
                var sdrs = await _context.Users
                    .Where(u => u.CompanyId == companyId && u.Role == UserRole.SDR && !u.IsDeleted && u.IsActive)
                    .ToListAsync();

                var summaryRows = new List<(string SdrName, int TaskCount, int MeetingCount, int CallCount, int EmailCount, int LocationCount, int Total)>();

                foreach (var sdr in sdrs)
                {
                    var sdrIdStr = sdr.Id.ToString();
                    var tasks = await _context.Tasks.CountAsync(t => t.CompanyId == companyId && t.CreatedByUserId == sdrIdStr && t.DateAdded >= weekAgo && !t.IsDeleted);
                    var meetings = await _context.Meetings.CountAsync(m => m.CompanyId == companyId && m.CreatedByUserId == sdrIdStr && m.DateAdded >= weekAgo && !m.IsDeleted);
                    var calls = await _context.Calls.CountAsync(c => c.CompanyId == companyId && c.CreatedByUserId == sdrIdStr && c.DateAdded >= weekAgo && !c.IsDeleted);
                    var emails = await _context.EmailActivities.CountAsync(e => e.CompanyId == companyId && e.CreatedByUserId == sdrIdStr && e.DateAdded >= weekAgo && !e.IsDeleted);
                    var locations = await _context.Locations.CountAsync(l => l.CompanyId == companyId && l.CreatedByUserId == sdrIdStr && l.DateAdded >= weekAgo && !l.IsDeleted);
                    var total = tasks + meetings + calls + emails + locations;

                    summaryRows.Add((sdr.FullName ?? "Unknown", tasks, meetings, calls, emails, locations, total));
                }

                if (!summaryRows.Any()) return;

                // Build summary message for InApp
                var inAppMessage = string.Join(", ", summaryRows.Select(r => $"{r.SdrName} did {r.Total} activities"));

                // Build HTML email
                var htmlTable = BuildWeeklySummaryEmailHtml(summaryRows);

                // Notify all admins
                var admins = await _context.Users
                    .Where(u => u.CompanyId == companyId && !u.IsDeleted && u.IsActive
                        && (u.Role == UserRole.Admin || u.Role == UserRole.CMO || u.Role == UserRole.CSO))
                    .ToListAsync();

                foreach (var admin in admins)
                {
                    // InApp notification
                    var notif = new Notification
                    {
                        UserId = admin.Id,
                        CompanyId = companyId,
                        Title = "Weekly Activity Summary",
                        Message = inAppMessage,
                        Type = "WeeklySummary",
                        Category = "Summary",
                        Channel = "InApp,Email",
                        IsRead = false,
                        DateAdded = DateTime.UtcNow
                    };
                    _context.Notifications.Add(notif);

                    // Email
                    if (!string.IsNullOrEmpty(admin.ContactEmail))
                    {
                        try
                        {
                            await _emailService.SendNotificationEmailAsync(admin.ContactEmail, "CRM: Weekly Activity Summary", htmlTable, admin.Id, companyId);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Failed weekly summary email to {Email}", admin.ContactEmail);
                        }
                    }
                }

                // Also notify each SDR about their OWN summary
                foreach (var sdr in sdrs)
                {
                    var sdrRow = summaryRows.FirstOrDefault(r => r.SdrName == (sdr.FullName ?? "Unknown"));
                    if (sdrRow.Total > 0)
                    {
                        var sdrHtml = BuildWeeklySummaryEmailHtml(new List<(string SdrName, int TaskCount, int MeetingCount, int CallCount, int EmailCount, int LocationCount, int Total)> { sdrRow });
                        var sdrMessage = $"You completed {sdrRow.Total} activities this week. Keep up the great work!";
                        
                        _context.Notifications.Add(new Notification
                        {
                            UserId = sdr.Id,
                            CompanyId = companyId,
                            Title = "Your Weekly Activity Summary",
                            Message = sdrMessage,
                            Type = "WeeklySummary",
                            Category = "Summary",
                            Channel = "InApp,Email",
                            IsRead = false,
                            DateAdded = DateTime.UtcNow
                        });

                        if (!string.IsNullOrEmpty(sdr.ContactEmail))
                        {
                            try
                            {
                                await _emailService.SendNotificationEmailAsync(sdr.ContactEmail, "CRM: Your Weekly Performance Summary", sdrHtml, sdr.Id, companyId);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Failed SDR weekly summary email to {Email}", sdr.ContactEmail);
                            }
                        }
                    }
                }

                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending weekly activity summary for company {CompanyId}", companyId);
            }
        }

        // ── 4. Stage Change ──
        public async Task NotifyStageChangeAsync(Guid leadId, string leadName, string fromStage, string toStage, Guid sdrUserId, Guid companyId)
        {
            var title = "Stage Changed";
            var message = $"\"{leadName}\" moved from {fromStage} → {toStage}";
            var actionUrl = $"/Lead/Pipeline/{leadId}";

            // Notify SDR
            await CreateNotificationAsync(sdrUserId, companyId, title, message,
                "StageChange", "Activity", "InApp",
                leadId, actionUrl);

            // Notify responsible Admins
            await NotifyAdminsAsync(companyId, title, message, "StageChange", "Activity", "InApp", leadId, actionUrl, leadId);
        }

        // ── 5. Lead Turns HOT ──
        public async Task NotifyLeadTurnedHotAsync(Guid leadId, string leadName, Guid sdrUserId, Guid companyId)
        {
            var title = "Lead Turned HOT!";
            var message = $"\"{leadName}\" score has reached HOT level. Immediate attention required!";
            var actionUrl = $"/Lead/Pipeline/{leadId}";

            // Notify SDR
            await CreateNotificationAsync(sdrUserId, companyId, title, message,
                "LeadHot", "Alert", "InApp,Email",
                leadId, actionUrl);

            // Notify responsible Admins
            await NotifyAdminsAsync(companyId, title, message, "LeadHot", "Alert", "InApp,Email", leadId, actionUrl, leadId);
        }

        // ── 6. No Activity for 3-5 Days ──
        public async Task NotifyInactiveLeadAsync(Guid leadId, string leadName, int inactiveDays, Guid userId, Guid companyId)
        {
            var title = "Inactive Lead";
            var message = $"\"{leadName}\" has had no activity for {inactiveDays} days. Follow up needed!";
            var actionUrl = $"/Lead/Pipeline/{leadId}";

            await CreateNotificationAsync(userId, companyId, title, message,
                "InactiveLead", "Alert", "InApp", 
                leadId, actionUrl);
        }

        // ── 7. Deal Closed (Win/Lose) ──
        public async Task NotifyDealClosedAsync(Guid dealId, string dealSubject, bool isWin, Guid leadId, Guid sdrUserId, Guid companyId)
        {
            var status = isWin ? "Won" : "Lost";
            var title = $"Deal Closed - {status}";
            var message = $"Deal \"{dealSubject}\" has been closed as {status}.";
            var actionUrl = $"/Lead/Pipeline/{leadId}";

            // Notify SDR
            await CreateNotificationAsync(sdrUserId, companyId, title, message,
                "DealClosed", "Activity", "InApp",
                dealId, actionUrl);

            // Notify responsible Admins
            await NotifyAdminsAsync(companyId, title, message, "DealClosed", "Activity", "InApp", dealId, actionUrl, leadId);
        }

        // ── 8. Task Completed (Admin notification) ──
        public async Task NotifyTaskCompletedAsync(Guid taskId, string taskName, string completedByName, Guid leadId, Guid companyId)
        {
            var title = "Task Completed";
            var message = $"\"{taskName}\" was completed by {completedByName}.";
            var actionUrl = $"/Lead/Pipeline/{leadId}?activityId={taskId}";

            await NotifyAdminsAsync(companyId, title, message, "TaskCompleted", "Activity", "InApp,Push", taskId, actionUrl, leadId);
        }

        // ── 9. Deadline Missed (RED priority) ──
        public async Task NotifyDeadlineMissedAsync(Guid entityId, string entityType, string entityName, Guid leadId, Guid userId, Guid companyId)
        {
            var title = $"{entityType} Deadline Missed!";
            var message = $"\"{entityName}\" deadline has passed. Immediate action required!";
            var actionUrl = entityType == "Lead"
                ? $"/Lead/Pipeline/{entityId}"
                : $"/Lead/Pipeline/{leadId}?activityId={entityId}";

            await CreateNotificationAsync(userId, companyId, title, message,
                "DeadlineMissed", "Deadline", "InApp,Push",
                entityId, actionUrl);
        }

        // ── 10. Upcoming Meeting (20 min) ──
        public async Task NotifyUpcomingMeetingAsync(Guid meetingId, string meetingSubject, Guid leadId, Guid userId, Guid companyId)
        {
            var title = "Meeting Starting Soon";
            var message = $"\"{meetingSubject}\" starts in 20 minutes.";
            var actionUrl = $"/Lead/Pipeline/{leadId}?activityId={meetingId}";

            await CreateNotificationAsync(userId, companyId, title, message,
                "UpcomingMeeting", "Deadline", "InApp,Push",
                meetingId, actionUrl);
        }

        public async Task NotifyCommentAddedAsync(Guid activityId, string activityType, string activityName, string senderName, string senderRole, Guid leadId, Guid companyId)
        {
            var title = "New Comment";
            var message = $"{senderName} ({senderRole}) replied to {activityType}: \"{activityName}\"";
            var actionUrl = $"/Lead/Pipeline/{leadId}?activityId={activityId}";

            // We need to notify the "counterpart":
            // If sender is SDR, notify Admin/CMO/CSO
            // If sender is Admin, notify SDR
            if (senderRole == "SDR")
            {
                await NotifyAdminsAsync(companyId, title, message, "ActivityComment", "Activity", "InApp", activityId, actionUrl, leadId);
            }
            else
            {
                // Find the SDR assigned to this lead
                var lead = await _context.Leads.AsNoTracking().FirstOrDefaultAsync(l => l.Id == leadId);
                if (lead != null && lead.LeadAssignedUserId.HasValue)
                {
                    await CreateNotificationAsync(lead.LeadAssignedUserId.Value, companyId, title, message, "ActivityComment", "Activity", "InApp", activityId, actionUrl);
                }
            }
        }

        // ── 12. Monthly Inactive Lead Report ──
        public async Task SendMonthlyInactiveLeadReportAsync(Guid companyId)
        {
            try
            {
                var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);

                // Find leads with no recent activity
                var allLeads = await _context.Leads
                    .Where(l => l.CompanyId == companyId && !l.IsDeleted && l.IsActive && l.IsClosed != true)
                    .Select(l => new { l.Id, l.CompanyName, l.LeadAssigned, l.LeadAssignedUserId, l.DateAdded })
                    .ToListAsync();

                var inactiveLeads = new List<(Guid LeadId, string LeadName, string AssignedTo, int InactiveDays)>();

                foreach (var lead in allLeads)
                {
                    var lastActivity = await GetLastActivityDateAsync(lead.Id);
                    if (lastActivity == null || lastActivity < thirtyDaysAgo)
                    {
                        var days = lastActivity == null
                            ? (int)(DateTime.UtcNow - (lead.DateAdded ?? DateTime.UtcNow)).TotalDays
                            : (int)(DateTime.UtcNow - lastActivity.Value).TotalDays;
                        inactiveLeads.Add((lead.Id, lead.CompanyName ?? "Unknown", lead.LeadAssigned ?? "Unassigned", days));
                    }
                }

                if (!inactiveLeads.Any()) return;

                var htmlReport = BuildMonthlyInactiveReportHtml(inactiveLeads);
                var inAppMessage = $"{inactiveLeads.Count} leads have been inactive for 30+ days.";

                var admins = await _context.Users
                    .Where(u => u.CompanyId == companyId && !u.IsDeleted && u.IsActive
                        && (u.Role == UserRole.Admin || u.Role == UserRole.CMO || u.Role == UserRole.CSO))
                    .ToListAsync();

                foreach (var admin in admins)
                {
                    _context.Notifications.Add(new Notification
                    {
                        UserId = admin.Id,
                        CompanyId = companyId,
                        Title = "Monthly Inactive Lead Report",
                        Message = inAppMessage,
                        Type = "MonthlyReport",
                        Category = "Summary",
                        Channel = "InApp,Email",
                        IsRead = false,
                        DateAdded = DateTime.UtcNow
                    });

                    if (!string.IsNullOrEmpty(admin.ContactEmail))
                    {
                        try
                        {
                            await _emailService.SendNotificationEmailAsync(admin.ContactEmail, "CRM: Monthly Inactive Lead Report", htmlReport, admin.Id, companyId);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Failed monthly report email to {Email}", admin.ContactEmail);
                        }
                    }
                }

                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending monthly inactive lead report for company {CompanyId}", companyId);
            }
        }

        // ── Helpers ──
        private async Task<DateTime?> GetLastActivityDateAsync(Guid leadId)
        {
            var dates = new List<DateTime?>();

            var lastTask = await _context.Tasks.Where(t => t.LeadId == leadId && !t.IsDeleted).MaxAsync(t => (DateTime?)t.DateAdded);
            var lastMeeting = await _context.Meetings.Where(m => m.LeadId == leadId && !m.IsDeleted).MaxAsync(m => (DateTime?)m.DateAdded);
            var lastCall = await _context.Calls.Where(c => c.LeadId == leadId && !c.IsDeleted).MaxAsync(c => (DateTime?)c.DateAdded);
            var lastEmail = await _context.EmailActivities.Where(e => e.LeadId == leadId && !e.IsDeleted).MaxAsync(e => (DateTime?)e.DateAdded);
            var lastLocation = await _context.Locations.Where(l => l.LeadId == leadId && !l.IsDeleted).MaxAsync(l => (DateTime?)l.DateAdded);

            dates.AddRange(new[] { lastTask, lastMeeting, lastCall, lastEmail, lastLocation });

            return dates.Where(d => d.HasValue).Max();
        }

        private string BuildNotificationEmailHtml(string userName, string title, string message, string actionUrl)
        {
            var buttonHtml = !string.IsNullOrEmpty(actionUrl)
                ? $@"<div style='text-align:center;margin:30px 0;'>
                    <a href='{actionUrl}' style='display:inline-block;background-color:#696cff;color:white;padding:12px 28px;border-radius:6px;text-decoration:none;font-weight:600;'>View Details</a>
                </div>"
                : "";

            return $@"
            <html>
            <body style='font-family:Arial,sans-serif;padding:20px;background-color:#f9fafb;'>
                <div style='max-width:600px;margin:0 auto;background-color:white;padding:30px;border-radius:8px;box-shadow:0 2px 4px rgba(0,0,0,0.1);'>
                    <h2 style='color:#111827;margin-bottom:20px;'>{title}</h2>
                    <p style='color:#374151;font-size:16px;line-height:1.5;'>Hi {userName},</p>
                    <div style='background-color:#f3f4f6;border-left:4px solid #696cff;padding:20px;border-radius:4px;margin:20px 0;'>
                        <p style='color:#374151;font-size:14px;margin:0;line-height:1.5;'>{message}</p>
                    </div>
                    {buttonHtml}
                    <hr style='border:none;border-top:1px solid #e5e7eb;margin:30px 0;'>
                    <p style='color:#9ca3af;font-size:12px;text-align:center;'>© {DateTime.UtcNow.Year} CRM System. All rights reserved.</p>
                </div>
            </body>
            </html>";
        }

        private string BuildWeeklySummaryEmailHtml(List<(string SdrName, int TaskCount, int MeetingCount, int CallCount, int EmailCount, int LocationCount, int Total)> rows)
        {
            var tableRows = string.Join("", rows.Select(r => $@"
                <tr>
                    <td style='padding:12px 16px;border-bottom:1px solid #e5e7eb;font-size:14px;color:#374151;'>{r.SdrName}</td>
                    <td style='padding:12px 16px;border-bottom:1px solid #e5e7eb;font-size:14px;color:#374151;text-align:center;'>{r.TaskCount}</td>
                    <td style='padding:12px 16px;border-bottom:1px solid #e5e7eb;font-size:14px;color:#374151;text-align:center;'>{r.MeetingCount}</td>
                    <td style='padding:12px 16px;border-bottom:1px solid #e5e7eb;font-size:14px;color:#374151;text-align:center;'>{r.CallCount}</td>
                    <td style='padding:12px 16px;border-bottom:1px solid #e5e7eb;font-size:14px;color:#374151;text-align:center;'>{r.EmailCount}</td>
                    <td style='padding:12px 16px;border-bottom:1px solid #e5e7eb;font-size:14px;color:#374151;text-align:center;'>{r.LocationCount}</td>
                    <td style='padding:12px 16px;border-bottom:1px solid #e5e7eb;font-size:14px;color:#111827;text-align:center;font-weight:600;'>{r.Total}</td>
                </tr>"));

            return $@"
            <html>
            <body style='font-family:Arial,sans-serif;padding:20px;background-color:#f9fafb;'>
                <div style='max-width:700px;margin:0 auto;background-color:white;padding:30px;border-radius:8px;box-shadow:0 2px 4px rgba(0,0,0,0.1);'>
                    <h2 style='color:#111827;margin-bottom:8px;'>Weekly Activity Summary</h2>
                    <p style='color:#6b7280;font-size:14px;margin-bottom:24px;'>Week of {DateTime.UtcNow.AddDays(-7):MMM dd} — {DateTime.UtcNow:MMM dd, yyyy}</p>
                    <table style='width:100%;border-collapse:collapse;border:1px solid #e5e7eb;border-radius:8px;overflow:hidden;'>
                        <thead>
                            <tr style='background-color:#696cff;'>
                                <th style='padding:12px 16px;text-align:left;color:white;font-size:13px;font-weight:600;'>SDR Name</th>
                                <th style='padding:12px 16px;text-align:center;color:white;font-size:13px;font-weight:600;'>Tasks</th>
                                <th style='padding:12px 16px;text-align:center;color:white;font-size:13px;font-weight:600;'>Meetings</th>
                                <th style='padding:12px 16px;text-align:center;color:white;font-size:13px;font-weight:600;'>Calls</th>
                                <th style='padding:12px 16px;text-align:center;color:white;font-size:13px;font-weight:600;'>Emails</th>
                                <th style='padding:12px 16px;text-align:center;color:white;font-size:13px;font-weight:600;'>Visits</th>
                                <th style='padding:12px 16px;text-align:center;color:white;font-size:13px;font-weight:600;'>Total</th>
                            </tr>
                        </thead>
                        <tbody>{tableRows}</tbody>
                    </table>
                    <hr style='border:none;border-top:1px solid #e5e7eb;margin:30px 0;'>
                    <p style='color:#9ca3af;font-size:12px;text-align:center;'>© {DateTime.UtcNow.Year} CRM System</p>
                </div>
            </body>
            </html>";
        }

        private string BuildMonthlyInactiveReportHtml(List<(Guid LeadId, string LeadName, string AssignedTo, int InactiveDays)> leads)
        {
            var tableRows = string.Join("", leads.Select(l => $@"
                <tr>
                    <td style='padding:12px 16px;border-bottom:1px solid #e5e7eb;font-size:14px;color:#374151;'>{l.LeadName}</td>
                    <td style='padding:12px 16px;border-bottom:1px solid #e5e7eb;font-size:14px;color:#374151;'>{l.AssignedTo}</td>
                    <td style='padding:12px 16px;border-bottom:1px solid #e5e7eb;font-size:14px;color:#dc2626;text-align:center;font-weight:600;'>{l.InactiveDays} days</td>
                </tr>"));

            return $@"
            <html>
            <body style='font-family:Arial,sans-serif;padding:20px;background-color:#f9fafb;'>
                <div style='max-width:600px;margin:0 auto;background-color:white;padding:30px;border-radius:8px;box-shadow:0 2px 4px rgba(0,0,0,0.1);'>
                    <h2 style='color:#111827;margin-bottom:8px;'>Monthly Inactive Lead Report</h2>
                    <p style='color:#6b7280;font-size:14px;margin-bottom:24px;'>{leads.Count} leads with no activity for 30+ days</p>
                    <table style='width:100%;border-collapse:collapse;border:1px solid #e5e7eb;'>
                        <thead>
                            <tr style='background-color:#dc2626;'>
                                <th style='padding:12px 16px;text-align:left;color:white;font-size:13px;'>Lead</th>
                                <th style='padding:12px 16px;text-align:left;color:white;font-size:13px;'>Assigned To</th>
                                <th style='padding:12px 16px;text-align:center;color:white;font-size:13px;'>Inactive</th>
                            </tr>
                        </thead>
                        <tbody>{tableRows}</tbody>
                    </table>
                    <hr style='border:none;border-top:1px solid #e5e7eb;margin:30px 0;'>
                    <p style='color:#9ca3af;font-size:12px;text-align:center;'>© {DateTime.UtcNow.Year} CRM System</p>
                </div>
            </body>
            </html>";
        }
    }
}
