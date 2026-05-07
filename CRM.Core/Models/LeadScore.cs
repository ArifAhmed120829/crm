using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    /// <summary>
    /// Stores calculated lead scoring data with firmographic and behavioral components
    /// </summary>
    public class LeadScore : BaseMix
    {
        [Required]
        public Guid LeadId { get; set; }
        
        // Firmographic Score (X-axis) - Static attributes, never decays
        public int FirmographicScore { get; set; } = 0; // Max: 50
        
        // Behavioral Score (Y-axis) - Dynamic engagement signals
        public int RawBehavioralScore { get; set; } = 0; // Max: 37
        
        // Decayed Behavioral Score - BS(t) = BSraw × e^(-λt)
        public decimal DecayedBehavioralScore { get; set; } = 0;
        
        // Total Score - TS = FS + BS(t)
        public decimal TotalScore { get; set; } = 0; // Max: ~87
        
        // Lead Band Classification
        [StringLength(10)]
        public string Band { get; set; } = "COLD"; // HOT / WARM / COLD
        
        // Time tracking for decay calculation
        public DateTime FirstTouchDate { get; set; } = DateTime.UtcNow; // t_0
        
        public DateTime? LastEngagementDate { get; set; } // t_last
        
        // Decay constant (default: 0.1)
        public decimal DecayConstant { get; set; } = 0.1m;
        
        // Weeks since last engagement (computed)
        public int WeeksSinceLastEngagement { get; set; } = 0;
        
        // Score velocity (change per week)
        public decimal? ScoreVelocity { get; set; }
        
        // Previous total score for velocity calculation
        public decimal? PreviousTotalScore { get; set; }
        
        // Last calculation timestamp
        public DateTime LastCalculatedAt { get; set; } = DateTime.UtcNow;
        
        // Navigation property
        [ForeignKey("LeadId")]
        public virtual Lead? Lead { get; set; }
    }
}
