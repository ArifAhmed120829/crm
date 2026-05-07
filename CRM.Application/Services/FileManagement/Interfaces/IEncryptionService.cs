using System;
using System.IO;
using System.Threading.Tasks;
using CRM.Application.Services.FileManagement.Models;

namespace CRM.Application.Services.FileManagement.Interfaces
{
    /// <summary>
    /// Service for encrypting and decrypting files using AES-256-GCM with envelope encryption
    /// </summary>
    public interface IEncryptionService
    {
        /// <summary>
        /// Encrypts a file stream using AES-256-GCM with a unique DEK
        /// </summary>
        /// <param name="fileStream">File stream to encrypt</param>
        /// <returns>Encrypted file result with wrapped DEK</returns>
        Task<EncryptedFileResult> EncryptFileAsync(Stream fileStream);

        /// <summary>
        /// Decrypts encrypted file content using the stored encryption key
        /// </summary>
        /// <param name="encryptedContent">Encrypted file bytes</param>
        /// <param name="encryptionKeyId">Encryption key ID from database</param>
        /// <returns>Decrypted file stream</returns>
        Task<Stream> DecryptFileAsync(byte[] encryptedContent, Guid encryptionKeyId);

        /// <summary>
        /// Generates a random 256-bit Data Encryption Key (DEK)
        /// </summary>
        /// <returns>Base64-encoded DEK</returns>
        Task<string> GenerateDEKAsync();

        /// <summary>
        /// Wraps (encrypts) a DEK using the master Key Encryption Key (KEK)
        /// </summary>
        /// <param name="dek">Data Encryption Key to wrap</param>
        /// <param name="kekReference">Reference to the KEK in Key Vault</param>
        /// <returns>Wrapped (encrypted) DEK</returns>
        Task<string> WrapDEKAsync(string dek, string kekReference);

        /// <summary>
        /// Unwraps (decrypts) a DEK using the master KEK
        /// </summary>
        /// <param name="wrappedDek">Wrapped DEK</param>
        /// <param name="encryptionKeyId">Encryption key ID to retrieve KEK reference</param>
        /// <returns>Unwrapped (decrypted) DEK</returns>
        Task<string> UnwrapDEKAsync(string wrappedDek, Guid encryptionKeyId);
    }
}
