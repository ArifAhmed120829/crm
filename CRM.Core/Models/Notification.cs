using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class Notification : BaseMix
    {
       
        public Guid UserId { get; set; }
        
      
        public string Title { get; set; }
     
        public string Message { get; set; }
        
       
        public string Type { get; set; }
        
      
        public Guid? RelatedEntityId { get; set; }
        
       
        public string? ActionUrl { get; set; }
        
      
        public bool IsRead { get; set; }
        public DateTime? ReadDate { get; set; }
        public DateTime? ScheduledAt { get; set; }
        
        // New fields for multi-channel notification system
        public string Channel { get; set; } = "InApp"; // InApp, Push, Email
        public string Category { get; set; } = "Activity"; // Approval, Deadline, Activity, Summary, Alert
        public bool IsDismissed { get; set; } = false; // For push notifications
        public bool EmailSent { get; set; } = false; // Email delivery tracking
        public bool PushSent { get; set; } = false; // Push delivery tracking
        public DateTime? EmailSentAt { get; set; }
        public DateTime? PushSentAt { get; set; }
        public DateTime? DismissedAt { get; set; }
    }
}
