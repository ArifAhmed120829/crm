using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    /// <summary>
    /// Stores firmographic scoring attributes for company/persona profiling
    /// </summary>
    public class CompanyFirmographicProfile : BaseMix
    {
        [Required]
        public Guid ClientCompanyId { get; set; }
        
        // R - Role / Decision Power (categorical)
        [StringLength(50)]
        public string? RoleDecisionPower { get; set; } // Decision Maker / Manager / Executive / Other
        
        public int RoleScore { get; set; } = 0; // 5 / 15 / 20 / 0
        
        // C - Company Size (categorical)
        [StringLength(20)]
        public string? CompanySizeCategory { get; set; } // 0-50 / 51-500 / 500+
        
        public int CompanySizeScore { get; set; } = 0; // 10 / 13 / 15
        
        // I - Industry Fit Score (integer 0-5)
        public int IndustryFitScore { get; set; } = 0; // 0 (no fit) to 5 (perfect fit)
        
        [StringLength(100)]
        public string? IndustryCategory { get; set; }
        
        // G - Geography / Location Score (integer 0-5)
        public int GeographyScore { get; set; } = 0; // 0 (outside territory) to 5 (target region)
        
        [StringLength(100)]
        public string? GeographyRegion { get; set; }
        
        // B - Budget Signal (boolean)
        public bool HasBudgetConfirmed { get; set; } = false;
        
        public int BudgetScore { get; set; } = 0; // 0 or 5
        
        [Column(TypeName = "jsonb")]
        public string? BudgetMetadata { get; set; } // Source, amount, notes
        
        // Total Firmographic Score (sum of all above)
        public int TotalFirmographicScore { get; set; } = 0; // Max: 50
        
        public DateTime LastUpdatedAt { get; set; } = DateTime.UtcNow;
        
        // Navigation property
        [ForeignKey("ClientCompanyId")]
        public virtual ClientCompany? ClientCompany { get; set; }
    }
}
