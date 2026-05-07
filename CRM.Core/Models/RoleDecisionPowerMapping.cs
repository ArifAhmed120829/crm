using System;
using System.ComponentModel.DataAnnotations;

namespace CRM.Core.Models
{
    /// <summary>
    /// Maps job titles/designations to decision power levels for scoring
    /// </summary>
    public class RoleDecisionPowerMapping : BaseMix
    {
        [Required]
        [StringLength(100)]
        public string Designation { get; set; } = string.Empty;
        
        [Required]
        [StringLength(50)]
        public string DecisionPowerLevel { get; set; } = "Other"; // Decision Maker / Manager / Executive / Other
        
        [Required]
        public int Score { get; set; } = 0; // 20 / 15 / 5 / 0
        
        [StringLength(200)]
        public string? Description { get; set; }
        
        public bool IsActive { get; set; } = true;
    }
}
