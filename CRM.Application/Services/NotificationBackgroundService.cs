using CRM.Core.Models;
using CRM.Core.Enums;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Services
{
    /// <summary>
    /// Background service handling time-based notification triggers:
    /// - Activity expiring in 30 min (#1)
    /// - Upcoming meeting in 20 min (#10)
    /// - No activity for 3-5 days (#6)
    /// - Task/Lead deadline missed (#9)
    /// - Weekly activity summary (#3)
    /// - Monthly inactive lead report (#12)
    /// </summary>
    public class NotificationBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<NotificationBackgroundService> _logger;

        // Check every 5 minutes for time-sensitive notifications
        private readonly TimeSpan _fastInterval = TimeSpan.FromMinutes(5);

        public NotificationBackgroundService(IServiceScopeFactory scopeFactory, ILogger<NotificationBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Wait 3 minutes for app to fully start
            await Task.Delay(TimeSpan.FromMinutes(3), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await RunFastChecksAsync();   // Every 5 min: expiring, upcoming, deadlines
                    await RunSlowChecksAsync();    // Inactive leads, weekly/monthly (internally gated)
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "NotificationBackgroundService error");
                }

                await Task.Delay(_fastInterval, stoppingToken);
            }
        }

        /// <summary>Time-sensitive checks: activity expiring, meetings upcoming, deadline missed</summary>
        private async Task RunFastChecksAsync()
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var notifService = scope.ServiceProvider.GetRequiredService<ICrmNotificationService>();
            var now = DateTime.UtcNow;
            var in30Min = now.AddMinutes(30);
            var in20Min = now.AddMinutes(20);

            // ── #1 Activity Expiring in 30 min ──
            await CheckExpiringActivitiesAsync(context, notifService, now, in30Min);

            // ── #10 Upcoming Meeting in 20 min ──
            await CheckUpcomingMeetingsAsync(context, notifService, now, in20Min);

            // ── #9 Deadline Missed ──
            await CheckDeadlineMissedAsync(context, notifService, now);
        }

        private async Task CheckExpiringActivitiesAsync(AppDbContext context, ICrmNotificationService notifService, DateTime now, DateTime in30Min)
        {
            try
            {
                // Tasks ending within 30 min
                var expiringTasks = await context.Tasks
                    .Where(t => !t.IsDeleted && t.IsActive
                        && t.EndDate.HasValue
                        && t.EndDate.Value > now && t.EndDate.Value <= in30Min)
                    .Select(t => new { t.Id, t.Subject, t.LeadId, t.CompanyId, t.CreatedByUserId })
                    .ToListAsync();

                foreach (var task in expiringTasks)
                {
                    // Check if notification already sent (prevent duplicates)
                    var alreadySent = await context.Notifications
                        .AnyAsync(n => n.RelatedEntityId == task.Id && n.Type == "ActivityExpiring" && !n.IsDeleted);
                    if (alreadySent) continue;

                    if (Guid.TryParse(task.CreatedByUserId, out var userId))
                    {
                        await notifService.NotifyActivityExpiringSoonAsync(
                            task.Id, "Task", task.Subject ?? "Untitled Task",
                            task.LeadId, userId, task.CompanyId);
                    }
                }

                // Locations ending within 30 min
                var expiringLocations = await context.Locations
                    .Where(l => !l.IsDeleted && l.IsActive
                        && l.EndDate.HasValue
                        && l.EndDate.Value > now && l.EndDate.Value <= in30Min)
                    .Select(l => new { l.Id, l.LocationName, l.LeadId, l.CompanyId, l.CreatedByUserId })
                    .ToListAsync();

                foreach (var loc in expiringLocations)
                {
                    var alreadySent = await context.Notifications
                        .AnyAsync(n => n.RelatedEntityId == loc.Id && n.Type == "ActivityExpiring" && !n.IsDeleted);
                    if (alreadySent) continue;

                    if (Guid.TryParse(loc.CreatedByUserId, out var userId))
                    {
                        await notifService.NotifyActivityExpiringSoonAsync(
                            loc.Id, "Location Visit", loc.LocationName ?? "Untitled Visit",
                            loc.LeadId, userId, loc.CompanyId);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking expiring activities");
            }
        }

        private async Task CheckUpcomingMeetingsAsync(AppDbContext context, ICrmNotificationService notifService, DateTime now, DateTime in20Min)
        {
            try
            {
                var upcomingMeetings = await context.Meetings
                    .Where(m => !m.IsDeleted && m.IsActive
                        && m.MeetingDate > now && m.MeetingDate <= in20Min)
                    .Select(m => new { m.Id, m.Subject, m.LeadId, m.CompanyId, m.CreatedByUserId })
                    .ToListAsync();

                foreach (var meeting in upcomingMeetings)
                {
                    var alreadySent = await context.Notifications
                        .AnyAsync(n => n.RelatedEntityId == meeting.Id && n.Type == "UpcomingMeeting" && !n.IsDeleted);
                    if (alreadySent) continue;

                    if (Guid.TryParse(meeting.CreatedByUserId, out var userId))
                    {
                        await notifService.NotifyUpcomingMeetingAsync(
                            meeting.Id, meeting.Subject ?? "Untitled Meeting",
                            meeting.LeadId, userId, meeting.CompanyId);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking upcoming meetings");
            }
        }

        private async Task CheckDeadlineMissedAsync(AppDbContext context, ICrmNotificationService notifService, DateTime now)
        {
            try
            {
                // Tasks past deadline (EndDate < now) that haven't been notified
                var missedTasks = await context.Tasks
                    .Where(t => !t.IsDeleted && t.IsActive
                        && t.EndDate.HasValue && t.EndDate.Value < now
                        && t.ApprovalStatus != "0")
                    .Select(t => new { t.Id, t.Subject, t.LeadId, t.CompanyId, t.CreatedByUserId })
                    .ToListAsync();

                foreach (var task in missedTasks)
                {
                    var alreadySent = await context.Notifications
                        .AnyAsync(n => n.RelatedEntityId == task.Id 
                            && n.Type == "DeadlineMissed" 
                            && !n.IsDeleted
                            && n.DateAdded >= now.AddDays(-1));
                    if (alreadySent) continue;

                    if (Guid.TryParse(task.CreatedByUserId, out var userId))
                    {
                        await notifService.NotifyDeadlineMissedAsync(
                            task.Id, "Task", task.Subject ?? "Untitled Task",
                            task.LeadId, userId, task.CompanyId);
                    }
                }

                // Leads past EndDate
                var missedLeads = await context.Leads
                    .Where(l => !l.IsDeleted && l.IsActive
                        && l.EndDate.HasValue && l.EndDate.Value < now
                        && l.IsClosed != true)
                    .Select(l => new { l.Id, l.CompanyName, l.CompanyId, l.LeadAssignedUserId })
                    .ToListAsync();

                foreach (var lead in missedLeads)
                {
                    var alreadySent = await context.Notifications
                        .AnyAsync(n => n.RelatedEntityId == lead.Id 
                            && n.Type == "DeadlineMissed" 
                            && !n.IsDeleted
                            && n.DateAdded >= now.AddDays(-1));
                    if (alreadySent) continue;

                    if (lead.LeadAssignedUserId.HasValue)
                    {
                        await notifService.NotifyDeadlineMissedAsync(
                            lead.Id, "Lead", lead.CompanyName ?? "Untitled Lead",
                            lead.Id, lead.LeadAssignedUserId.Value, lead.CompanyId);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking missed deadlines");
            }
        }

        /// <summary>Slow checks: inactive leads (daily), weekly summary, monthly report</summary>
        private async Task RunSlowChecksAsync()
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var notifService = scope.ServiceProvider.GetRequiredService<ICrmNotificationService>();
            var now = DateTime.UtcNow;

            // ── #6 Inactive leads (run once per day at ~8 AM UTC) ──
            if (now.Hour == 8 && now.Minute < 5)
            {
                await CheckInactiveLeadsAsync(context, notifService, now);
            }

            // ── #3 Weekly summary (run every Monday at 9 AM UTC) ──
            if (now.DayOfWeek == DayOfWeek.Monday && now.Hour == 9 && now.Minute < 5)
            {
                var companies = await context.Companies.Where(c => !c.IsDeleted && c.IsActive).Select(c => c.Id).ToListAsync();
                foreach (var companyId in companies)
                {
                    await notifService.SendWeeklyActivitySummaryAsync(companyId);
                }
            }

            // ── #12 Monthly inactive report (run 1st of month at 10 AM UTC) ──
            if (now.Day == 1 && now.Hour == 10 && now.Minute < 5)
            {
                var companies = await context.Companies.Where(c => !c.IsDeleted && c.IsActive).Select(c => c.Id).ToListAsync();
                foreach (var companyId in companies)
                {
                    await notifService.SendMonthlyInactiveLeadReportAsync(companyId);
                }
            }
        }

        private async Task CheckInactiveLeadsAsync(AppDbContext context, ICrmNotificationService notifService, DateTime now)
        {
            try
            {
                var fiveDaysAgo = now.AddDays(-5);
                var threeDaysAgo = now.AddDays(-3);

                var activeLeads = await context.Leads
                    .Where(l => !l.IsDeleted && l.IsActive && l.IsClosed != true && l.LeadAssignedUserId.HasValue)
                    .Select(l => new { l.Id, l.CompanyName, l.CompanyId, l.LeadAssignedUserId })
                    .ToListAsync();

                foreach (var lead in activeLeads)
                {
                    // Check if already notified in the last 3 days
                    var recentNotif = await context.Notifications
                        .AnyAsync(n => n.RelatedEntityId == lead.Id
                            && n.Type == "InactiveLead"
                            && !n.IsDeleted
                            && n.DateAdded >= threeDaysAgo);
                    if (recentNotif) continue;

                    // Find last activity date
                    var lastActivityDates = new List<DateTime?>();

                    var lastTask = await context.Tasks.Where(t => t.LeadId == lead.Id && !t.IsDeleted).MaxAsync(t => (DateTime?)t.DateAdded);
                    var lastMeeting = await context.Meetings.Where(m => m.LeadId == lead.Id && !m.IsDeleted).MaxAsync(m => (DateTime?)m.DateAdded);
                    var lastCall = await context.Calls.Where(c => c.LeadId == lead.Id && !c.IsDeleted).MaxAsync(c => (DateTime?)c.DateAdded);
                    var lastEmail = await context.EmailActivities.Where(e => e.LeadId == lead.Id && !e.IsDeleted).MaxAsync(e => (DateTime?)e.DateAdded);
                    var lastLocation = await context.Locations.Where(l2 => l2.LeadId == lead.Id && !l2.IsDeleted).MaxAsync(l2 => (DateTime?)l2.DateAdded);

                    lastActivityDates.AddRange(new[] { lastTask, lastMeeting, lastCall, lastEmail, lastLocation });
                    var lastActivity = lastActivityDates.Where(d => d.HasValue).DefaultIfEmpty(null).Max();

                    if (lastActivity == null || lastActivity < fiveDaysAgo)
                    {
                        var inactiveDays = lastActivity == null ? 5 : (int)(now - lastActivity.Value).TotalDays;

                        await notifService.NotifyInactiveLeadAsync(
                            lead.Id, lead.CompanyName ?? "Unknown Lead",
                            inactiveDays, lead.LeadAssignedUserId!.Value, lead.CompanyId);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking inactive leads");
            }
        }
    }
}
