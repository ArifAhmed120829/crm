using System;

namespace CRM.Application.Services.FileManagement.Models
{
    /// <summary>
    /// Result of file encryption operation
    /// </summary>
    public class EncryptedFileResult
    {
        /// <summary>
        /// Encrypted file content
        /// </summary>
        public byte[] EncryptedContent { get; set; } = Array.Empty<byte>();

        /// <summary>
        /// Wrapped (encrypted) Data Encryption Key
        /// </summary>
        public string WrappedDEK { get; set; } = string.Empty;

        /// <summary>
        /// Encryption key ID
        /// </summary>
        public Guid EncryptionKeyId { get; set; }

        /// <summary>
        /// Key reference for Key Vault
        /// </summary>
        public string KeyReference { get; set; } = string.Empty;

        /// <summary>
        /// Nonce (IV) used for AES-GCM encryption
        /// </summary>
        public byte[] Nonce { get; set; } = Array.Empty<byte>();

        /// <summary>
        /// Authentication tag from AES-GCM
        /// </summary>
        public byte[] Tag { get; set; } = Array.Empty<byte>();
    }
}
