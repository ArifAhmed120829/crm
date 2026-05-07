using System;
using CRM.Core.Enums;

namespace CRM.Core.Models
{
    /// <summary>
    /// Represents a file or folder shared externally via a secure link to an email
    /// </summary>
    public class ExternalShareEntity
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        /// <summary>
        /// Unique secure token for the public URL
        /// </summary>
        public string Token { get; set; } = Guid.NewGuid().ToString("N");

        /// <summary>
        /// Whether this shares a File or a Folder
        /// </summary>
        public ExternalShareType EntityType { get; set; }

        /// <summary>
        /// ID of the File or Folder being shared
        /// </summary>
        public Guid EntityId { get; set; }

        /// <summary>
        /// The external email address this is intended for
        /// </summary>
        public string RecipientEmail { get; set; } = string.Empty;

        /// <summary>
        /// True if the user can download/view
        /// </summary>
        public bool CanView { get; set; } = true;

        /// <summary>
        /// True if the user can upload/edit (for folders)
        /// </summary>
        public bool CanEdit { get; set; }

        /// <summary>
        /// Expiration date for the link
        /// </summary>
        public DateTime ExpiresAt { get; set; }

        /// <summary>
        /// If true, link never expires
        /// </summary>
        public bool NoExpiry { get; set; } = false;

        /// <summary>
        /// The User who created this share
        /// </summary>
        public Guid SharedByUserId { get; set; }

        /// <summary>
        /// When the link was created
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation
        public User SharedBy { get; set; } = null!;
    }

    public enum ExternalShareType
    {
        File = 0,
        Folder = 1
    }
}
