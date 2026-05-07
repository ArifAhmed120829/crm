using System;

namespace CRM.Core.Models
{
    /// <summary>
    /// Represents a file share between users
    /// </summary>
    public class FileShareEntity
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        /// <summary>
        /// File ID being shared
        /// </summary>
        public Guid FileId { get; set; }

        /// <summary>
        /// User ID of who shared the file
        /// </summary>
        public Guid SharedByUserId { get; set; }

        /// <summary>
        /// User ID of the recipient
        /// </summary>
        public Guid SharedToUserId { get; set; }

        /// <summary>
        /// Timestamp when file was shared
        /// </summary>
        public DateTime SharedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Optional message to recipient
        /// </summary>
        public string? Message { get; set; }

        /// <summary>
        /// Expiration date for the share (null if NoExpiry is true)
        /// </summary>
        public DateTime? ExpiresAt { get; set; }

        /// <summary>
        /// If true, share never expires
        /// </summary>
        public bool NoExpiry { get; set; } = false;

        /// <summary>
        /// Whether the recipient has viewed this shared file
        /// </summary>
        public bool IsViewed { get; set; } = false;

        /// <summary>
        /// Timestamp when the file was first viewed by recipient
        /// </summary>
        public DateTime? ViewedAt { get; set; }

        // Navigation properties
        public FileEntity File { get; set; } = null!;
        public User SharedBy { get; set; } = null!;
        public User SharedTo { get; set; } = null!;
    }
}
