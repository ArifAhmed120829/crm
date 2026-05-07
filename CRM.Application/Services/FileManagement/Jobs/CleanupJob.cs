using CRM.Application.Services.FileManagement.Interfaces;
using CRM.DataAccess.Data;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Services.FileManagement.Jobs;

public class CleanupJob
{
    private readonly AppDbContext _context;
    private readonly IStorageService _storageService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CleanupJob> _logger;

    public CleanupJob(
        AppDbContext context,
        IStorageService storageService,
        IConfiguration configuration,
        ILogger<CleanupJob> logger)
    {
        _context = context;
        _storageService = storageService;
        _configuration = configuration;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 2)]
    public async Task ExecuteAsync()
    {
        try
        {
            _logger.LogInformation("Starting cleanup job for soft-deleted files");

            // Get retention period from configuration (default 30 days)
            var retentionDays = int.Parse(_configuration["FileManagement:SoftDeleteRetentionDays"] ?? "30");
            var cutoffDate = DateTime.UtcNow.AddDays(-retentionDays);

            _logger.LogInformation("Cleaning up files deleted before {CutoffDate} (retention: {Days} days)", 
                cutoffDate, retentionDays);

            // Get all soft-deleted files older than retention period
            var filesToDelete = await _context.Files
                .Where(f => f.IsDeleted && f.DeletedAt.HasValue && f.DeletedAt.Value < cutoffDate)
                .ToListAsync();

            _logger.LogInformation("Found {Count} files to permanently delete", filesToDelete.Count);

            var deletedCount = 0;
            var errorCount = 0;

            foreach (var file in filesToDelete)
            {
                try
                {
                    // Delete physical file from storage
                    var deleted = await _storageService.DeleteFileAsync(file.StoredFileName);

                    if (deleted)
                    {
                        // Delete encryption key if it's not used by other files
                        var keyInUse = await _context.Files
                            .AnyAsync(f => f.EncryptionKeyId == file.EncryptionKeyId && f.Id != file.Id);

                        if (!keyInUse)
                        {
                            var encryptionKey = await _context.EncryptionKeys.FindAsync(file.EncryptionKeyId);
                            if (encryptionKey != null)
                            {
                                _context.EncryptionKeys.Remove(encryptionKey);
                            }
                        }

                        // Delete file metadata from database
                        _context.Files.Remove(file);

                        deletedCount++;
                        _logger.LogInformation("Permanently deleted file {FileId} ({FileName})", 
                            file.Id, file.OriginalFileName);
                    }
                    else
                    {
                        _logger.LogWarning("Failed to delete physical file {StoredFileName} for file {FileId}", 
                            file.StoredFileName, file.Id);
                        errorCount++;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error deleting file {FileId} ({FileName})", 
                        file.Id, file.OriginalFileName);
                    errorCount++;
                }
            }

            // Save all changes
            await _context.SaveChangesAsync();

            _logger.LogInformation("Cleanup job completed: {Deleted} files deleted, {Errors} errors", 
                deletedCount, errorCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing cleanup job");
            throw; // Re-throw to trigger Hangfire retry
        }
    }
}
