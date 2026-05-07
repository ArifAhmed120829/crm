using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    /// <summary>
    /// Audit trail for lead score changes over time
    /// </summary>
    public class LeadScoreHistory
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        
        [Required]
        public Guid LeadId { get; set; }
        
        [Required]
        public Guid CompanyId { get; set; }
        
        public int FirmographicScore { get; set; }
        
        public int RawBehavioralScore { get; set; }
        
        public decimal DecayedBehavioralScore { get; set; }
        
        public decimal TotalScore { get; set; }
        
        [StringLength(10)]
        public string Band { get; set; } = "COLD";
        
        public decimal? ScoreVelocity { get; set; }
        
        public int WeeksSinceLastEngagement { get; set; }
        
        public DateTime CalculatedAt { get; set; } = DateTime.UtcNow;
        
        [StringLength(100)]
        public string? CalculationTrigger { get; set; } // Manual, Scheduled, Event-driven
        
        // Navigation property
        [ForeignKey("LeadId")]
        public virtual Lead? Lead { get; set; }
    }
}
