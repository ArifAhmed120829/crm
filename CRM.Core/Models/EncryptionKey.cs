using System;

namespace CRM.Core.Models
{
    /// <summary>
    /// Represents an encryption key reference for envelope encryption
    /// </summary>
    public class EncryptionKey
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        /// <summary>
        /// Reference to Key Vault key or encrypted key identifier
        /// </summary>
        public string KeyReference { get; set; } = string.Empty;

        /// <summary>
        /// Wrapped (encrypted) Data Encryption Key
        /// </summary>
        public string WrappedDEK { get; set; } = string.Empty;

        /// <summary>
        /// Timestamp when key was created
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Whether this key is active
        /// </summary>
        public bool IsActive { get; set; } = true;
    }
}
