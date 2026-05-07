using System.ComponentModel.DataAnnotations;

namespace CRM.Application.DTOs
{
    public class TrackBehavioralSignalDto
    {
        [Required]
        public Guid LeadId { get; set; }
        
        [Required]
        [StringLength(50)]
        public string SignalType { get; set; } = string.Empty;
        // ProductPageVisit, PricingPageVisit, EmailReply, EmailEngagement, DemoAttended, IntentSignal
        
        public DateTime? OccurredAt { get; set; }
        
        [StringLength(100)]
        public string? Source { get; set; }
        
        public Dictionary<string, object>? Metadata { get; set; }
    }

    public class BulkTrackBehavioralSignalDto
    {
        [Required]
        public List<TrackBehavioralSignalDto> Signals { get; set; } = new();
    }
}
