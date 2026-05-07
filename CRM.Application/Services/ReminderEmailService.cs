using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Services
{
    /// <summary>
    /// Background service that runs every 10 minutes and sends email notifications
    /// for scheduled reminders that are due
    /// </summary>
    public class ReminderEmailService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ReminderEmailService> _logger;
        private readonly TimeSpan _interval = TimeSpan.FromMinutes(10);

        public ReminderEmailService(IServiceScopeFactory scopeFactory, ILogger<ReminderEmailService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Wait 2 minutes before first run to allow app to fully start
            await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                await ProcessScheduledReminders();
                await Task.Delay(_interval, stoppingToken);
            }
        }

        private async Task ProcessScheduledReminders()
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();

                var now = DateTime.UtcNow;

                // Get all reminder notifications that are scheduled and due
                var dueReminders = await context.Notifications
                    .Where(n => n.Type == "Reminder"
                        && n.ScheduledAt.HasValue
                        && n.ScheduledAt.Value <= now
                        && !n.IsRead
                        && !n.IsDeleted
                        && n.IsActive)
                    .ToListAsync();

                _logger.LogInformation("Found {Count} due reminder notifications to process", dueReminders.Count);

                foreach (var reminder in dueReminders)
                {
                    try
                    {
                        // Get user email
                        var user = await context.Users
                            .Where(u => u.Id == reminder.UserId && !u.IsDeleted)
                            .FirstOrDefaultAsync();

                        if (user == null || string.IsNullOrEmpty(user.ContactEmail))
                        {
                            _logger.LogWarning("User {UserId} not found or has no email for reminder {ReminderId}", 
                                reminder.UserId, reminder.Id);
                            // Mark as read to prevent retrying
                            reminder.IsRead = true;
                            reminder.ReadDate = now;
                            continue;
                        }

                        // Get activity details if available
                        string activityDetails = "";
                        string activityType = "";
                        string activitySubject = "";
                        
                        if (reminder.RelatedEntityId.HasValue)
                        {
                            var activityId = reminder.RelatedEntityId.Value;
                            
                            // Try to find the activity in different tables
                            var task = await context.Tasks
                                .Where(t => t.Id == activityId && !t.IsDeleted)
                                .FirstOrDefaultAsync();
                            
                            if (task != null)
                            {
                                activityType = "Task";
                                activitySubject = task.Subject ?? "Untitled Task";
                                activityDetails = $"<p><strong>Task:</strong> {activitySubject}</p>";
                                if (!string.IsNullOrEmpty(task.Description))
                                    activityDetails += $"<p><strong>Description:</strong> {task.Description}</p>";
                                if (task.StartDate.HasValue)
                                    activityDetails += $"<p><strong>Start Date:</strong> {task.StartDate.Value:f}</p>";
                                if (task.EndDate.HasValue)
                                    activityDetails += $"<p><strong>End Date:</strong> {task.EndDate.Value:f}</p>";
                            }
                            else
                            {
                                var meeting = await context.Meetings
                                    .Where(m => m.Id == activityId && !m.IsDeleted)
                                    .FirstOrDefaultAsync();
                                
                                if (meeting != null)
                                {
                                    activityType = "Meeting";
                                    activitySubject = meeting.Subject ?? "Untitled Meeting";
                                    activityDetails = $"<p><strong>Meeting:</strong> {activitySubject}</p>";
                                    if (!string.IsNullOrEmpty(meeting.Comments))
                                        activityDetails += $"<p><strong>Description:</strong> {meeting.Comments}</p>";
                                    activityDetails += $"<p><strong>Meeting Date:</strong> {meeting.MeetingDate:f}</p>";
                                }
                                else
                                {
                                    var call = await context.Calls
                                        .Where(c => c.Id == activityId && !c.IsDeleted)
                                        .FirstOrDefaultAsync();
                                    
                                    if (call != null)
                                    {
                                        activityType = "Call";
                                        activitySubject = call.Subject ?? "Untitled Call";
                                        activityDetails = $"<p><strong>Call:</strong> {activitySubject}</p>";
                                        if (!string.IsNullOrEmpty(call.Comments))
                                            activityDetails += $"<p><strong>Description:</strong> {call.Comments}</p>";
                                        activityDetails += $"<p><strong>Call Date:</strong> {call.CallDate:f}</p>";
                                    }
                                    else
                                    {
                                        var location = await context.Locations
                                            .Where(l => l.Id == activityId && !l.IsDeleted)
                                            .FirstOrDefaultAsync();
                                        
                                        if (location != null)
                                        {
                                            activityType = "Location";
                                            activitySubject = location.LocationName ?? "Untitled Location";
                                            activityDetails = $"<p><strong>Location Activity:</strong> {activitySubject}</p>";
                                            if (!string.IsNullOrEmpty(location.Description))
                                                activityDetails += $"<p><strong>Description:</strong> {location.Description}</p>";
                                            if (location.StartDate.HasValue)
                                                activityDetails += $"<p><strong>Start Date:</strong> {location.StartDate.Value:f}</p>";
                                            if (location.EndDate.HasValue)
                                                activityDetails += $"<p><strong>End Date:</strong> {location.EndDate.Value:f}</p>";
                                        }
                                        else
                                        {
                                            var email = await context.EmailActivities
                                                .Where(e => e.Id == activityId && !e.IsDeleted)
                                                .FirstOrDefaultAsync();
                                            
                                            if (email != null)
                                            {
                                                activityType = "Email";
                                                activitySubject = email.Subject ?? "Untitled Email";
                                                activityDetails = $"<p><strong>Email Activity:</strong> {activitySubject}</p>";
                                                if (!string.IsNullOrEmpty(email.BodyHtml))
                                                {
                                                    // Truncate body if too long
                                                    var bodyPreview = email.BodyHtml.Length > 200 
                                                        ? email.BodyHtml.Substring(0, 200) + "..." 
                                                        : email.BodyHtml;
                                                    activityDetails += $"<p><strong>Body:</strong> {bodyPreview}</p>";
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        // Build email body
                        var emailBody = $@"
                            <html>
                            <body style='font-family: Arial, sans-serif; padding: 20px; background-color: #f9fafb;'>
                                <div style='max-width: 600px; margin: 0 auto; background-color: white; padding: 30px; border-radius: 8px; box-shadow: 0 2px 4px rgba(0,0,0,0.1);'>
                                    <h2 style='color: #111827; margin-bottom: 20px;'>⏰ Reminder Notification</h2>
                                    <p style='color: #374151; font-size: 16px; line-height: 1.5;'>Hi {user.FullName},</p>
                                    <p style='color: #374151; font-size: 16px; line-height: 1.5;'>This is a reminder notification from the CRM system.</p>
                                    
                                    <div style='background-color: #fef3c7; border-left: 4px solid #f59e0b; padding: 20px; border-radius: 4px; margin: 30px 0;'>
                                        <h3 style='color: #92400e; margin: 0 0 10px 0; font-size: 18px;'>{reminder.Title}</h3>
                                        <p style='color: #78350f; font-size: 14px; margin: 0; line-height: 1.5;'>{reminder.Message}</p>
                                    </div>
                                    
                                    {(string.IsNullOrEmpty(activityDetails) ? "" : $@"
                                    <div style='background-color: #f3f4f6; padding: 20px; border-radius: 8px; margin: 20px 0;'>
                                        <h4 style='color: #111827; margin: 0 0 12px 0;'>Activity Details</h4>
                                        {activityDetails}
                                    </div>
                                    ")}
                                    
                                    {(string.IsNullOrEmpty(reminder.ActionUrl) ? "" : $@"
                                    <div style='text-align: center; margin: 30px 0;'>
                                        <a href='{GetFullUrl(reminder.ActionUrl)}' style='display: inline-block; background-color: #111827; color: white; padding: 12px 24px; border-radius: 6px; text-decoration: none; font-weight: 600;'>View Activity</a>
                                    </div>
                                    ")}
                                    
                                    <p style='color: #6b7280; font-size: 14px; line-height: 1.5; margin-top: 20px;'>This reminder was scheduled for {reminder.ScheduledAt:f}.</p>
                                    
                                    <hr style='border: none; border-top: 1px solid #e5e7eb; margin: 30px 0;'>
                                    <p style='color: #9ca3af; font-size: 12px; text-align: center;'>© 2024 CRM System. All rights reserved.</p>
                                </div>
                            </body>
                            </html>
                        ";

                        // Send email
                        await emailService.SendNotificationEmailAsync(
                            user.ContactEmail,
                            $"Reminder: {reminder.Title}",
                            emailBody,
                            user.Id,
                            reminder.CompanyId
                        );

                        _logger.LogInformation("Reminder email sent to {Email} for notification {NotificationId}", 
                            user.ContactEmail, reminder.Id);

                        // Mark as read to prevent sending again
                        reminder.IsRead = true;
                        reminder.ReadDate = now;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to send reminder email for notification {NotificationId}", reminder.Id);
                        // Don't mark as read so it can be retried in the next run
                    }
                }

                await context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in ReminderEmailService");
            }
        }

        private string GetFullUrl(string? actionUrl)
        {
            if (string.IsNullOrEmpty(actionUrl))
                return "#";

            // If it's already a full URL, return as is
            if (actionUrl.StartsWith("http://") || actionUrl.StartsWith("https://"))
                return actionUrl;

            // Otherwise, construct the full URL using configuration
            // Default to the configured base URL or fallback
            var baseUrl = Environment.GetEnvironmentVariable("APP_BASE_URL") ?? "https://droppoint.xyz/crm";
            return $"{baseUrl}{actionUrl}";
        }
    }
}
