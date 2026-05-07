using CRM.Application.Attributes;
using CRM.Application.Services;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
    public class LeadScoreController : Controller
    {
        private readonly AppDbContext _context;
        private readonly LeadScoringSimpleService _scoringService;

        public LeadScoreController(AppDbContext context, LeadScoringSimpleService scoringService)
        {
            _context = context;
            _scoringService = scoringService;
        }

        private Guid GetCurrentCompanyId()
        {
            var companyIdClaim = User.FindFirst("CompanyId")?.Value;
            return Guid.TryParse(companyIdClaim, out var companyId) ? companyId : Guid.Empty;
        }

        /// <summary>
        /// POST: /LeadScore/Calculate/{leadId}
        /// Calculate score for a lead based on checkbox values
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Calculate(Guid leadId)
        {
            try
            {
                var lead = await _scoringService.CalculateLeadScoreAsync(leadId);

                return Json(new
                {
                    success = true,
                    leadId = lead.Id,
                    totalScore = lead.TotalLeadScore,
                    firmographicScore = lead.FirmographicScore,
                    behavioralScore = lead.BehavioralScore,
                    band = lead.LeadScoreBand,
                    calculatedAt = lead.LastScoreCalculatedAt
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// GET: /LeadScore/GetScore/{leadId}
        /// Get detailed score breakdown for a lead
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetScore(Guid leadId)
        {
            try
            {
                var breakdown = await _scoringService.GetLeadScoreBreakdownAsync(leadId);

                if (breakdown == null)
                {
                    return Json(new { success = false, message = "Lead not found" });
                }

                return Json(new { success = true, data = breakdown });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// POST: /LeadScore/RecalculateAll
        /// Recalculate scores for all leads in company
        /// </summary>
        [HttpPost]
        [RoleAuthorize("Admin", "CMO")]
        public async Task<IActionResult> RecalculateAll()
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var count = await _scoringService.RecalculateAllLeadScoresAsync(companyId);

                return Json(new
                {
                    success = true,
                    message = $"Recalculated scores for {count} leads",
                    count = count
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// GET: /LeadScore/GetByBand?band=HOT
        /// Get leads filtered by band
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetByBand(string? band = null)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var leads = await _scoringService.GetLeadsByBandAsync(companyId, band);

                return Json(new { success = true, data = leads });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// GET: /LeadScore/GetDashboardStats
        /// Get lead scoring statistics for dashboard
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetDashboardStats()
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var stats = await _scoringService.GetDashboardStatsAsync(companyId);

                return Json(new { success = true, data = stats });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// GET: /LeadScore/GetBandDistribution
        /// Get distribution of leads across bands
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetBandDistribution()
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var leads = await _context.Leads
                    .Where(l => l.CompanyId == companyId && !l.IsDeleted)
                    .ToListAsync();

                var distribution = new
                {
                    hot = new
                    {
                        count = leads.Count(l => l.LeadScoreBand == "HOT"),
                        percentage = leads.Count > 0 ? (decimal)leads.Count(l => l.LeadScoreBand == "HOT") / leads.Count * 100 : 0,
                        avgScore = leads.Where(l => l.LeadScoreBand == "HOT").Any() ? leads.Where(l => l.LeadScoreBand == "HOT").Average(l => l.TotalLeadScore) : 0
                    },
                    warm = new
                    {
                        count = leads.Count(l => l.LeadScoreBand == "WARM"),
                        percentage = leads.Count > 0 ? (decimal)leads.Count(l => l.LeadScoreBand == "WARM") / leads.Count * 100 : 0,
                        avgScore = leads.Where(l => l.LeadScoreBand == "WARM").Any() ? leads.Where(l => l.LeadScoreBand == "WARM").Average(l => l.TotalLeadScore) : 0
                    },
                    cold = new
                    {
                        count = leads.Count(l => l.LeadScoreBand == "COLD"),
                        percentage = leads.Count > 0 ? (decimal)leads.Count(l => l.LeadScoreBand == "COLD") / leads.Count * 100 : 0,
                        avgScore = leads.Where(l => l.LeadScoreBand == "COLD").Any() ? leads.Where(l => l.LeadScoreBand == "COLD").Average(l => l.TotalLeadScore) : 0
                    },
                    total = leads.Count
                };

                return Json(new { success = true, data = distribution });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
    }
}
