using System;
using System.ComponentModel.DataAnnotations;

namespace CRM.Core.Models
{
    /// <summary>
    /// Global configuration for lead scoring system
    /// </summary>
    public class LeadScoringConfiguration : BaseMix
    {
        [Required]
        [StringLength(100)]
        public string ConfigKey { get; set; } = string.Empty;
        
        [Required]
        [StringLength(500)]
        public string ConfigValue { get; set; } = string.Empty;
        
        [StringLength(50)]
        public string DataType { get; set; } = "string"; // string, int, decimal, boolean, json
        
        [StringLength(200)]
        public string? Description { get; set; }
        
        [StringLength(50)]
        public string? Category { get; set; } // Decay, Thresholds, Weights, Routing
        
        public bool IsActive { get; set; } = true;
    }
}
