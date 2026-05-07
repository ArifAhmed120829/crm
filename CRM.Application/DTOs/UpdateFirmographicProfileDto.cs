using System.ComponentModel.DataAnnotations;

namespace CRM.Application.DTOs
{
    public class UpdateFirmographicProfileDto
    {
        [Required]
        public Guid ClientCompanyId { get; set; }
        
        public string? RoleDecisionPower { get; set; }
        
        public string? CompanySizeCategory { get; set; }
        
        public int? IndustryFitScore { get; set; }
        
        public string? IndustryCategory { get; set; }
        
        public int? GeographyScore { get; set; }
        
        public string? GeographyRegion { get; set; }
        
        public bool? HasBudgetConfirmed { get; set; }
        
        public Dictionary<string, object>? BudgetMetadata { get; set; }
    }
}
