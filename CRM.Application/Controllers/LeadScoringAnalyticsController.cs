using CRM.Application.Attributes;
using CRM.Application.DTOs;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
    public class LeadScoringAnalyticsController : Controller
    {
        private readonly AppDbContext _context;

        public LeadScoringAnalyticsController(AppDbContext context)
        {
            _context = context;
        }

        private Guid GetCurrentCompanyId()
        {
            var companyIdClaim = User.FindFirst("CompanyId")?.Value;
            return Guid.TryParse(companyIdClaim, out var companyId) ? companyId : Guid.Empty;
        }

        /// <summary>
        /// GET: /LeadScoringAnalytics/GetKPIs
        /// Get comprehensive lead scoring KPIs
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetKPIs()
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var leads = await _context.Leads
                    .Where(l => l.CompanyId == companyId && !l.IsDeleted)
                    .ToListAsync();

                if (!leads.Any())
                {
                    return Ok(new LeadScoreKPIDto
                    {
                        CalculatedAt = DateTime.UtcNow
                    });
                }

                var totalLeads = leads.Count;
                var hotLeads = leads.Count(l => l.LeadScoreBand == "HOT");
                var warmLeads = leads.Count(l => l.LeadScoreBand == "WARM");
                var coldLeads = leads.Count(l => l.LeadScoreBand == "COLD");

                var avgTotalScore = (decimal)leads.Average(l => l.TotalLeadScore);
                var avgFirmographicScore = (decimal)leads.Average(l => l.FirmographicScore);
                var avgBehavioralScore = (decimal)leads.Average(l => l.BehavioralScore);

                // MQL Rate: % of leads with TS ≥ 40
                var mqlCount = leads.Count(l => l.TotalLeadScore >= 40);
                var mqlRate = totalLeads > 0 ? (decimal)mqlCount / totalLeads * 100 : 0;

                // Lead Quality Index: Avg TS of closed-won / Avg TS of all
                var closedWonLeads = leads.Where(l => l.IsClosed == true && l.ClosedStatus == "Won").ToList();

                decimal? lqi = null;
                if (closedWonLeads.Any())
                {
                    var avgClosedWonScore = (decimal)closedWonLeads.Average(l => l.TotalLeadScore);
                    lqi = avgTotalScore > 0 ? avgClosedWonScore / avgTotalScore : null;
                }

                // Average Time to Qualify (days from created to TS ≥ 40)
                var qualifiedLeads = leads.Where(l => l.TotalLeadScore >= 40 && l.LastScoreCalculatedAt.HasValue && l.DateAdded.HasValue).ToList();
                decimal? avgTTQ = null;
                if (qualifiedLeads.Any())
                {
                    var ttqValues = qualifiedLeads
                        .Select(l => (l.LastScoreCalculatedAt!.Value - l.DateAdded!.Value).TotalDays)
                        .Where(days => days >= 0);
                    
                    if (ttqValues.Any())
                    {
                        avgTTQ = (decimal)ttqValues.Average();
                    }
                }

                var kpi = new LeadScoreKPIDto
                {
                    TotalLeads = totalLeads,
                    HotLeads = hotLeads,
                    WarmLeads = warmLeads,
                    ColdLeads = coldLeads,
                    AverageTotalScore = Math.Round(avgTotalScore, 2),
                    AverageFirmographicScore = Math.Round(avgFirmographicScore, 2),
                    AverageBehavioralScore = Math.Round(avgBehavioralScore, 2),
                    MQLRate = Math.Round(mqlRate, 2),
                    LeadQualityIndex = lqi.HasValue ? Math.Round(lqi.Value, 2) : null,
                    AverageTimeToQualify = avgTTQ.HasValue ? Math.Round(avgTTQ.Value, 2) : null,
                    ScoreDecayRate = null, // Not applicable in simplified model
                    BandLiftRate = null, // Not applicable in simplified model
                    CalculatedAt = DateTime.UtcNow
                };

                return Ok(kpi);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// GET: /LeadScoringAnalytics/GetDistribution
        /// Get lead score distribution by bands and ranges
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetDistribution()
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var leads = await _context.Leads
                    .Where(l => l.CompanyId == companyId && !l.IsDeleted)
                    .ToListAsync();

                if (!leads.Any())
                {
                    return Ok(new LeadScoreDistributionDto());
                }

                var totalCount = leads.Count;

                // Band distribution
                var bandGroups = leads.GroupBy(l => l.LeadScoreBand).ToList();
                var bandDistribution = bandGroups.Select(g => new ScoreBandDto
                {
                    Band = g.Key,
                    Count = g.Count(),
                    Percentage = Math.Round((decimal)g.Count() / totalCount * 100, 2),
                    AverageScore = Math.Round((decimal)g.Average(l => l.TotalLeadScore), 2)
                }).ToList();

                // Score ranges
                var scoreRanges = new List<ScoreRangeDto>
                {
                    new ScoreRangeDto
                    {
                        Range = "0-20",
                        Count = leads.Count(l => l.TotalLeadScore < 20),
                        Percentage = 0
                    },
                    new ScoreRangeDto
                    {
                        Range = "20-40",
                        Count = leads.Count(l => l.TotalLeadScore >= 20 && l.TotalLeadScore < 40),
                        Percentage = 0
                    },
                    new ScoreRangeDto
                    {
                        Range = "40-60",
                        Count = leads.Count(l => l.TotalLeadScore >= 40 && l.TotalLeadScore < 60),
                        Percentage = 0
                    },
                    new ScoreRangeDto
                    {
                        Range = "60-80",
                        Count = leads.Count(l => l.TotalLeadScore >= 60 && l.TotalLeadScore < 80),
                        Percentage = 0
                    },
                    new ScoreRangeDto
                    {
                        Range = "80+",
                        Count = leads.Count(l => l.TotalLeadScore >= 80),
                        Percentage = 0
                    }
                };

                foreach (var range in scoreRanges)
                {
                    range.Percentage = Math.Round((decimal)range.Count / totalCount * 100, 2);
                }

                var distribution = new LeadScoreDistributionDto
                {
                    BandDistribution = bandDistribution,
                    ScoreRanges = scoreRanges
                };

                return Ok(distribution);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// GET: /LeadScoringAnalytics/GetTopScorers
        /// Get leads with highest scores
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetTopScorers(int limit = 10)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var topLeads = await _context.Leads
                    .Where(l => l.CompanyId == companyId && !l.IsDeleted)
                    .OrderByDescending(l => l.TotalLeadScore)
                    .Take(limit)
                    .Select(l => new
                    {
                        l.Id,
                        l.LeadNumber,
                        l.CompanyName,
                        l.OwnerName,
                        l.TotalLeadScore,
                        l.FirmographicScore,
                        l.BehavioralScore,
                        l.LeadScoreBand,
                        l.LastScoreCalculatedAt
                    })
                    .ToListAsync();

                return Ok(topLeads);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// GET: /LeadScoringAnalytics/GetLeadScore/{leadId}
        /// Get current score details for a specific lead
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetLeadScore(Guid leadId)
        {
            try
            {
                var lead = await _context.Leads
                    .Where(l => l.Id == leadId && !l.IsDeleted)
                    .Select(l => new
                    {
                        l.Id,
                        l.LeadNumber,
                        l.CompanyName,
                        l.OwnerName,
                        l.TotalLeadScore,
                        l.FirmographicScore,
                        l.BehavioralScore,
                        l.LeadScoreBand,
                        l.LastScoreCalculatedAt,
                        l.DateAdded
                    })
                    .FirstOrDefaultAsync();

                if (lead == null)
                {
                    return NotFound(new { error = "Lead not found" });
                }

                return Ok(lead);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// GET: /LeadScoringAnalytics/GetBandMovement
        /// Get band movement statistics (HOT→WARM→COLD flow)
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetBandMovement(int days = 30)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var startDate = DateTime.UtcNow.AddDays(-days);
                
                var history = await _context.LeadScoreHistories
                    .Where(h => h.CompanyId == companyId && h.CalculatedAt >= startDate)
                    .OrderBy(h => h.LeadId)
                    .ThenBy(h => h.CalculatedAt)
                    .ToListAsync();

                var movements = new Dictionary<string, int>
                {
                    { "HOT→WARM", 0 },
                    { "HOT→COLD", 0 },
                    { "WARM→HOT", 0 },
                    { "WARM→COLD", 0 },
                    { "COLD→WARM", 0 },
                    { "COLD→HOT", 0 },
                    { "HOT→HOT", 0 },
                    { "WARM→WARM", 0 },
                    { "COLD→COLD", 0 }
                };

                var leadGroups = history.GroupBy(h => h.LeadId);
                foreach (var leadHistory in leadGroups)
                {
                    var orderedHistory = leadHistory.OrderBy(h => h.CalculatedAt).ToList();
                    if (orderedHistory.Count < 2)
                        continue;

                    var firstBand = orderedHistory.First().Band;
                    var lastBand = orderedHistory.Last().Band;
                    var key = $"{firstBand}→{lastBand}";

                    if (movements.ContainsKey(key))
                    {
                        movements[key]++;
                    }
                }

                return Ok(new
                {
                    period = $"Last {days} days",
                    movements = movements,
                    totalLeadsTracked = leadGroups.Count()
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// GET: /LeadScoringAnalytics/GetBehavioralSignalStats
        /// Get statistics on behavioral signals
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetBehavioralSignalStats(int days = 30)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var startDate = DateTime.UtcNow.AddDays(-days);
                
                var signals = await _context.LeadBehavioralSignals
                    .Where(s => s.CompanyId == companyId && s.IsActive && s.OccurredAt >= startDate)
                    .ToListAsync();

                var stats = signals
                    .GroupBy(s => s.SignalType)
                    .Select(g => new
                    {
                        SignalType = g.Key,
                        Count = g.Count(),
                        TotalValue = g.Sum(s => s.SignalValue),
                        UniqueLeads = g.Select(s => s.LeadId).Distinct().Count(),
                        AveragePerLead = g.Select(s => s.LeadId).Distinct().Count() > 0 
                            ? (decimal)g.Count() / g.Select(s => s.LeadId).Distinct().Count() 
                            : 0
                    })
                    .OrderByDescending(s => s.Count)
                    .ToList();

                return Ok(new
                {
                    period = $"Last {days} days",
                    totalSignals = signals.Count,
                    uniqueLeads = signals.Select(s => s.LeadId).Distinct().Count(),
                    signalBreakdown = stats
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }
    }
}
