using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Services
{
    /// <summary>
    /// Simple service for calculating lead scores based on manual checkbox inputs
    /// </summary>
    public class LeadScoringSimpleService
    {
        private readonly AppDbContext _context;
        private readonly CRM.Application.Services.ICrmNotificationService _notificationService;

        public LeadScoringSimpleService(AppDbContext context, CRM.Application.Services.ICrmNotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        /// <summary>
        /// Calculate and update lead score based on checkbox values
        /// </summary>
        public async Task<Lead> CalculateLeadScoreAsync(Guid leadId)
        {
            var lead = await _context.Leads.FindAsync(leadId);
            if (lead == null)
                throw new Exception("Lead not found");

            // Calculate Firmographic Score (X-axis) - Max: 50
            int firmographicScore = 0;

            // R - Role / Decision Power (max 20)
            if (lead.HasDecisionMakerRole)
                firmographicScore += 20;
            else if (lead.HasExecutiveRole)
                firmographicScore += 15;
            else if (lead.HasManagerRole)
                firmographicScore += 5;

            // C - Company Size (max 15)
            if (lead.IsLargeCompany)
                firmographicScore += 15;
            else if (lead.IsMediumCompany)
                firmographicScore += 13;
            else if (lead.IsSmallCompany)
                firmographicScore += 10;

            // I - Industry Fit Score (0-5)
            firmographicScore += Math.Min(Math.Max(lead.IndustryFitScore, 0), 5);

            // G - Geography Score (0-5)
            firmographicScore += Math.Min(Math.Max(lead.GeographyScore, 0), 5);

            // B - Budget Signal (0 or 5)
            if (lead.HasBudgetConfirmed)
                firmographicScore += 5;

            // Calculate Behavioral Score (Y-axis) - Max: 37
            int behavioralScore = 0;

            if (lead.HasProductPageVisit)
                behavioralScore += 10;

            if (lead.HasPricingPageVisit)
                behavioralScore += 5;

            if (lead.HasEmailReply)
                behavioralScore += 7;

            if (lead.HasEmailEngagement)
                behavioralScore += 5;

            if (lead.HasDemoAttended)
                behavioralScore += 5;

            if (lead.HasIntentSignal)
                behavioralScore += 5;

            // Calculate Total Score
            int totalScore = firmographicScore + behavioralScore;

            // Determine Band
            string band = DetermineBand(totalScore);

            // Update lead
            lead.FirmographicScore = firmographicScore;
            lead.BehavioralScore = behavioralScore;
            lead.TotalLeadScore = totalScore;
            lead.LeadScoreBand = band;
            lead.LastScoreCalculatedAt = DateTime.UtcNow;
            lead.DateUpdated = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            // Notify if lead is HOT (and wasn't just notified)
            if (band == "HOT")
            {
                try
                {
                    var alreadyNotified = await _context.Notifications.AnyAsync(n => n.RelatedEntityId == lead.Id && n.Type == "LeadHot" && !n.IsDeleted);
                    if (!alreadyNotified)
                    {
                        var sdrId = Guid.TryParse(lead.LeadAssignedUserId?.ToString() ?? "", out var parsed) ? parsed : Guid.Empty;
                        await _notificationService.NotifyLeadTurnedHotAsync(lead.Id, lead.CompanyName ?? "Unknown", sdrId, lead.CompanyId);
                    }
                }
                catch (Exception ex) { Console.WriteLine($"Error sending HOT lead notification: {ex.Message}"); }
            }

            return lead;
        }

        /// <summary>
        /// Calculate scores for all leads in a company
        /// </summary>
        public async Task<int> RecalculateAllLeadScoresAsync(Guid companyId)
        {
            var leads = await _context.Leads
                .Where(l => l.CompanyId == companyId && !l.IsDeleted)
                .ToListAsync();

            int count = 0;
            foreach (var lead in leads)
            {
                try
                {
                    await CalculateLeadScoreAsync(lead.Id);
                    count++;
                }
                catch
                {
                    continue;
                }
            }

            return count;
        }

        /// <summary>
        /// Get lead score with breakdown
        /// </summary>
        public async Task<LeadScoreBreakdown?> GetLeadScoreBreakdownAsync(Guid leadId)
        {
            var lead = await _context.Leads.FindAsync(leadId);

            if (lead == null)
                return null;

            return new LeadScoreBreakdown
            {
                LeadId = lead.Id,
                LeadNumber = lead.LeadNumber,
                CompanyName = lead.CompanyName,
                OwnerName = lead.OwnerName,
                FirmographicScore = lead.FirmographicScore,
                BehavioralScore = lead.BehavioralScore,
                TotalScore = lead.TotalLeadScore,
                Band = lead.LeadScoreBand,
                LastCalculatedAt = lead.LastScoreCalculatedAt,
                
                // Firmographic breakdown
                RoleScore = lead.HasDecisionMakerRole ? 20 : lead.HasExecutiveRole ? 15 : lead.HasManagerRole ? 5 : 0,
                RoleType = lead.HasDecisionMakerRole ? "Decision Maker" : lead.HasExecutiveRole ? "Executive" : lead.HasManagerRole ? "Manager" : "Other",
                CompanySizeScore = lead.IsLargeCompany ? 15 : lead.IsMediumCompany ? 13 : lead.IsSmallCompany ? 10 : 0,
                CompanySizeType = lead.IsLargeCompany ? "500+" : lead.IsMediumCompany ? "51-500" : lead.IsSmallCompany ? "0-50" : "Unknown",
                IndustryFitScore = lead.IndustryFitScore,
                GeographyScore = lead.GeographyScore,
                BudgetScore = lead.HasBudgetConfirmed ? 5 : 0,
                
                // Behavioral breakdown
                HasProductPageVisit = lead.HasProductPageVisit,
                HasPricingPageVisit = lead.HasPricingPageVisit,
                HasEmailReply = lead.HasEmailReply,
                HasEmailEngagement = lead.HasEmailEngagement,
                HasDemoAttended = lead.HasDemoAttended,
                HasIntentSignal = lead.HasIntentSignal
            };
        }

        /// <summary>
        /// Get leads by band
        /// </summary>
        public async Task<List<LeadScoreSummary>> GetLeadsByBandAsync(Guid companyId, string? band = null)
        {
            var query = _context.Leads
                .Where(l => l.CompanyId == companyId && !l.IsDeleted);

            if (!string.IsNullOrWhiteSpace(band))
            {
                query = query.Where(l => l.LeadScoreBand == band);
            }

            var leads = await query
                .OrderByDescending(l => l.TotalLeadScore)
                .ToListAsync();

            return leads.Select(l => new LeadScoreSummary
            {
                LeadId = l.Id,
                LeadNumber = l.LeadNumber,
                CompanyName = l.CompanyName,
                OwnerName = l.OwnerName,
                Designation = l.Designation,
                TotalScore = l.TotalLeadScore,
                Band = l.LeadScoreBand,
                FirmographicScore = l.FirmographicScore,
                BehavioralScore = l.BehavioralScore,
                LastCalculatedAt = l.LastScoreCalculatedAt
            }).ToList();
        }

        /// <summary>
        /// Get dashboard statistics
        /// </summary>
        public async Task<LeadScoringDashboardStats> GetDashboardStatsAsync(Guid companyId)
        {
            var leads = await _context.Leads
                .Where(l => l.CompanyId == companyId && !l.IsDeleted)
                .ToListAsync();

            return new LeadScoringDashboardStats
            {
                TotalLeads = leads.Count,
                HotLeads = leads.Count(l => l.LeadScoreBand == "HOT"),
                WarmLeads = leads.Count(l => l.LeadScoreBand == "WARM"),
                ColdLeads = leads.Count(l => l.LeadScoreBand == "COLD"),
                AverageScore = leads.Any() ? (decimal)leads.Average(l => l.TotalLeadScore) : 0,
                AverageFirmographicScore = leads.Any() ? (decimal)leads.Average(l => l.FirmographicScore) : 0,
                AverageBehavioralScore = leads.Any() ? (decimal)leads.Average(l => l.BehavioralScore) : 0,
                TopLeads = leads
                    .OrderByDescending(l => l.TotalLeadScore)
                    .Take(10)
                    .Select(l => new LeadScoreSummary
                    {
                        LeadId = l.Id,
                        LeadNumber = l.LeadNumber,
                        CompanyName = l.CompanyName,
                        OwnerName = l.OwnerName,
                        TotalScore = l.TotalLeadScore,
                        Band = l.LeadScoreBand
                    })
                    .ToList()
            };
        }

        private string DetermineBand(int totalScore)
        {
            if (totalScore >= 60)
                return "HOT";
            else if (totalScore >= 40)
                return "WARM";
            else
                return "COLD";
        }
    }

    // DTOs for lead scoring
    public class LeadScoreBreakdown
    {
        public Guid LeadId { get; set; }
        public string? LeadNumber { get; set; }
        public string? CompanyName { get; set; }
        public string? OwnerName { get; set; }
        public int FirmographicScore { get; set; }
        public int BehavioralScore { get; set; }
        public int TotalScore { get; set; }
        public string Band { get; set; } = "COLD";
        public DateTime? LastCalculatedAt { get; set; }
        
        // Firmographic details
        public int RoleScore { get; set; }
        public string? RoleType { get; set; }
        public int CompanySizeScore { get; set; }
        public string? CompanySizeType { get; set; }
        public int IndustryFitScore { get; set; }
        public int GeographyScore { get; set; }
        public int BudgetScore { get; set; }
        
        // Behavioral details
        public bool HasProductPageVisit { get; set; }
        public bool HasPricingPageVisit { get; set; }
        public bool HasEmailReply { get; set; }
        public bool HasEmailEngagement { get; set; }
        public bool HasDemoAttended { get; set; }
        public bool HasIntentSignal { get; set; }
    }

    public class LeadScoreSummary
    {
        public Guid LeadId { get; set; }
        public string? LeadNumber { get; set; }
        public string? CompanyName { get; set; }
        public string? OwnerName { get; set; }
        public string? Designation { get; set; }
        public int TotalScore { get; set; }
        public string Band { get; set; } = "COLD";
        public int FirmographicScore { get; set; }
        public int BehavioralScore { get; set; }
        public DateTime? LastCalculatedAt { get; set; }
    }

    public class LeadScoringDashboardStats
    {
        public int TotalLeads { get; set; }
        public int HotLeads { get; set; }
        public int WarmLeads { get; set; }
        public int ColdLeads { get; set; }
        public decimal AverageScore { get; set; }
        public decimal AverageFirmographicScore { get; set; }
        public decimal AverageBehavioralScore { get; set; }
        public List<LeadScoreSummary> TopLeads { get; set; } = new();
    }
}
