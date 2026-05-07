using CRM.Application.Attributes;
using CRM.Application.Services;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
    public class PersonaScoringController : Controller
    {
        private readonly AppDbContext _context;
        private readonly PersonaScoringService _scoringService;

        public PersonaScoringController(AppDbContext context, PersonaScoringService scoringService)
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
        /// POST: /PersonaScoring/CalculateScore/{personaId}
        /// Calculate score for a persona based on checkbox values
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> CalculateScore(Guid personaId)
        {
            try
            {
                var persona = await _scoringService.CalculatePersonaScoreAsync(personaId);

                return Json(new
                {
                    success = true,
                    personaId = persona.Id,
                    totalScore = persona.TotalScore,
                    firmographicScore = persona.FirmographicScore,
                    behavioralScore = persona.BehavioralScore,
                    band = persona.Band,
                    calculatedAt = persona.LastScoreCalculatedAt
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// GET: /PersonaScoring/GetScore/{personaId}
        /// Get detailed score breakdown for a persona
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetScore(Guid personaId)
        {
            try
            {
                var breakdown = await _scoringService.GetPersonaScoreBreakdownAsync(personaId);

                if (breakdown == null)
                {
                    return Json(new { success = false, message = "Persona not found" });
                }

                return Json(new { success = true, data = breakdown });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// GET: /PersonaScoring/GetClientCompanyScores/{clientCompanyId}
        /// Get all persona scores for a client company
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetClientCompanyScores(Guid clientCompanyId)
        {
            try
            {
                var scores = await _scoringService.GetClientCompanyPersonaScoresAsync(clientCompanyId);

                return Json(new { success = true, data = scores });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// POST: /PersonaScoring/RecalculateAll
        /// Recalculate scores for all personas in company
        /// </summary>
        [HttpPost]
        [RoleAuthorize("Admin", "CMO")]
        public async Task<IActionResult> RecalculateAll()
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var count = await _scoringService.RecalculateAllPersonaScoresAsync(companyId);

                return Json(new
                {
                    success = true,
                    message = $"Recalculated scores for {count} personas",
                    count = count
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// GET: /PersonaScoring/GetPersonasByBand?band=HOT
        /// Get personas filtered by band
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetPersonasByBand(string? band = null)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var query = _context.Personas
                    .Include(p => p.ClientCompany)
                    .Where(p => p.CompanyId == companyId && !p.IsDeleted);

                if (!string.IsNullOrWhiteSpace(band))
                {
                    query = query.Where(p => p.Band == band);
                }

                var personas = await query
                    .OrderByDescending(p => p.TotalScore)
                    .Select(p => new
                    {
                        p.Id,
                        p.Name,
                        p.Designation,
                        ClientCompanyName = p.ClientCompany != null ? p.ClientCompany.CompName : null,
                        p.TotalScore,
                        p.FirmographicScore,
                        p.BehavioralScore,
                        p.Band,
                        p.LastScoreCalculatedAt
                    })
                    .ToListAsync();

                return Json(new { success = true, data = personas });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// GET: /PersonaScoring/GetLeadsByPersona/{personaId}
        /// Get all leads associated with a persona (by matching company name and designation)
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetLeadsByPersona(Guid personaId)
        {
            try
            {
                var persona = await _context.Personas
                    .Include(p => p.ClientCompany)
                    .FirstOrDefaultAsync(p => p.Id == personaId);

                if (persona == null)
                {
                    return Json(new { success = false, message = "Persona not found" });
                }

                // Find leads that match this persona's company and designation
                var leads = await _context.Leads
                    .Where(l => !l.IsDeleted && 
                               l.CompanyName == persona.ClientCompany.CompName &&
                               (l.Designation == persona.Designation || l.OwnerName == persona.Name))
                    .Select(l => new
                    {
                        l.Id,
                        l.LeadNumber,
                        l.CompanyName,
                        l.OwnerName,
                        l.Designation,
                        l.LeadStatus,
                        l.CurrentStage,
                        l.DateAdded,
                        // Inherit persona score
                        TotalScore = persona.TotalScore,
                        Band = persona.Band
                    })
                    .ToListAsync();

                return Json(new
                {
                    success = true,
                    persona = new
                    {
                        persona.Id,
                        persona.Name,
                        persona.Designation,
                        persona.TotalScore,
                        persona.Band
                    },
                    leads = leads
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// GET: /PersonaScoring/GetDashboardStats
        /// Get persona scoring statistics for dashboard
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetDashboardStats()
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var personas = await _context.Personas
                    .Where(p => p.CompanyId == companyId && !p.IsDeleted)
                    .ToListAsync();

                var stats = new
                {
                    totalPersonas = personas.Count,
                    hotPersonas = personas.Count(p => p.Band == "HOT"),
                    warmPersonas = personas.Count(p => p.Band == "WARM"),
                    coldPersonas = personas.Count(p => p.Band == "COLD"),
                    averageScore = personas.Any() ? personas.Average(p => p.TotalScore) : 0,
                    averageFirmographicScore = personas.Any() ? personas.Average(p => p.FirmographicScore) : 0,
                    averageBehavioralScore = personas.Any() ? personas.Average(p => p.BehavioralScore) : 0,
                    topPersonas = personas
                        .OrderByDescending(p => p.TotalScore)
                        .Take(5)
                        .Select(p => new
                        {
                            p.Id,
                            p.Name,
                            p.Designation,
                            p.TotalScore,
                            p.Band
                        })
                        .ToList()
                };

                return Json(new { success = true, data = stats });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
    }
}
