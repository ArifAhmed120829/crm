using System;

namespace CRM.Core.Models
{
    /// <summary>
    /// Links a user as a participant to any activity (Meeting, Task, Location, Email).
    /// Uses a discriminator string (ActivityType) so one table covers all activity types.
    /// Lead assignment is NOT affected — this is only for activity-level multi-user pairing.
    /// </summary>
    public class ActivityParticipant
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        /// <summary>The ID of the parent activity (Meeting, NewTask, Location, EmailActivity)</summary>
        public Guid ActivityId { get; set; }

        /// <summary>"Meeting", "Task", "Location", "Email"</summary>
        public string ActivityType { get; set; } = string.Empty;

        /// <summary>The participant user's ID</summary>
        public Guid UserId { get; set; }

        /// <summary>Denormalized full name for fast display without extra joins</summary>
        public string? UserFullName { get; set; }

        public Guid CompanyId { get; set; }

        public DateTime DateAdded { get; set; } = DateTime.UtcNow;

        public bool IsDeleted { get; set; } = false;

        // Navigation
        public virtual User? User { get; set; }
    }
}
