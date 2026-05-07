using System;
using CRM.Core.Enums;

namespace CRM.Core.Models
{
    /// <summary>
    /// Represents a file-related notification for a user
    /// </summary>
    public class FileNotification : BaseMix
    {
        /// <summary>
        /// User ID of the recipient
        /// </summary>
        public Guid RecipientUserId { get; set; }

        /// <summary>
        /// Type of notification
        /// </summary>
        public FileNotificationType Type { get; set; }

        /// <summary>
        /// Notification message
        /// </summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// Whether notification has been read
        /// </summary>
        public bool IsRead { get; set; } = false;

        /// <summary>
        /// Related file ID (nullable)
        /// </summary>
        public Guid? RelatedFileId { get; set; }

        /// <summary>
        /// Related folder ID (nullable)
        /// </summary>
        public Guid? RelatedFolderId { get; set; }

        /// <summary>
        /// Timestamp when notification was created
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation properties
        public User Recipient { get; set; } = null!;
        public FileEntity? RelatedFile { get; set; }
        public Folder? RelatedFolder { get; set; }
    }
}
