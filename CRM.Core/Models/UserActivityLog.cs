namespace CRM.Core.Models
{
    /// <summary>
    /// Tracks CRUD operations performed by users for admin audit purposes.
    /// </summary>
    public class UserActivityLog
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        // Who performed the action
        public Guid ActorUserId { get; set; }
        public string? ActorUserName { get; set; }

        // What entity was affected
        public string EntityType { get; set; } = string.Empty; // "User", "Lead", "Deal", etc.
        public Guid? EntityId { get; set; }
        public string? EntityName { get; set; }

        // What action was taken
        public string Action { get; set; } = string.Empty; // "Create", "Update", "Delete"

        // Optional detail / description
        public string? Description { get; set; }

        // Company context
        public Guid CompanyId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation
        public User? ActorUser { get; set; }
    }
}
