namespace CRM.Core.Models
{
    /// <summary>
    /// Represents a single change event in the activity audit trail.
    /// Tracks who changed what field, when it occurred, and the before/after values.
    /// </summary>
    public class ActivityHistory
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        
        // Activity reference
        public Guid ActivityId { get; set; }
        public string ActivityType { get; set; } = string.Empty; // "Meeting", "Task", "Location", "Email"
        
        // Change details
        public string FieldName { get; set; } = string.Empty;
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }
        
        // Audit information
        public Guid ChangedByUserId { get; set; }
        public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
        
        // Navigation property
        public User? ChangedByUser { get; set; }
    }
}
