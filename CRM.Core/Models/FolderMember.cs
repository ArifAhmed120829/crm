using System;
using CRM.Core.Enums;

namespace CRM.Core.Models
{
    /// <summary>
    /// Represents a user's membership in a folder with specific role
    /// </summary>
    public class FolderMember
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        /// <summary>
        /// Folder ID
        /// </summary>
        public Guid FolderId { get; set; }

        /// <summary>
        /// User ID of the member
        /// </summary>
        public Guid UserId { get; set; }

        /// <summary>
        /// Role of the member (Contributor_Edit or Contributor_View)
        /// </summary>
        public FolderRole Role { get; set; }

        /// <summary>
        /// Timestamp when member was added
        /// </summary>
        public DateTime AddedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// User ID of who added this member
        /// </summary>
        public Guid AddedByUserId { get; set; }

        // Navigation properties
        public Folder Folder { get; set; } = null!;
        public User User { get; set; } = null!;
        public User AddedBy { get; set; } = null!;
    }
}
