using System;
using System.Collections.Generic;

namespace CRM.Core.Models
{
    /// <summary>
    /// Represents an encrypted file in the file management system
    /// </summary>
    public class FileEntity
    {
        /// <summary>
        /// Unique identifier for the file
        /// </summary>
        public Guid Id { get; set; } = Guid.NewGuid();

        /// <summary>
        /// Folder ID (nullable for root-level files)
        /// </summary>
        public Guid? FolderId { get; set; }

        /// <summary>
        /// Original filename (user-visible name)
        /// </summary>
        public string OriginalFileName { get; set; } = string.Empty;

        /// <summary>
        /// GUID-based storage filename (never exposed to users)
        /// </summary>
        public string StoredFileName { get; set; } = string.Empty;

        /// <summary>
        /// MIME type of the file
        /// </summary>
        public string MimeType { get; set; } = string.Empty;

        /// <summary>
        /// File size in bytes
        /// </summary>
        public long FileSizeBytes { get; set; }

        /// <summary>
        /// User ID of the uploader
        /// </summary>
        public Guid UploaderUserId { get; set; }

        /// <summary>
        /// Timestamp when file was uploaded
        /// </summary>
        public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Timestamp when file was soft deleted
        /// </summary>
        public DateTime? DeletedAt { get; set; }

        /// <summary>
        /// Whether file is soft deleted
        /// </summary>
        public bool IsDeleted { get; set; } = false;

        /// <summary>
        /// Reference to encryption key for this file
        /// </summary>
        public Guid EncryptionKeyId { get; set; }

        /// <summary>
        /// SHA-256 checksum for integrity validation
        /// </summary>
        public string ChecksumSHA256 { get; set; } = string.Empty;

        /// <summary>
        /// Whether file is available (false until AV scan completes)
        /// </summary>
        public bool IsAvailable { get; set; } = false;

        // Navigation properties
        public Folder Folder { get; set; } = null!;
        public User Uploader { get; set; } = null!;
        public EncryptionKey EncryptionKey { get; set; } = null!;
        public ICollection<FilePermission> Permissions { get; set; } = new List<FilePermission>();
        public ICollection<FileShareEntity> Shares { get; set; } = new List<FileShareEntity>();
    }
}
