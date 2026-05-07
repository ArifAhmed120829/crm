using CRM.Application.DTOs;
using CRM.Core.Models;

namespace CRM.Application.Services
{
    public interface IBehavioralScoringService
    {
        // Signal tracking
        Task<LeadBehavioralSignal> TrackSignalAsync(TrackBehavioralSignalDto dto, Guid companyId);
        Task<List<LeadBehavioralSignal>> TrackBulkSignalsAsync(BulkTrackBehavioralSignalDto dto, Guid companyId);
        Task<List<LeadBehavioralSignal>> GetLeadSignalsAsync(Guid leadId, string? signalType = null);
        
        // Score calculation
        Task<int> CalculateRawBehavioralScoreAsync(Guid leadId);
        Task<DateTime?> GetLastEngagementDateAsync(Guid leadId);
        Task<int> GetWeeksSinceLastEngagementAsync(Guid leadId);
        
        // Signal type weights
        int GetSignalWeight(string signalType);
    }
}
