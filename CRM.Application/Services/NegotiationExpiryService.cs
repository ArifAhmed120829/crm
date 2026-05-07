using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Services
{
    /// <summary>
    /// Background service that runs every 24 hours and:
    /// 1. Sends a warning notification at day 7 to the assigned user
    /// 2. Rolls back to Proposal and notifies at day 15 if still in Negotiation
    /// </summary>
    public class NegotiationExpiryService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<NegotiationExpiryService> _logger;
        private readonly TimeSpan _interval = TimeSpan.FromHours(24);

        public NegotiationExpiryService(IServiceScopeFactory scopeFactory, ILogger<NegotiationExpiryService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await ProcessNegotiationLeads();
                await Task.Delay(_interval, stoppingToken);
            }
        }

        private async Task ProcessNegotiationLeads()
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var now = DateTime.UtcNow;
                var warningCutoff = now.AddDays(-7);
                var expiryCutoff = now.AddDays(-15);

                var leadsInNegotiation = await context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted
                        && l.NegotiationEnteredAt.HasValue
                        && l.IsClosed != true)
                    .ToListAsync();

                foreach (var lead in leadsInNegotiation)
                {
                    if (lead.Pipeline == null || string.IsNullOrEmpty(lead.Pipeline.Stage)) continue;

                    var stages = lead.Pipeline.Stage
                        .Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => s.Trim())
                        .ToArray();

                    var negotiationIndex = Array.FindIndex(stages,
                        s => s.Equals("Negotiation", StringComparison.OrdinalIgnoreCase));

                    if (negotiationIndex <= 0) continue;

                    var assignedUserId = await GetAssignedUserId(context, lead);

                    // --- 15-day expiry: roll back to Proposal ---
                    if (lead.NegotiationEnteredAt!.Value <= expiryCutoff)
                    {
                        lead.CurrentStage = negotiationIndex - 1;
                        lead.NegotiationEnteredAt = null;
                        lead.NegotiationWarningNotifiedAt = null;

                        if (assignedUserId.HasValue)
                        {
                            await CreateNotification(context, lead, assignedUserId.Value,
                                title: "Lead Moved Back to Proposal",
                                message: $"Lead \"{lead.CompanyName ?? lead.LeadNumber}\" has been automatically moved back to Proposal stage because it stayed in Negotiation for 15 days without closing.",
                                type: "NegotiationExpired");
                        }

                        _logger.LogInformation("Lead {LeadId} rolled back to Proposal after 15-day expiry.", lead.Id);
                        continue;
                    }

                    // --- 7-day warning: notify once ---
                    if (lead.NegotiationEnteredAt!.Value <= warningCutoff
                        && lead.NegotiationWarningNotifiedAt == null
                        && assignedUserId.HasValue)
                    {
                        lead.NegotiationWarningNotifiedAt = now;

                        await CreateNotification(context, lead, assignedUserId.Value,
                            title: "Negotiation Stage Warning",
                            message: $"Lead \"{lead.CompanyName ?? lead.LeadNumber}\" has been in Negotiation for 7 days. Move it to Closed (Win/Lose) within 8 more days, otherwise it will automatically return to Proposal.",
                            type: "NegotiationWarning");

                        _logger.LogInformation("7-day warning notification sent for Lead {LeadId}.", lead.Id);
                    }
                }

                await context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in NegotiationExpiryService");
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
            string title, string message, string type)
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
