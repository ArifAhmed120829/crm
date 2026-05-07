using CRM.Application.DTOs;
using CRM.Core.Models;

namespace CRM.Application.Services
{
    public interface IFirmographicScoringService
    {
        // Profile management
        Task<CompanyFirmographicProfile> GetOrCreateProfileAsync(Guid clientCompanyId, Guid companyId);
        Task<CompanyFirmographicProfile> UpdateProfileAsync(UpdateFirmographicProfileDto dto, Guid companyId);
        Task<CompanyFirmographicProfile?> GetProfileAsync(Guid clientCompanyId);
        
        // Individual score calculations
        Task<int> GetRoleScoreAsync(string? designation, Guid companyId);
        Task<int> GetCompanySizeScoreAsync(string? organizationSize);
        Task<int> GetIndustryFitScoreAsync(string? industryCategory, Guid companyId);
        Task<int> GetGeographyScoreAsync(Guid? zoneId, Guid? areaId, Guid companyId);
        Task<int> GetBudgetScoreAsync(bool hasBudgetConfirmed);
        
        // Calculate total firmographic score
        Task<int> CalculateTotalFirmographicScoreAsync(Guid clientCompanyId, Guid companyId);
    }
}
