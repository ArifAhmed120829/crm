using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Services
{
    /// <summary>
    /// Service for calculating persona lead scores based on manual checkbox inputs
    /// </summary>
    public class PersonaScoringService
    {
        private readonly AppDbContext _context;

        public PersonaScoringService(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Calculate and update persona score based on checkbox values
        /// </summary>
        public async Task<Persona> CalculatePersonaScoreAsync(Guid personaId)
        {
            var persona = await _context.Personas.FindAsync(personaId);
            if (persona == null)
                throw new Exception("Persona not found");

            // Calculate Firmographic Score (X-axis) - Max: 50
            int firmographicScore = 0;

            // R - Role / Decision Power (max 20)
            if (persona.HasDecisionMakerRole)
                firmographicScore += 20;
            else if (persona.HasExecutiveRole)
                firmographicScore += 15;
            else if (persona.HasManagerRole)
                firmographicScore += 5;

            // C - Company Size (max 15)
            if (persona.IsLargeCompany)
                firmographicScore += 15;
            else if (persona.IsMediumCompany)
                firmographicScore += 13;
            else if (persona.IsSmallCompany)
                firmographicScore += 10;

            // I - Industry Fit Score (0-5)
            firmographicScore += Math.Min(Math.Max(persona.IndustryFitScore, 0), 5);

            // G - Geography Score (0-5)
            firmographicScore += Math.Min(Math.Max(persona.GeographyScore, 0), 5);

            // B - Budget Signal (0 or 5)
            if (persona.HasBudgetConfirmed)
                firmographicScore += 5;

            // Calculate Behavioral Score (Y-axis) - Max: 37
            int behavioralScore = 0;

            if (persona.HasProductPageVisit)
                behavioralScore += 10;

            if (persona.HasPricingPageVisit)
                behavioralScore += 5;

            if (persona.HasEmailReply)
                behavioralScore += 7;

            if (persona.HasEmailEngagement)
                behavioralScore += 5;

            if (persona.HasDemoAttended)
                behavioralScore += 5;

            if (persona.HasIntentSignal)
                behavioralScore += 5;

            // Calculate Total Score
            int totalScore = firmographicScore + behavioralScore;

            // Determine Band
            string band = DetermineBand(totalScore);

            // Update persona
            persona.FirmographicScore = firmographicScore;
            persona.BehavioralScore = behavioralScore;
            persona.TotalScore = totalScore;
            persona.Band = band;
            persona.LastScoreCalculatedAt = DateTime.UtcNow;
            persona.DateUpdated = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return persona;
        }

        /// <summary>
        /// Calculate scores for all personas in a company
        /// </summary>
        public async Task<int> RecalculateAllPersonaScoresAsync(Guid companyId)
        {
            var personas = await _context.Personas
                .Where(p => p.CompanyId == companyId && !p.IsDeleted)
                .ToListAsync();

            int count = 0;
            foreach (var persona in personas)
            {
                try
                {
                    await CalculatePersonaScoreAsync(persona.Id);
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
        /// Get persona score with breakdown
        /// </summary>
        public async Task<PersonaScoreBreakdown?> GetPersonaScoreBreakdownAsync(Guid personaId)
        {
            var persona = await _context.Personas
                .Include(p => p.ClientCompany)
                .FirstOrDefaultAsync(p => p.Id == personaId);

            if (persona == null)
                return null;

            return new PersonaScoreBreakdown
            {
                PersonaId = persona.Id,
                PersonaName = persona.Name,
                ClientCompanyName = persona.ClientCompany?.CompName,
                FirmographicScore = persona.FirmographicScore,
                BehavioralScore = persona.BehavioralScore,
                TotalScore = persona.TotalScore,
                Band = persona.Band,
                LastCalculatedAt = persona.LastScoreCalculatedAt,
                
                // Firmographic breakdown
                RoleScore = persona.HasDecisionMakerRole ? 20 : persona.HasExecutiveRole ? 15 : persona.HasManagerRole ? 5 : 0,
                RoleType = persona.HasDecisionMakerRole ? "Decision Maker" : persona.HasExecutiveRole ? "Executive" : persona.HasManagerRole ? "Manager" : "Other",
                CompanySizeScore = persona.IsLargeCompany ? 15 : persona.IsMediumCompany ? 13 : persona.IsSmallCompany ? 10 : 0,
                CompanySizeType = persona.IsLargeCompany ? "500+" : persona.IsMediumCompany ? "51-500" : persona.IsSmallCompany ? "0-50" : "Unknown",
                IndustryFitScore = persona.IndustryFitScore,
                GeographyScore = persona.GeographyScore,
                BudgetScore = persona.HasBudgetConfirmed ? 5 : 0,
                
                // Behavioral breakdown
                HasProductPageVisit = persona.HasProductPageVisit,
                HasPricingPageVisit = persona.HasPricingPageVisit,
                HasEmailReply = persona.HasEmailReply,
                HasEmailEngagement = persona.HasEmailEngagement,
                HasDemoAttended = persona.HasDemoAttended,
                HasIntentSignal = persona.HasIntentSignal
            };
        }

        /// <summary>
        /// Get all personas with scores for a client company
        /// </summary>
        public async Task<List<PersonaScoreSummary>> GetClientCompanyPersonaScoresAsync(Guid clientCompanyId)
        {
            var personas = await _context.Personas
                .Where(p => p.ClientCompanyId == clientCompanyId && !p.IsDeleted)
                .OrderByDescending(p => p.TotalScore)
                .ToListAsync();

            return personas.Select(p => new PersonaScoreSummary
            {
                PersonaId = p.Id,
                PersonaName = p.Name,
                Designation = p.Designation,
                TotalScore = p.TotalScore,
                Band = p.Band,
                FirmographicScore = p.FirmographicScore,
                BehavioralScore = p.BehavioralScore,
                LastCalculatedAt = p.LastScoreCalculatedAt
            }).ToList();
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

    // DTOs for persona scoring
    public class PersonaScoreBreakdown
    {
        public Guid PersonaId { get; set; }
        public string? PersonaName { get; set; }
        public string? ClientCompanyName { get; set; }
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

    public class PersonaScoreSummary
    {
        public Guid PersonaId { get; set; }
        public string? PersonaName { get; set; }
        public string? Designation { get; set; }
        public int TotalScore { get; set; }
        public string Band { get; set; } = "COLD";
        public int FirmographicScore { get; set; }
        public int BehavioralScore { get; set; }
        public DateTime? LastCalculatedAt { get; set; }
    }
}
