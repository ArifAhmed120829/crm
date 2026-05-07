using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Application.Services.FileManagement.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CRM.Application.Services.FileManagement
{
    /// <summary>
    /// Service for encrypting and decrypting files using AES-256-GCM with envelope encryption
    /// </summary>
    public class EncryptionService : IEncryptionService
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;
        private const int KeySizeBytes = 32; // 256 bits
        private const int NonceSizeBytes = 12; // 96 bits (recommended for AES-GCM)
        private const int TagSizeBytes = 16; // 128 bits

        public EncryptionService(AppDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        /// <summary>
        /// Encrypts a file stream using AES-256-GCM with a unique DEK
        /// </summary>
        public async Task<EncryptedFileResult> EncryptFileAsync(Stream fileStream)
        {
            // Generate a unique DEK for this file
            var dek = await GenerateDEKAsync();
            var dekBytes = Convert.FromBase64String(dek);

            // Generate random nonce (IV)
            var nonce = new byte[NonceSizeBytes];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(nonce);
            }

            // Read file content
            using var memoryStream = new MemoryStream();
            await fileStream.CopyToAsync(memoryStream);
            var plaintext = memoryStream.ToArray();

            // Encrypt using AES-256-GCM
            var ciphertext = new byte[plaintext.Length];
            var tag = new byte[TagSizeBytes];

            using (var aesGcm = new AesGcm(dekBytes, TagSizeBytes))
            {
                aesGcm.Encrypt(nonce, plaintext, ciphertext, tag);
            }

            // Combine into a single binary header: Nonce (12) + Tag (16) + Ciphertext
            var combinedContent = new byte[NonceSizeBytes + TagSizeBytes + ciphertext.Length];
            Buffer.BlockCopy(nonce, 0, combinedContent, 0, NonceSizeBytes);
            Buffer.BlockCopy(tag, 0, combinedContent, NonceSizeBytes, TagSizeBytes);
            Buffer.BlockCopy(ciphertext, 0, combinedContent, NonceSizeBytes + TagSizeBytes, ciphertext.Length);

            // Wrap the DEK with master KEK
            var kekReference = _configuration["FileManagement:MasterKeyReference"] ?? "master-kek-v1";
            var wrappedDek = await WrapDEKAsync(dek, kekReference);

            // Create and save encryption key record
            var encryptionKeyId = Guid.NewGuid();
            var encryptionKeyEntity = new Core.Models.EncryptionKey
            {
                Id = encryptionKeyId,
                KeyReference = kekReference,
                WrappedDEK = wrappedDek,
                CreatedAt = DateTime.UtcNow
            };

            _context.EncryptionKeys.Add(encryptionKeyEntity);
            await _context.SaveChangesAsync();

            return new EncryptedFileResult
            {
                EncryptedContent = combinedContent,
                WrappedDEK = wrappedDek,
                EncryptionKeyId = encryptionKeyId,
                KeyReference = kekReference,
                Nonce = nonce,
                Tag = tag
            };
        }

        /// <summary>
        /// Decrypts encrypted file content using the stored encryption key
        /// </summary>
        public async Task<Stream> DecryptFileAsync(byte[] encryptedContent, Guid encryptionKeyId)
        {
            // Retrieve encryption key from database
            var encryptionKey = await _context.EncryptionKeys
                .FirstOrDefaultAsync(k => k.Id == encryptionKeyId);

            if (encryptionKey == null)
            {
                throw new InvalidOperationException($"Encryption key not found: {encryptionKeyId}");
            }

            // Unwrap the DEK
            var dek = await UnwrapDEKAsync(encryptionKey.WrappedDEK, encryptionKeyId);
            var dekBytes = Convert.FromBase64String(dek);

            // Extract from binary header: Nonce (12) + Tag (16) + Ciphertext
            if (encryptedContent.Length < NonceSizeBytes + TagSizeBytes)
            {
                throw new InvalidOperationException("Encrypted content is too short or malformed.");
            }

            var nonce = new byte[NonceSizeBytes];
            var tag = new byte[TagSizeBytes];
            var ciphertext = new byte[encryptedContent.Length - NonceSizeBytes - TagSizeBytes];

            Buffer.BlockCopy(encryptedContent, 0, nonce, 0, NonceSizeBytes);
            Buffer.BlockCopy(encryptedContent, NonceSizeBytes, tag, 0, TagSizeBytes);
            Buffer.BlockCopy(encryptedContent, NonceSizeBytes + TagSizeBytes, ciphertext, 0, ciphertext.Length);

            // Decrypt using AES-256-GCM
            var plaintext = new byte[ciphertext.Length];

            using (var aesGcm = new AesGcm(dekBytes, TagSizeBytes))
            {
                aesGcm.Decrypt(nonce, ciphertext, tag, plaintext);
            }

            return new MemoryStream(plaintext);
        }

        /// <summary>
        /// Generates a random 256-bit Data Encryption Key (DEK)
        /// </summary>
        public Task<string> GenerateDEKAsync()
        {
            var key = new byte[KeySizeBytes];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(key);
            }
            return Task.FromResult(Convert.ToBase64String(key));
        }

        /// <summary>
        /// Wraps (encrypts) a DEK using the master Key Encryption Key (KEK)
        /// </summary>
        public async Task<string> WrapDEKAsync(string dek, string kekReference)
        {
            // In production, this would use Azure Key Vault or similar
            // For now, we'll use a simple encryption with a master key from configuration
            
            var masterKey = _configuration["FileManagement:MasterEncryptionKey"];
            if (string.IsNullOrEmpty(masterKey))
            {
                // Generate a default master key for development (NOT for production!)
                masterKey = Convert.ToBase64String(new byte[KeySizeBytes]);
                using (var rng = RandomNumberGenerator.Create())
                {
                    var keyBytes = new byte[KeySizeBytes];
                    rng.GetBytes(keyBytes);
                    masterKey = Convert.ToBase64String(keyBytes);
                }
            }

            var masterKeyBytes = Convert.FromBase64String(masterKey);
            var dekBytes = Convert.FromBase64String(dek);

            // Generate nonce for wrapping
            var nonce = new byte[NonceSizeBytes];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(nonce);
            }

            // Encrypt DEK with master key
            var wrappedDek = new byte[dekBytes.Length];
            var tag = new byte[TagSizeBytes];

            using (var aesGcm = new AesGcm(masterKeyBytes, TagSizeBytes))
            {
                aesGcm.Encrypt(nonce, dekBytes, wrappedDek, tag);
            }

            // Store nonce, tag, and wrapped key together
            var result = $"{Convert.ToBase64String(nonce)}|{Convert.ToBase64String(tag)}|{Convert.ToBase64String(wrappedDek)}";
            
            return await Task.FromResult(result);
        }

        /// <summary>
        /// Unwraps (decrypts) a DEK using the master KEK
        /// </summary>
        public async Task<string> UnwrapDEKAsync(string wrappedDek, Guid encryptionKeyId)
        {
            // Retrieve encryption key to get KEK reference
            var encryptionKey = await _context.EncryptionKeys
                .FirstOrDefaultAsync(k => k.Id == encryptionKeyId);

            if (encryptionKey == null)
            {
                throw new InvalidOperationException($"Encryption key not found: {encryptionKeyId}");
            }

            // Parse wrapped DEK
            var parts = wrappedDek.Split('|');
            if (parts.Length != 3)
            {
                throw new InvalidOperationException("Invalid wrapped DEK format");
            }

            var nonce = Convert.FromBase64String(parts[0]);
            var tag = Convert.FromBase64String(parts[1]);
            var encryptedDek = Convert.FromBase64String(parts[2]);

            // Get master key
            var masterKey = _configuration["FileManagement:MasterEncryptionKey"];
            if (string.IsNullOrEmpty(masterKey))
            {
                throw new InvalidOperationException("Master encryption key not configured");
            }

            var masterKeyBytes = Convert.FromBase64String(masterKey);

            // Decrypt DEK
            var dekBytes = new byte[encryptedDek.Length];

            using (var aesGcm = new AesGcm(masterKeyBytes, TagSizeBytes))
            {
                aesGcm.Decrypt(nonce, encryptedDek, tag, dekBytes);
            }

            return Convert.ToBase64String(dekBytes);
        }
    }
}
