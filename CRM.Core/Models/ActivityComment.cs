using System;

namespace CRM.Core.Models
{
    public class ActivityComment
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        /// <summary>The ID of the parent activity (Meeting, NewTask, Location, EmailActivity)</summary>
        public Guid ActivityId { get; set; }

        /// <summary>"Meeting", "Task", "Location", "Email"</summary>
        public string ActivityType { get; set; } = string.Empty;

        public string Message { get; set; } = string.Empty;

        /// <summary>ASP.NET Identity user ID string</summary>
        public string? SenderUserId { get; set; }

        /// <summary>Denormalized full name for fast display</summary>
        public string? SenderName { get; set; }

        /// <summary>"SDR", "Admin", "Manager", etc.</summary>
        public string? SenderRole { get; set; }

        public Guid CompanyId { get; set; }

        public DateTime DateAdded { get; set; } = DateTime.UtcNow;

        public bool IsDeleted { get; set; } = false;

        /// <summary>Next action type (Task, Site Visit, Location, Email, etc.) - Required for SDR, Optional for Admin</summary>
        public string? NextAction { get; set; }

        /// <summary>Follow-up date for the next action - Required for SDR, Optional for Admin</summary>
        public DateTime? NextActionDate { get; set; }
    }
}
