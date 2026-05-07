using System;

namespace CRM.Core.Models
{
    /// <summary>
    /// Represents granular file-level permissions for a user
    /// </summary>
    public class FilePermission
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        /// <summary>
        /// File ID
        /// </summary>
        public Guid FileId { get; set; }

        /// <summary>
        /// User ID to whom permission is granted
        /// </summary>
        public Guid GrantedToUserId { get; set; }

        /// <summary>
        /// Whether user can view the file
        /// </summary>
        public bool CanView { get; set; }

        /// <summary>
        /// Whether user can download the file
        /// </summary>
        public bool CanDownload { get; set; }

        /// <summary>
        /// User ID of who granted this permission
        /// </summary>
        public Guid GrantedByUserId { get; set; }

        /// <summary>
        /// Timestamp when permission was granted
        /// </summary>
        public DateTime GrantedAt { get; set; } = DateTime.UtcNow;

        // Navigation properties
        public FileEntity File { get; set; } = null!;
        public User GrantedTo { get; set; } = null!;
        public User GrantedBy { get; set; } = null!;
    }
}
