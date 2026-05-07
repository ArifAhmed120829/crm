using System;
using System.IO;
using System.Threading.Tasks;
using CRM.Application.Services.FileManagement.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Services.FileManagement
{
    /// <summary>
    /// Service for managing physical file storage with GUID-based naming
    /// </summary>
    public class StorageService : IStorageService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<StorageService> _logger;
        private readonly string _storagePath;

        public StorageService(IConfiguration configuration, ILogger<StorageService> logger)
        {
            _configuration = configuration;
            _logger = logger;

            // Get storage path from configuration or use default
            _storagePath = _configuration["FileManagement:StoragePath"] ?? Path.Combine(Directory.GetCurrentDirectory(), "FileStorage");

            // Ensure storage directory exists
            if (!Directory.Exists(_storagePath))
            {
                Directory.CreateDirectory(_storagePath);
                _logger.LogInformation("Created file storage directory: {StoragePath}", _storagePath);
            }
        }

        /// <summary>
        /// Saves encrypted file content to storage with GUID-based filename
        /// </summary>
        public async Task<string> SaveFileAsync(byte[] encryptedContent, string originalFileName)
        {
            try
            {
                // Generate GUID-based filename
                var storedFileName = GenerateStoredFileName(originalFileName);
                var fullPath = Path.Combine(_storagePath, storedFileName);

                // Write encrypted content to file
                await File.WriteAllBytesAsync(fullPath, encryptedContent);

                _logger.LogInformation("Saved file: {StoredFileName} (Original: {OriginalFileName})", 
                    storedFileName, originalFileName);

                return storedFileName;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving file: {OriginalFileName}", originalFileName);
                throw;
            }
        }

        /// <summary>
        /// Retrieves encrypted file content from storage
        /// </summary>
        public async Task<byte[]> RetrieveFileAsync(string storedFileName)
        {
            try
            {
                var fullPath = Path.Combine(_storagePath, storedFileName);

                if (!File.Exists(fullPath))
                {
                    throw new FileNotFoundException($"File not found: {storedFileName}");
                }

                var content = await File.ReadAllBytesAsync(fullPath);

                _logger.LogInformation("Retrieved file: {StoredFileName}", storedFileName);

                return content;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving file: {StoredFileName}", storedFileName);
                throw;
            }
        }

        /// <summary>
        /// Permanently deletes a file from storage
        /// </summary>
        public Task<bool> DeleteFileAsync(string storedFileName)
        {
            try
            {
                var fullPath = Path.Combine(_storagePath, storedFileName);

                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                    _logger.LogInformation("Deleted file: {StoredFileName}", storedFileName);
                    return Task.FromResult(true);
                }

                _logger.LogWarning("File not found for deletion: {StoredFileName}", storedFileName);
                return Task.FromResult(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting file: {StoredFileName}", storedFileName);
                throw;
            }
        }

        /// <summary>
        /// Generates a GUID-based filename with extension from original file
        /// </summary>
        public string GenerateStoredFileName(string originalFileName)
        {
            // Extract extension from original filename
            var extension = Path.GetExtension(originalFileName);
            
            // Generate GUID-based filename
            var guid = Guid.NewGuid().ToString("N"); // N format removes hyphens
            
            // Combine GUID with extension
            var storedFileName = $"{guid}{extension}";

            return storedFileName;
        }
    }
}
