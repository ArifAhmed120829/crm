using CRM.Application.DTOs;
using CRM.Core.Models;

namespace CRM.Application.Services
{
    public interface ILeadScoringService
    {
        // Core scoring operations
        Task<LeadScore> CalculateLeadScoreAsync(Guid leadId, Guid companyId);
        Task<LeadScore?> GetLeadScoreAsync(Guid leadId);
        Task<List<LeadScore>> GetLeadScoresByCompanyAsync(Guid companyId, string? band = null);
        Task<LeadScore> RecalculateLeadScoreAsync(Guid leadId);
        Task<int> RecalculateAllLeadScoresAsync(Guid companyId);
        
        // Score components
        Task<int> CalculateFirmographicScoreAsync(Guid leadId, Guid companyId);
        Task<int> CalculateBehavioralScoreAsync(Guid leadId);
        Task<decimal> ApplyDecayAsync(int rawBehavioralScore, int weeksSinceEngagement, decimal decayConstant);
        Task<string> DetermineBandAsync(decimal totalScore);
        Task<decimal?> CalculateVelocityAsync(Guid leadId);
        
        // History tracking
        Task SaveScoreHistoryAsync(LeadScore leadScore);
        Task<List<LeadScoreHistory>> GetScoreHistoryAsync(Guid leadId, int? limit = null);
    }
}
