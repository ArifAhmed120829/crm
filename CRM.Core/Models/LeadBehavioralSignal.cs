using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    /// <summary>
    /// Tracks individual behavioral engagement signals for lead scoring
    /// </summary>
    public class LeadBehavioralSignal : BaseMix
    {
        [Required]
        public Guid LeadId { get; set; }
        
        [Required]
        [StringLength(50)]
        public string SignalType { get; set; } = string.Empty;
        // Values: ProductPageVisit, PricingPageVisit, EmailReply, EmailEngagement, DemoAttended, IntentSignal
        
        [Required]
        public int SignalValue { get; set; } // Weight: 10, 5, 7, 5, 5, 5
        
        [Required]
        public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
        
        [StringLength(100)]
        public string? Source { get; set; } // GA4, Email Platform, CRM Activity, etc.
        
        [Column(TypeName = "jsonb")]
        public string? Metadata { get; set; } // Additional context as JSON
        
        public bool IsActive { get; set; } = true; // Can be deactivated without deletion
        
        // Navigation property
        [ForeignKey("LeadId")]
        public virtual Lead? Lead { get; set; }
    }
}
