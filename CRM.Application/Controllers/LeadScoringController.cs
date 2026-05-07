using CRM.Application.Attributes;
using CRM.Application.DTOs;
using CRM.Application.Services;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
    public class LeadScoringController : Controller
    {
        private readonly AppDbContext _context;
        private readonly ILeadScoringService _leadScoringService;
        private readonly IFirmographicScoringService _firmographicService;
        private readonly IBehavioralScoringService _behavioralService;

        public LeadScoringController(
            AppDbContext context,
            ILeadScoringService leadScoringService,
            IFirmographicScoringService firmographicService,
            IBehavioralScoringService behavioralService)
        {
            _context = context;
            _leadScoringService = leadScoringService;
            _firmographicService = firmographicService;
            _behavioralService = behavioralService;
        }

        private Guid GetCurrentCompanyId()
        {
            var companyIdClaim = User.FindFirst("CompanyId")?.Value;
            return Guid.TryParse(companyIdClaim, out var companyId) ? companyId : Guid.Empty;
        }

        #region Lead Score APIs

        /// <summary>
        /// GET: /LeadScoring/GetScore/{leadId}
        /// Get detailed lead score with breakdown
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetScore(Guid leadId)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var leadScore = await _leadScoringService.GetLeadScoreAsync(leadId);

                if (leadScore == null)
                {
                    // Calculate if not exists
                    leadScore = await _leadScoringService.CalculateLeadScoreAsync(leadId, companyId);
                }

                // Get firmographic breakdown
                var lead = await _context.Leads.FindAsync(leadId);
                var clientCompany = await _context.ClientCompanies
                    .FirstOrDefaultAsync(cc => cc.CompName == lead.CompanyName && cc.CompanyId == companyId);

                FirmographicBreakdownDto? firmographicBreakdown = null;
                if (clientCompany != null)
                {
                    var profile = await _firmographicService.GetProfileAsync(clientCompany.Id);
                    if (profile != null)
                    {
                        firmographicBreakdown = new FirmographicBreakdownDto
                        {
                            RoleScore = profile.RoleScore,
                            RoleDecisionPower = profile.RoleDecisionPower,
                            CompanySizeScore = profile.CompanySizeScore,
                            CompanySizeCategory = profile.CompanySizeCategory,
                            IndustryFitScore = profile.IndustryFitScore,
                            IndustryCategory = profile.IndustryCategory,
                            GeographyScore = profile.GeographyScore,
                            GeographyRegion = profile.GeographyRegion,
                            BudgetScore = profile.BudgetScore,
                            HasBudgetConfirmed = profile.HasBudgetConfirmed
                        };
                    }
                }

                // Get behavioral breakdown
                var signals = await _behavioralService.GetLeadSignalsAsync(leadId);
                var behavioralBreakdown = new BehavioralBreakdownDto
                {
                    ProductPageVisits = signals.Count(s => s.SignalType == "ProductPageVisit"),
                    PricingPageVisits = signals.Count(s => s.SignalType == "PricingPageVisit"),
                    EmailReplies = signals.Count(s => s.SignalType == "EmailReply"),
                    EmailEngagements = signals.Count(s => s.SignalType == "EmailEngagement"),
                    DemosAttended = signals.Count(s => s.SignalType == "DemoAttended"),
                    IntentSignals = signals.Count(s => s.SignalType == "IntentSignal"),
                    RecentSignals = signals.Take(10).Select(s => new RecentSignalDto
                    {
                        SignalType = s.SignalType,
                        SignalValue = s.SignalValue,
                        OccurredAt = s.OccurredAt,
                        Source = s.Source
                    }).ToList()
                };

                var dto = new LeadScoreDto
                {
                    Id = leadScore.Id,
                    LeadId = leadScore.LeadId,
                    LeadNumber = lead?.LeadNumber,
                    CompanyName = lead?.CompanyName,
                    FirmographicScore = leadScore.FirmographicScore,
                    RawBehavioralScore = leadScore.RawBehavioralScore,
                    DecayedBehavioralScore = leadScore.DecayedBehavioralScore,
                    TotalScore = leadScore.TotalScore,
                    Band = leadScore.Band,
                    FirstTouchDate = leadScore.FirstTouchDate,
                    LastEngagementDate = leadScore.LastEngagementDate,
                    WeeksSinceLastEngagement = leadScore.WeeksSinceLastEngagement,
                    ScoreVelocity = leadScore.ScoreVelocity,
                    LastCalculatedAt = leadScore.LastCalculatedAt,
                    FirmographicBreakdown = firmographicBreakdown,
                    BehavioralBreakdown = behavioralBreakdown
                };

                return Ok(dto);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// POST: /LeadScoring/CalculateScore/{leadId}
        /// Calculate or recalculate lead score
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> CalculateScore(Guid leadId)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var leadScore = await _leadScoringService.CalculateLeadScoreAsync(leadId, companyId);

                return Ok(new
                {
                    success = true,
                    leadId = leadScore.LeadId,
                    totalScore = leadScore.TotalScore,
                    band = leadScore.Band,
                    calculatedAt = leadScore.LastCalculatedAt
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// POST: /LeadScoring/RecalculateAll
        /// Recalculate scores for all leads in company
        /// </summary>
        [HttpPost]
        [RoleAuthorize("Admin", "CMO")]
        public async Task<IActionResult> RecalculateAll()
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var count = await _leadScoringService.RecalculateAllLeadScoresAsync(companyId);

                return Ok(new
                {
                    success = true,
                    message = $"Recalculated scores for {count} leads",
                    count = count
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// GET: /LeadScoring/GetScoreHistory/{leadId}
        /// Get score history for a lead
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetScoreHistory(Guid leadId, int limit = 20)
        {
            try
            {
                var history = await _leadScoringService.GetScoreHistoryAsync(leadId, limit);

                return Ok(history.Select(h => new
                {
                    h.Id,
                    h.LeadId,
                    h.FirmographicScore,
                    h.RawBehavioralScore,
                    h.DecayedBehavioralScore,
                    h.TotalScore,
                    h.Band,
                    h.ScoreVelocity,
                    h.WeeksSinceLastEngagement,
                    h.CalculatedAt,
                    h.CalculationTrigger
                }));
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// GET: /LeadScoring/GetLeadsByBand
        /// Get all leads filtered by band
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetLeadsByBand(string? band = null)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var leadScores = await _leadScoringService.GetLeadScoresByCompanyAsync(companyId, band);

                return Ok(leadScores.Select(ls => new
                {
                    ls.Id,
                    ls.LeadId,
                    LeadNumber = ls.Lead?.LeadNumber,
                    CompanyName = ls.Lead?.CompanyName,
                    ls.TotalScore,
                    ls.Band,
                    ls.ScoreVelocity,
                    ls.LastCalculatedAt
                }));
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        #endregion

        #region Behavioral Signal APIs

        /// <summary>
        /// POST: /LeadScoring/TrackSignal
        /// Track a behavioral signal for a lead
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> TrackSignal([FromBody] TrackBehavioralSignalDto dto)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var signal = await _behavioralService.TrackSignalAsync(dto, companyId);

                // Recalculate lead score after tracking signal
                await _leadScoringService.CalculateLeadScoreAsync(dto.LeadId, companyId);

                return Ok(new
                {
                    success = true,
                    signalId = signal.Id,
                    message = "Signal tracked successfully"
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// POST: /LeadScoring/TrackBulkSignals
        /// Track multiple behavioral signals at once
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> TrackBulkSignals([FromBody] BulkTrackBehavioralSignalDto dto)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var signals = await _behavioralService.TrackBulkSignalsAsync(dto, companyId);

                // Recalculate scores for affected leads
                var uniqueLeadIds = signals.Select(s => s.LeadId).Distinct();
                foreach (var leadId in uniqueLeadIds)
                {
                    await _leadScoringService.CalculateLeadScoreAsync(leadId, companyId);
                }

                return Ok(new
                {
                    success = true,
                    count = signals.Count,
                    message = $"Tracked {signals.Count} signals successfully"
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// GET: /LeadScoring/GetSignals/{leadId}
        /// Get all behavioral signals for a lead
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetSignals(Guid leadId, string? signalType = null)
        {
            try
            {
                var signals = await _behavioralService.GetLeadSignalsAsync(leadId, signalType);

                return Ok(signals.Select(s => new
                {
                    s.Id,
                    s.LeadId,
                    s.SignalType,
                    s.SignalValue,
                    s.OccurredAt,
                    s.Source,
                    s.Metadata
                }));
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        #endregion

        #region Firmographic Profile APIs

        /// <summary>
        /// GET: /LeadScoring/GetFirmographicProfile/{clientCompanyId}
        /// Get firmographic profile for a client company
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetFirmographicProfile(Guid clientCompanyId)
        {
            try
            {
                var profile = await _firmographicService.GetProfileAsync(clientCompanyId);

                if (profile == null)
                {
                    return NotFound(new { error = "Profile not found" });
                }

                return Ok(profile);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// POST: /LeadScoring/UpdateFirmographicProfile
        /// Update firmographic profile for a client company
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> UpdateFirmographicProfile([FromBody] UpdateFirmographicProfileDto dto)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var profile = await _firmographicService.UpdateProfileAsync(dto, companyId);

                // Recalculate scores for all leads associated with this client company
                var leads = await _context.Leads
                    .Where(l => l.CompanyId == companyId && l.IsActive)
                    .Join(_context.ClientCompanies.Where(cc => cc.Id == dto.ClientCompanyId),
                          l => l.CompanyName,
                          cc => cc.CompName,
                          (l, cc) => l.Id)
                    .ToListAsync();

                foreach (var leadId in leads)
                {
                    await _leadScoringService.CalculateLeadScoreAsync(leadId, companyId);
                }

                return Ok(new
                {
                    success = true,
                    profile = profile,
                    message = "Profile updated and lead scores recalculated"
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        #endregion
    }
}
