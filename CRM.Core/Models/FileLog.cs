using System;
using CRM.Core.Enums;

namespace CRM.Core.Models
{
    /// <summary>
    /// Represents an immutable audit log entry for file operations
    /// </summary>
    public class FileLog
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        /// <summary>
        /// Folder ID (nullable)
        /// </summary>
        public Guid? FolderId { get; set; }

        /// <summary>
        /// File ID (nullable)
        /// </summary>
        public Guid? FileId { get; set; }

        /// <summary>
        /// User ID of who performed the action
        /// </summary>
        public Guid ActorUserId { get; set; }

        /// <summary>
        /// Type of action performed
        /// </summary>
        public FileAction Action { get; set; }

        /// <summary>
        /// Timestamp of the action
        /// </summary>
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// IP address of the actor
        /// </summary>
        public string IPAddress { get; set; } = string.Empty;

        /// <summary>
        /// User agent of the actor
        /// </summary>
        public string UserAgent { get; set; } = string.Empty;

        /// <summary>
        /// Additional metadata as JSON
        /// </summary>
        public string? MetaJson { get; set; }

        // Navigation properties
        public Folder? Folder { get; set; }
        public FileEntity? File { get; set; }
        public User Actor { get; set; } = null!;
    }
}
