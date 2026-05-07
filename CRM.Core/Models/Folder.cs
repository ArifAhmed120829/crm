using System;
using System.Collections.Generic;

namespace CRM.Core.Models
{
    /// <summary>
    /// Represents a folder in the hierarchical file management system
    /// </summary>
    public class Folder : BaseMix
    {
        /// <summary>
        /// Folder name (max 255 characters)
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// User ID of the folder owner (creator)
        /// </summary>
        public Guid CreatedByUserId { get; set; }

        /// <summary>
        /// Parent folder ID for nested structure (nullable for root folders)
        /// </summary>
        public Guid? ParentFolderId { get; set; }

        /// <summary>
        /// Timestamp when folder was created
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Timestamp when folder was soft deleted
        /// </summary>
        public DateTime? DeletedAt { get; set; }

        /// <summary>
        /// Reference to encryption key for this folder
        /// </summary>
        public Guid EncryptionKeyId { get; set; }

        /// <summary>
        /// Indicates if this is a global shared folder accessible to all company users
        /// </summary>
        public bool IsGlobalFolder { get; set; } = false;

        // Navigation properties
        public User CreatedBy { get; set; } = null!;
        public Folder? ParentFolder { get; set; }
        public EncryptionKey EncryptionKey { get; set; } = null!;
        public ICollection<Folder> ChildFolders { get; set; } = new List<Folder>();
        public ICollection<FileEntity> Files { get; set; } = new List<FileEntity>();
        public ICollection<FolderMember> Members { get; set; } = new List<FolderMember>();
    }
}
