using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Services
{
    /// <summary>
    /// Service for managing lead scoring configuration and seeding default data
    /// </summary>
    public class LeadScoringConfigurationService
    {
        private readonly AppDbContext _context;

        public LeadScoringConfigurationService(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Seed default configurations for a company
        /// </summary>
        public async Task SeedDefaultConfigurationsAsync(Guid companyId)
        {
            // Check if already seeded
            var existingConfig = await _context.LeadScoringConfigurations
                .AnyAsync(c => c.CompanyId == companyId);

            if (existingConfig)
                return;

            var configs = new List<LeadScoringConfiguration>
            {
                // Decay settings
                new LeadScoringConfiguration
                {
                    CompanyId = companyId,
                    ConfigKey = "DecayConstant",
                    ConfigValue = "0.1",
                    DataType = "decimal",
                    Description = "Exponential decay constant (lambda) for behavioral score",
                    Category = "Decay",
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                },

                // Band thresholds
                new LeadScoringConfiguration
                {
                    CompanyId = companyId,
                    ConfigKey = "HotThreshold",
                    ConfigValue = "60",
                    DataType = "int",
                    Description = "Minimum total score for HOT band",
                    Category = "Thresholds",
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                },
                new LeadScoringConfiguration
                {
                    CompanyId = companyId,
                    ConfigKey = "WarmThreshold",
                    ConfigValue = "40",
                    DataType = "int",
                    Description = "Minimum total score for WARM band",
                    Category = "Thresholds",
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                },

                // Behavioral signal weights
                new LeadScoringConfiguration
                {
                    CompanyId = companyId,
                    ConfigKey = "ProductPageVisitWeight",
                    ConfigValue = "10",
                    DataType = "int",
                    Description = "Weight for product page visit signal",
                    Category = "Weights",
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                },
                new LeadScoringConfiguration
                {
                    CompanyId = companyId,
                    ConfigKey = "PricingPageVisitWeight",
                    ConfigValue = "5",
                    DataType = "int",
                    Description = "Weight for pricing page visit signal",
                    Category = "Weights",
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                },
                new LeadScoringConfiguration
                {
                    CompanyId = companyId,
                    ConfigKey = "EmailReplyWeight",
                    ConfigValue = "7",
                    DataType = "int",
                    Description = "Weight for email reply signal",
                    Category = "Weights",
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                },
                new LeadScoringConfiguration
                {
                    CompanyId = companyId,
                    ConfigKey = "EmailEngagementWeight",
                    ConfigValue = "5",
                    DataType = "int",
                    Description = "Weight for email engagement signal (3+ opens)",
                    Category = "Weights",
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                },
                new LeadScoringConfiguration
                {
                    CompanyId = companyId,
                    ConfigKey = "DemoAttendedWeight",
                    ConfigValue = "5",
                    DataType = "int",
                    Description = "Weight for demo attended signal",
                    Category = "Weights",
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                },
                new LeadScoringConfiguration
                {
                    CompanyId = companyId,
                    ConfigKey = "IntentSignalWeight",
                    ConfigValue = "5",
                    DataType = "int",
                    Description = "Weight for intent signal (form fill, CTA click)",
                    Category = "Weights",
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                },

                // Auto-routing settings
                new LeadScoringConfiguration
                {
                    CompanyId = companyId,
                    ConfigKey = "AutoRouteHotLeads",
                    ConfigValue = "false",
                    DataType = "boolean",
                    Description = "Automatically route HOT leads to AE",
                    Category = "Routing",
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                },
                new LeadScoringConfiguration
                {
                    CompanyId = companyId,
                    ConfigKey = "AutoNurtureWarmLeads",
                    ConfigValue = "false",
                    DataType = "boolean",
                    Description = "Automatically add WARM leads to nurture sequence",
                    Category = "Routing",
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                }
            };

            _context.LeadScoringConfigurations.AddRange(configs);
            await _context.SaveChangesAsync();
        }

        /// <summary>
        /// Seed default role decision power mappings
        /// </summary>
        public async Task SeedDefaultRoleMappingsAsync(Guid companyId)
        {
            var existingMappings = await _context.RoleDecisionPowerMappings
                .AnyAsync(m => m.CompanyId == companyId);

            if (existingMappings)
                return;

            var mappings = new List<RoleDecisionPowerMapping>
            {
                // Decision Makers (20 points)
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "CEO", DecisionPowerLevel = "Decision Maker", Score = 20, IsActive = true, DateAdded = DateTime.UtcNow },
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "CTO", DecisionPowerLevel = "Decision Maker", Score = 20, IsActive = true, DateAdded = DateTime.UtcNow },
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "CFO", DecisionPowerLevel = "Decision Maker", Score = 20, IsActive = true, DateAdded = DateTime.UtcNow },
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "COO", DecisionPowerLevel = "Decision Maker", Score = 20, IsActive = true, DateAdded = DateTime.UtcNow },
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "President", DecisionPowerLevel = "Decision Maker", Score = 20, IsActive = true, DateAdded = DateTime.UtcNow },
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "Owner", DecisionPowerLevel = "Decision Maker", Score = 20, IsActive = true, DateAdded = DateTime.UtcNow },
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "Founder", DecisionPowerLevel = "Decision Maker", Score = 20, IsActive = true, DateAdded = DateTime.UtcNow },
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "Director", DecisionPowerLevel = "Decision Maker", Score = 20, IsActive = true, DateAdded = DateTime.UtcNow },

                // Executives (15 points)
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "VP", DecisionPowerLevel = "Executive", Score = 15, IsActive = true, DateAdded = DateTime.UtcNow },
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "Vice President", DecisionPowerLevel = "Executive", Score = 15, IsActive = true, DateAdded = DateTime.UtcNow },
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "Head of Department", DecisionPowerLevel = "Executive", Score = 15, IsActive = true, DateAdded = DateTime.UtcNow },
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "Chief", DecisionPowerLevel = "Executive", Score = 15, IsActive = true, DateAdded = DateTime.UtcNow },

                // Managers (5 points)
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "Manager", DecisionPowerLevel = "Manager", Score = 5, IsActive = true, DateAdded = DateTime.UtcNow },
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "Team Lead", DecisionPowerLevel = "Manager", Score = 5, IsActive = true, DateAdded = DateTime.UtcNow },
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "Supervisor", DecisionPowerLevel = "Manager", Score = 5, IsActive = true, DateAdded = DateTime.UtcNow },
                new RoleDecisionPowerMapping { CompanyId = companyId, Designation = "Coordinator", DecisionPowerLevel = "Manager", Score = 5, IsActive = true, DateAdded = DateTime.UtcNow }
            };

            _context.RoleDecisionPowerMappings.AddRange(mappings);
            await _context.SaveChangesAsync();
        }

        /// <summary>
        /// Seed default industry ICP mappings (customize based on your business)
        /// </summary>
        public async Task SeedDefaultIndustryMappingsAsync(Guid companyId)
        {
            var existingMappings = await _context.IndustryICPMappings
                .AnyAsync(m => m.CompanyId == companyId);

            if (existingMappings)
                return;

            var mappings = new List<IndustryICPMapping>
            {
                // Perfect fit (5 points) - Customize these for your ICP
                new IndustryICPMapping { CompanyId = companyId, IndustryName = "Technology", FitScore = 5, Category = "Primary", IsActive = true, DateAdded = DateTime.UtcNow },
                new IndustryICPMapping { CompanyId = companyId, IndustryName = "Software", FitScore = 5, Category = "Primary", IsActive = true, DateAdded = DateTime.UtcNow },
                new IndustryICPMapping { CompanyId = companyId, IndustryName = "SaaS", FitScore = 5, Category = "Primary", IsActive = true, DateAdded = DateTime.UtcNow },

                // Good fit (4 points)
                new IndustryICPMapping { CompanyId = companyId, IndustryName = "Financial Services", FitScore = 4, Category = "Secondary", IsActive = true, DateAdded = DateTime.UtcNow },
                new IndustryICPMapping { CompanyId = companyId, IndustryName = "Healthcare", FitScore = 4, Category = "Secondary", IsActive = true, DateAdded = DateTime.UtcNow },
                new IndustryICPMapping { CompanyId = companyId, IndustryName = "E-commerce", FitScore = 4, Category = "Secondary", IsActive = true, DateAdded = DateTime.UtcNow },

                // Moderate fit (3 points)
                new IndustryICPMapping { CompanyId = companyId, IndustryName = "Manufacturing", FitScore = 3, Category = "Tertiary", IsActive = true, DateAdded = DateTime.UtcNow },
                new IndustryICPMapping { CompanyId = companyId, IndustryName = "Retail", FitScore = 3, Category = "Tertiary", IsActive = true, DateAdded = DateTime.UtcNow },
                new IndustryICPMapping { CompanyId = companyId, IndustryName = "Education", FitScore = 3, Category = "Tertiary", IsActive = true, DateAdded = DateTime.UtcNow },

                // Low fit (1-2 points)
                new IndustryICPMapping { CompanyId = companyId, IndustryName = "Real Estate", FitScore = 2, Category = "Not Target", IsActive = true, DateAdded = DateTime.UtcNow },
                new IndustryICPMapping { CompanyId = companyId, IndustryName = "Agriculture", FitScore = 1, Category = "Not Target", IsActive = true, DateAdded = DateTime.UtcNow }
            };

            _context.IndustryICPMappings.AddRange(mappings);
            await _context.SaveChangesAsync();
        }

        /// <summary>
        /// Initialize all default data for a company
        /// </summary>
        public async Task InitializeCompanyLeadScoringAsync(Guid companyId)
        {
            await SeedDefaultConfigurationsAsync(companyId);
            await SeedDefaultRoleMappingsAsync(companyId);
            await SeedDefaultIndustryMappingsAsync(companyId);
        }
    }
}
