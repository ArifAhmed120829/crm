using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Core.Enums;
using CRM.DataAccess.Data;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Services.FileManagement.Jobs;

public class AVScanJob
{
    private readonly AppDbContext _context;
    private readonly IAVScannerService _avScanner;
    private readonly INotificationService _notificationService;
    private readonly IAuditService _auditService;
    private readonly ILogger<AVScanJob> _logger;

    public AVScanJob(
        AppDbContext context,
        IAVScannerService avScanner,
        INotificationService notificationService,
        IAuditService auditService,
        ILogger<AVScanJob> logger)
    {
        _context = context;
        _avScanner = avScanner;
        _notificationService = notificationService;
        _auditService = auditService;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 3, DelaysInSeconds = new[] { 60, 300, 900 })] // 1min, 5min, 15min
    public async Task ExecuteAsync(Guid fileId)
    {
        try
        {
            _logger.LogInformation("Starting AV scan for file {FileId}", fileId);

            // Get file details
            var file = await _context.Files
                .Include(f => f.Folder)
                .FirstOrDefaultAsync(f => f.Id == fileId);

            if (file == null)
            {
                _logger.LogWarning("File {FileId} not found for AV scan", fileId);
                return;
            }

            // Scan the file
            var scanResult = await _avScanner.ScanFileAsync(file.StoredFileName);

            switch (scanResult)
            {
                case ScanResult.Clean:
                    // Mark file as available
                    file.IsAvailable = true;
                    _logger.LogInformation("File {FileId} passed AV scan - marked as available", fileId);

                    // Log the scan result
                    await _auditService.LogActionAsync(
                        FileAction.Upload, // Using Upload as there's no AVScan action in the enum
                        file.FolderId,
                        fileId,
                        "System",
                        "0.0.0.0",
                        "AVScanner",
                        new { ScanResult = "Clean", FileName = file.OriginalFileName });
                    break;

                case ScanResult.Infected:
                    // Quarantine the file
                    file.IsDeleted = true;
                    file.DeletedAt = DateTime.UtcNow;
                    file.IsAvailable = false;

                    _logger.LogWarning("File {FileId} failed AV scan - quarantined", fileId);

                    // Notify uploader and folder owner
                    var uploaderUserId = file.UploaderUserId.ToString();
                    
                    // TODO: Implement NotifyFileQuarantinedAsync in NotificationService
                    // For now, we'll use NotifyFileDeletedAsync as a placeholder
                    await _notificationService.NotifyFileDeletedAsync(fileId, file.FolderId ?? Guid.Empty, "System");

                    // Log the quarantine action
                    await _auditService.LogActionAsync(
                        FileAction.Delete, // Using Delete as there's no Quarantine action in the enum yet
                        file.FolderId,
                        fileId,
                        "System",
                        "0.0.0.0",
                        "AVScanner",
                        new { ScanResult = "Infected", Reason = "Malware detected", FileName = file.OriginalFileName });
                    break;

                case ScanResult.Error:
                    _logger.LogError("AV scan error for file {FileId} - will retry", fileId);
                    throw new Exception($"AV scan failed for file {fileId}"); // Trigger retry
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation("AV scan completed for file {FileId} with result: {Result}", fileId, scanResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing AV scan job for file {FileId}", fileId);
            throw; // Re-throw to trigger Hangfire retry
        }
    }
}
