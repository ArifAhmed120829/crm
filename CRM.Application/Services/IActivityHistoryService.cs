using CRM.Application.DTOs;
using CRM.Core.Models;

namespace CRM.Application.Services
{
    /// <summary>
    /// Service for tracking and managing activity edit history
    /// </summary>
    public interface IActivityHistoryService
    {
        /// <summary>
        /// Detects changes between current activity state and incoming DTO
        /// </summary>
        Task<List<FieldChange>> DetectChangesAsync<T>(T current, UpdateActivityDto dto, string activityType) where T : BaseMix;
        
        /// <summary>
        /// Records history entries for detected changes
        /// </summary>
        Task RecordHistoryAsync(Guid activityId, string activityType, List<FieldChange> changes, Guid userId);
        
        /// <summary>
        /// Retrieves activity history with formatted values
        /// </summary>
        Task<List<ActivityHistoryDto>> GetActivityHistoryAsync(Guid activityId, string activityType);
        
        /// <summary>
        /// Formats a value for display based on field type
        /// </summary>
        string FormatValueForDisplay(string? value, string fieldName);
        
        /// <summary>
        /// Serializes a value to comparable string format
        /// </summary>
        string SerializeValue(object? value, string fieldName);
    }
}
