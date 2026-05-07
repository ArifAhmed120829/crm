using CRM.Application.DTOs;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace CRM.Application.Services
{
    public class FirmographicScoringService : IFirmographicScoringService
    {
        private readonly AppDbContext _context;

        public FirmographicScoringService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<CompanyFirmographicProfile> GetOrCreateProfileAsync(Guid clientCompanyId, Guid companyId)
        {
            var profile = await _context.CompanyFirmographicProfiles
                .FirstOrDefaultAsync(p => p.ClientCompanyId == clientCompanyId && p.CompanyId == companyId);

            if (profile == null)
            {
                profile = new CompanyFirmographicProfile
                {
                    ClientCompanyId = clientCompanyId,
                    CompanyId = companyId,
                    DateAdded = DateTime.UtcNow,
                    IsActive = true
                };
                _context.CompanyFirmographicProfiles.Add(profile);
                await _context.SaveChangesAsync();
            }

            return profile;
        }

        public async Task<CompanyFirmographicProfile> UpdateProfileAsync(UpdateFirmographicProfileDto dto, Guid companyId)
        {
            var profile = await GetOrCreateProfileAsync(dto.ClientCompanyId, companyId);

            if (dto.RoleDecisionPower != null)
            {
                profile.RoleDecisionPower = dto.RoleDecisionPower;
                profile.RoleScore = await GetRoleScoreAsync(dto.RoleDecisionPower, companyId);
            }

            if (dto.CompanySizeCategory != null)
            {
                profile.CompanySizeCategory = dto.CompanySizeCategory;
                profile.CompanySizeScore = await GetCompanySizeScoreAsync(dto.CompanySizeCategory);
            }

            if (dto.IndustryFitScore.HasValue)
            {
                profile.IndustryFitScore = dto.IndustryFitScore.Value;
                profile.IndustryCategory = dto.IndustryCategory;
            }

            if (dto.GeographyScore.HasValue)
            {
                profile.GeographyScore = dto.GeographyScore.Value;
                profile.GeographyRegion = dto.GeographyRegion;
            }

            if (dto.HasBudgetConfirmed.HasValue)
            {
                profile.HasBudgetConfirmed = dto.HasBudgetConfirmed.Value;
                profile.BudgetScore = await GetBudgetScoreAsync(dto.HasBudgetConfirmed.Value);
            }

            if (dto.BudgetMetadata != null)
            {
                profile.BudgetMetadata = JsonSerializer.Serialize(dto.BudgetMetadata);
            }

            // Calculate total
            profile.TotalFirmographicScore = profile.RoleScore + profile.CompanySizeScore + 
                                            profile.IndustryFitScore + profile.GeographyScore + 
                                            profile.BudgetScore;
            profile.LastUpdatedAt = DateTime.UtcNow;
            profile.DateUpdated = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return profile;
        }

        public async Task<CompanyFirmographicProfile?> GetProfileAsync(Guid clientCompanyId)
        {
            return await _context.CompanyFirmographicProfiles
                .FirstOrDefaultAsync(p => p.ClientCompanyId == clientCompanyId);
        }

        public async Task<int> GetRoleScoreAsync(string? designation, Guid companyId)
        {
            if (string.IsNullOrWhiteSpace(designation))
                return 0;

            // Try to find exact match in mapping table
            var mapping = await _context.RoleDecisionPowerMappings
                .Where(m => m.CompanyId == companyId && m.IsActive)
                .FirstOrDefaultAsync(m => m.Designation.ToLower() == designation.ToLower());

            if (mapping != null)
                return mapping.Score;

            // Fallback: keyword-based scoring
            var designationLower = designation.ToLower();
            
            // Decision Maker: 20 points
            if (designationLower.Contains("ceo") || designationLower.Contains("cto") || 
                designationLower.Contains("cfo") || designationLower.Contains("coo") ||
                designationLower.Contains("president") || designationLower.Contains("owner") ||
                designationLower.Contains("founder") || designationLower.Contains("director"))
                return 20;
            
            // Executive: 15 points
            if (designationLower.Contains("vp") || designationLower.Contains("vice president") ||
                designationLower.Contains("head of") || designationLower.Contains("chief"))
                return 15;
            
            // Manager: 5 points
            if (designationLower.Contains("manager") || designationLower.Contains("lead") ||
                designationLower.Contains("supervisor") || designationLower.Contains("coordinator"))
                return 5;

            // Other: 0 points
            return 0;
        }

        public async Task<int> GetCompanySizeScoreAsync(string? organizationSize)
        {
            if (string.IsNullOrWhiteSpace(organizationSize))
                return 0;

            var sizeLower = organizationSize.ToLower();

            // Try to extract number
            var numbers = new string(sizeLower.Where(char.IsDigit).ToArray());
            if (int.TryParse(numbers, out int size))
            {
                if (size >= 500) return 15;
                if (size >= 51) return 13;
                if (size > 0) return 10;
            }

            // Keyword-based
            if (sizeLower.Contains("500+") || sizeLower.Contains("large") || sizeLower.Contains("enterprise"))
                return 15;
            
            if (sizeLower.Contains("51-500") || sizeLower.Contains("medium") || sizeLower.Contains("mid"))
                return 13;
            
            if (sizeLower.Contains("0-50") || sizeLower.Contains("small") || sizeLower.Contains("startup"))
                return 10;

            return await Task.FromResult(0);
        }

        public async Task<int> GetIndustryFitScoreAsync(string? industryCategory, Guid companyId)
        {
            if (string.IsNullOrWhiteSpace(industryCategory))
                return 0;

            var mapping = await _context.IndustryICPMappings
                .Where(m => m.CompanyId == companyId && m.IsActive)
                .FirstOrDefaultAsync(m => m.IndustryName.ToLower() == industryCategory.ToLower());

            return mapping?.FitScore ?? 0;
        }

        public async Task<int> GetGeographyScoreAsync(Guid? zoneId, Guid? areaId, Guid companyId)
        {
            // This is a simplified implementation
            // You can enhance this by adding a GeographyScoreMapping table
            
            if (!zoneId.HasValue)
                return 0;

            // For now, return a default score if zone exists
            var zone = await _context.Zones.FindAsync(zoneId.Value);
            if (zone == null)
                return 0;

            // You can add more sophisticated logic here
            // For example, check if the zone is in a target territory
            return await Task.FromResult(3); // Default mid-range score
        }

        public async Task<int> GetBudgetScoreAsync(bool hasBudgetConfirmed)
        {
            return await Task.FromResult(hasBudgetConfirmed ? 5 : 0);
        }

        public async Task<int> CalculateTotalFirmographicScoreAsync(Guid clientCompanyId, Guid companyId)
        {
            var profile = await GetProfileAsync(clientCompanyId);
            if (profile == null)
                return 0;

            return profile.TotalFirmographicScore;
        }
    }
}
