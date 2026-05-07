using CRM.Application.DTOs;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Services
{
    public class LeadScoringService : ILeadScoringService
    {
        private readonly AppDbContext _context;
        private readonly IFirmographicScoringService _firmographicService;
        private readonly IBehavioralScoringService _behavioralService;

        public LeadScoringService(
            AppDbContext context,
            IFirmographicScoringService firmographicService,
            IBehavioralScoringService behavioralService)
        {
            _context = context;
            _firmographicService = firmographicService;
            _behavioralService = behavioralService;
        }

        public async Task<LeadScore> CalculateLeadScoreAsync(Guid leadId, Guid companyId)
        {
            var lead = await _context.Leads
                .Include(l => l.Pipeline)
                .FirstOrDefaultAsync(l => l.Id == leadId && l.CompanyId == companyId);

            if (lead == null)
                throw new Exception("Lead not found");

            // Get or create lead score record
            var leadScore = await _context.LeadScores
                .FirstOrDefaultAsync(ls => ls.LeadId == leadId);

            if (leadScore == null)
            {
                leadScore = new LeadScore
                {
                    LeadId = leadId,
                    CompanyId = companyId,
                    FirstTouchDate = lead.DateAdded ?? DateTime.UtcNow,
                    DateAdded = DateTime.UtcNow,
                    IsActive = true
                };
                _context.LeadScores.Add(leadScore);
            }

            // Store previous score for velocity calculation
            leadScore.PreviousTotalScore = leadScore.TotalScore;

            // Calculate firmographic score
            leadScore.FirmographicScore = await CalculateFirmographicScoreAsync(leadId, companyId);

            // Calculate behavioral score
            leadScore.RawBehavioralScore = await CalculateBehavioralScoreAsync(leadId);

            // Get weeks since last engagement
            leadScore.WeeksSinceLastEngagement = await _behavioralService.GetWeeksSinceLastEngagementAsync(leadId);
            leadScore.LastEngagementDate = await _behavioralService.GetLastEngagementDateAsync(leadId);

            // Apply decay to behavioral score
            leadScore.DecayedBehavioralScore = await ApplyDecayAsync(
                leadScore.RawBehavioralScore,
                leadScore.WeeksSinceLastEngagement,
                leadScore.DecayConstant
            );

            // Calculate total score
            leadScore.TotalScore = leadScore.FirmographicScore + leadScore.DecayedBehavioralScore;

            // Determine band
            leadScore.Band = await DetermineBandAsync(leadScore.TotalScore);

            // Calculate velocity
            leadScore.ScoreVelocity = await CalculateVelocityAsync(leadId);

            leadScore.LastCalculatedAt = DateTime.UtcNow;
            leadScore.DateUpdated = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            // Save to history
            await SaveScoreHistoryAsync(leadScore);

            return leadScore;
        }

        public async Task<LeadScore?> GetLeadScoreAsync(Guid leadId)
        {
            return await _context.LeadScores
                .Include(ls => ls.Lead)
                .FirstOrDefaultAsync(ls => ls.LeadId == leadId);
        }

        public async Task<List<LeadScore>> GetLeadScoresByCompanyAsync(Guid companyId, string? band = null)
        {
            var query = _context.LeadScores
                .Include(ls => ls.Lead)
                .Where(ls => ls.CompanyId == companyId && ls.IsActive);

            if (!string.IsNullOrWhiteSpace(band))
            {
                query = query.Where(ls => ls.Band == band);
            }

            return await query
                .OrderByDescending(ls => ls.TotalScore)
                .ToListAsync();
        }

        public async Task<LeadScore> RecalculateLeadScoreAsync(Guid leadId)
        {
            var leadScore = await _context.LeadScores
                .Include(ls => ls.Lead)
                .FirstOrDefaultAsync(ls => ls.LeadId == leadId);

            if (leadScore == null)
                throw new Exception("Lead score not found");

            return await CalculateLeadScoreAsync(leadId, leadScore.CompanyId);
        }

        public async Task<int> RecalculateAllLeadScoresAsync(Guid companyId)
        {
            var leads = await _context.Leads
                .Where(l => l.CompanyId == companyId && l.IsActive)
                .Select(l => new { l.Id, l.CompanyId })
                .ToListAsync();

            int count = 0;
            foreach (var lead in leads)
            {
                try
                {
                    await CalculateLeadScoreAsync(lead.Id, lead.CompanyId);
                    count++;
                }
                catch
                {
                    // Log error but continue with other leads
                    continue;
                }
            }

            return count;
        }

        public async Task<int> CalculateFirmographicScoreAsync(Guid leadId, Guid companyId)
        {
            var lead = await _context.Leads.FindAsync(leadId);
            if (lead == null)
                return 0;

            // Find associated ClientCompany
            var clientCompany = await _context.ClientCompanies
                .FirstOrDefaultAsync(cc => cc.CompName == lead.CompanyName && cc.CompanyId == companyId);

            if (clientCompany == null)
                return 0;

            // Get or create firmographic profile
            var profile = await _firmographicService.GetOrCreateProfileAsync(clientCompany.Id, companyId);

            // If profile is empty, calculate scores from available data
            if (profile.TotalFirmographicScore == 0)
            {
                int roleScore = await _firmographicService.GetRoleScoreAsync(lead.Designation, companyId);
                int companySizeScore = await _firmographicService.GetCompanySizeScoreAsync(clientCompany.OrganizationSize);
                int geographyScore = await _firmographicService.GetGeographyScoreAsync(lead.ZoneId, lead.AreaId, companyId);
                
                // Update profile
                profile.RoleScore = roleScore;
                profile.RoleDecisionPower = lead.Designation;
                profile.CompanySizeScore = companySizeScore;
                profile.CompanySizeCategory = clientCompany.OrganizationSize;
                profile.GeographyScore = geographyScore;
                profile.TotalFirmographicScore = roleScore + companySizeScore + geographyScore;
                profile.LastUpdatedAt = DateTime.UtcNow;
                
                await _context.SaveChangesAsync();
            }

            return profile.TotalFirmographicScore;
        }

        public async Task<int> CalculateBehavioralScoreAsync(Guid leadId)
        {
            return await _behavioralService.CalculateRawBehavioralScoreAsync(leadId);
        }

        public async Task<decimal> ApplyDecayAsync(int rawBehavioralScore, int weeksSinceEngagement, decimal decayConstant)
        {
            // Formula: BS(t) = BSraw × e^(-λt)
            // where t = weeks since last engagement, λ = decay constant (default 0.1)
            
            if (rawBehavioralScore == 0)
                return 0;

            var decayFactor = Math.Exp(-(double)decayConstant * weeksSinceEngagement);
            var decayedScore = rawBehavioralScore * (decimal)decayFactor;

            return await Task.FromResult(Math.Round(decayedScore, 2));
        }

        public async Task<string> DetermineBandAsync(decimal totalScore)
        {
            // Default thresholds:
            // HOT: TS ≥ 60
            // WARM: 40 ≤ TS < 60
            // COLD: TS < 40

            if (totalScore >= 60)
                return "HOT";
            else if (totalScore >= 40)
                return "WARM";
            else
                return "COLD";

            await Task.CompletedTask;
        }

        public async Task<decimal?> CalculateVelocityAsync(Guid leadId)
        {
            // Get last two score history records
            var history = await _context.LeadScoreHistories
                .Where(h => h.LeadId == leadId)
                .OrderByDescending(h => h.CalculatedAt)
                .Take(2)
                .ToListAsync();

            if (history.Count < 2)
                return null;

            var current = history[0];
            var previous = history[1];

            var scoreDiff = current.TotalScore - previous.TotalScore;
            var timeDiff = (current.CalculatedAt - previous.CalculatedAt).TotalDays / 7; // Convert to weeks

            if (timeDiff == 0)
                return null;

            return Math.Round(scoreDiff / (decimal)timeDiff, 2);
        }

        public async Task SaveScoreHistoryAsync(LeadScore leadScore)
        {
            var history = new LeadScoreHistory
            {
                LeadId = leadScore.LeadId,
                CompanyId = leadScore.CompanyId,
                FirmographicScore = leadScore.FirmographicScore,
                RawBehavioralScore = leadScore.RawBehavioralScore,
                DecayedBehavioralScore = leadScore.DecayedBehavioralScore,
                TotalScore = leadScore.TotalScore,
                Band = leadScore.Band,
                ScoreVelocity = leadScore.ScoreVelocity,
                WeeksSinceLastEngagement = leadScore.WeeksSinceLastEngagement,
                CalculatedAt = DateTime.UtcNow,
                CalculationTrigger = "Automatic"
            };

            _context.LeadScoreHistories.Add(history);
            await _context.SaveChangesAsync();
        }

        public async Task<List<LeadScoreHistory>> GetScoreHistoryAsync(Guid leadId, int? limit = null)
        {
            var query = _context.LeadScoreHistories
                .Where(h => h.LeadId == leadId)
                .OrderByDescending(h => h.CalculatedAt);

            if (limit.HasValue)
            {
                query = (IOrderedQueryable<LeadScoreHistory>)query.Take(limit.Value);
            }

            return await query.ToListAsync();
        }
    }
}
