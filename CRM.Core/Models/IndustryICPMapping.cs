using System;
using System.ComponentModel.DataAnnotations;

namespace CRM.Core.Models
{
    /// <summary>
    /// Maps industries to Ideal Customer Profile (ICP) fit scores
    /// </summary>
    public class IndustryICPMapping : BaseMix
    {
        [Required]
        [StringLength(100)]
        public string IndustryName { get; set; } = string.Empty;
        
        [Required]
        public int FitScore { get; set; } = 0; // 0 (no fit) to 5 (perfect fit)
        
        [StringLength(500)]
        public string? Description { get; set; }
        
        [StringLength(50)]
        public string? Category { get; set; } // Primary, Secondary, Tertiary, Not Target
        
        public bool IsActive { get; set; } = true;
    }
}
