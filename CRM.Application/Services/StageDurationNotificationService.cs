using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Services
{
    /// <summary>
    /// Background service that runs every 24 hours and sends notifications
    /// when a lead stays in any stage longer than the configured duration
    /// </summary>
    public class StageDurationNotificationService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<StageDurationNotificationService> _logger;
        private readonly TimeSpan _interval = TimeSpan.FromHours(24);

        public StageDurationNotificationService(IServiceScopeFactory scopeFactory, ILogger<StageDurationNotificationService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Wait 1 minute before first run to allow app to fully start
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                await ProcessStageDurationNotifications();
                await Task.Delay(_interval, stoppingToken);
            }
        }

        private async Task ProcessStageDurationNotifications()
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var now = DateTime.UtcNow;

                // Get all active leads with pipelines that have stage duration configured
                var leadsToCheck = await context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted
                        && l.IsClosed != true
                        && l.Pipeline != null
                        && l.CurrentStageEnteredAt.HasValue
                        && l.StageDurationNotifiedAt == null) // Only notify once per stage
                    .ToListAsync();

                foreach (var lead in leadsToCheck)
                {
                    if (lead.Pipeline == null || string.IsNullOrEmpty(lead.Pipeline.Stage))
                        continue;

                    var stageDurationDays = lead.Pipeline.StageDurationDays > 0 
                        ? lead.Pipeline.StageDurationDays 
                        : 15; // Default to 15 days

                    var daysInCurrentStage = (now - lead.CurrentStageEnteredAt!.Value).TotalDays;

                    // Check if lead has been in current stage longer than configured duration
                    if (daysInCurrentStage >= stageDurationDays)
                    {
                        var stages = lead.Pipeline.Stage
                            .Split(',', StringSplitOptions.RemoveEmptyEntries)
                            .Select(s => s.Trim())
                            .ToArray();

                        var currentStageName = lead.CurrentStage >= 0 && lead.CurrentStage < stages.Length
                            ? stages[lead.CurrentStage]
                            : "Unknown Stage";

                        var assignedUserId = await GetAssignedUserId(context, lead);

                        if (assignedUserId.HasValue)
                        {
                            // Mark as notified to prevent duplicate notifications
                            lead.StageDurationNotifiedAt = now;

                            await CreateNotification(context, lead, assignedUserId.Value,
                                title: "Stage Duration Reminder",
                                message: $"Lead \"{lead.CompanyName ?? lead.LeadNumber}\" has been in \"{currentStageName}\" stage for {Math.Floor(daysInCurrentStage)} days. Please review and take action.",
                                type: "StageDurationReminder",
                                stageName: currentStageName,
                                daysInStage: (int)Math.Floor(daysInCurrentStage));

                            _logger.LogInformation(
                                "Stage duration notification sent for Lead {LeadId} in stage {StageName} for {Days} days.",
                                lead.Id, currentStageName, Math.Floor(daysInCurrentStage));
                        }
                    }
                }

                await context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in StageDurationNotificationService");
            }
        }

        private static async Task<Guid?> GetAssignedUserId(AppDbContext context, Lead lead)
        {
            if (string.IsNullOrEmpty(lead.LeadAssigned)) return null;

            var user = await context.Users
                .Where(u => u.FullName == lead.LeadAssigned && !u.IsDeleted)
                .Select(u => (Guid?)u.Id)
                .FirstOrDefaultAsync();

            return user;
        }

        private static async Task CreateNotification(AppDbContext context, Lead lead, Guid userId,
            string title, string message, string type, string stageName, int daysInStage)
        {
            var notification = new Notification
            {
                UserId = userId,
                Title = title,
                Message = message,
                Type = type,
                RelatedEntityId = lead.Id,
                ActionUrl = $"/Lead/Pipeline/{lead.Id}",
                IsRead = false,
                CompanyId = lead.CompanyId,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow,
                IsActive = true,
                IsDeleted = false
            };

            context.Notifications.Add(notification);
        }
    }
}
