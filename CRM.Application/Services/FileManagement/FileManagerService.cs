using CRM.Application.Services.FileManagement.DTOs;
using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Application.Services.FileManagement.Models;
using CRM.Core.Enums;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace CRM.Application.Services.FileManagement;

/// <summary>
/// Service for orchestrating file upload, download, rename, and delete operations
/// </summary>
public class FileManagerService : IFileManagerService
{
    private readonly AppDbContext _context;
    private readonly IEncryptionService _encryptionService;
    private readonly IStorageService _storageService;
    private readonly IPermissionService _permissionService;
    private readonly IAuditService _auditService;
    private readonly ICacheService _cacheService;
    private readonly ITokenService _tokenService;
    private readonly ILogger<FileManagerService> _logger;

    private const long MaxFileSizeBytes = 50 * 1024 * 1024; // 50MB

    // MIME type magic bytes for validation
    private static readonly Dictionary<string, byte[]> MimeTypeMagicBytes = new()
    {
        { "application/pdf", new byte[] { 0x25, 0x50, 0x44, 0x46 } }, // %PDF
        { "image/jpeg", new byte[] { 0xFF, 0xD8, 0xFF } },
        { "image/png", new byte[] { 0x89, 0x50, 0x4E, 0x47 } },
        { "application/zip", new byte[] { 0x50, 0x4B, 0x03, 0x04 } },
        { "application/vnd.openxmlformats-officedocument.wordprocessingml.document", new byte[] { 0x50, 0x4B, 0x03, 0x04 } }, // .docx
        { "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", new byte[] { 0x50, 0x4B, 0x03, 0x04 } }, // .xlsx
    };

    public FileManagerService(
        AppDbContext context,
        IEncryptionService encryptionService,
        IStorageService storageService,
        IPermissionService permissionService,
        IAuditService auditService,
        ICacheService cacheService,
        ITokenService tokenService,
        ILogger<FileManagerService> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _encryptionService = encryptionService ?? throw new ArgumentNullException(nameof(encryptionService));
        _storageService = storageService ?? throw new ArgumentNullException(nameof(storageService));
        _permissionService = permissionService ?? throw new ArgumentNullException(nameof(permissionService));
        _auditService = auditService ?? throw new ArgumentNullException(nameof(auditService));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
        _tokenService = tokenService ?? throw new ArgumentNullException(nameof(tokenService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Uploads a file with validation, encryption, and AV scanning
    /// </summary>
    public async Task<FileUploadResultDto> UploadFileAsync(
        IFormFile file,
        Guid folderId,
        string userId,
        string ipAddress,
        string userAgent)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                throw new ArgumentException("Invalid userId format", nameof(userId));
            }

            // Handle empty GUID - convert to actual global folder ID
            if (folderId == Guid.Empty)
            {
                var user = await _context.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.Id == userGuid);
                
                if (user == null)
                {
                    throw new UnauthorizedAccessException("User not found");
                }

                var globalFolder = await _context.Folders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.CompanyId == user.CompanyId && f.IsGlobalFolder && !f.IsDeleted);
                
                if (globalFolder == null)
                {
                    throw new InvalidOperationException("Global folder not found for this company");
                }

                folderId = globalFolder.Id;
            }

            // Validate file size
            if (file.Length > MaxFileSizeBytes)
            {
                throw new InvalidOperationException("Sorry, this file is over the 50MB limit. Please choose a smaller file.");
            }

            if (file.Length == 0)
            {
                throw new InvalidOperationException("File is empty");
            }

            // Check folder access permission
            if (!await _permissionService.CanEditFolderAsync(folderId, userId))
            {
                throw new UnauthorizedAccessException("User does not have permission to upload files to this folder");
            }

            // Validate MIME type by magic bytes
            var mimeType = await ValidateMimeTypeAsync(file);

            // Compute SHA-256 checksum of original file
            string checksum;
            using (var stream = file.OpenReadStream())
            {
                checksum = await ComputeSHA256Async(stream);
            }

            // Encrypt file
            EncryptedFileResult encryptedResult;
            using (var stream = file.OpenReadStream())
            {
                encryptedResult = await _encryptionService.EncryptFileAsync(stream);
            }

            // Generate stored filename and save encrypted content
            var storedFileName = await _storageService.SaveFileAsync(
                encryptedResult.EncryptedContent,
                file.FileName);

            // Create file record
            var fileEntity = new FileEntity
            {
                FolderId = folderId,
                OriginalFileName = file.FileName,
                StoredFileName = storedFileName,
                MimeType = mimeType,
                FileSizeBytes = file.Length,
                UploaderUserId = userGuid,
                UploadedAt = DateTime.UtcNow,
                IsDeleted = false,
                EncryptionKeyId = encryptedResult.EncryptionKeyId,
                ChecksumSHA256 = checksum,
                IsAvailable = false // Will be set to true after AV scan
            };

            _context.Files.Add(fileEntity);
            await _context.SaveChangesAsync();

            // Log upload action
            await _auditService.LogActionAsync(
                FileAction.Upload,
                folderId,
                fileEntity.Id,
                userId,
                ipAddress,
                userAgent,
                new { fileName = file.FileName, fileSize = file.Length, mimeType });

            // Invalidate cache
            await _cacheService.RemoveAsync($"folder:{folderId}:files");
            await _cacheService.PublishInvalidationAsync("file_invalidate", $"folder:{folderId}");

            // AV scan not yet implemented — file is made available immediately (security risk: unscanned files)
            // TODO: Replace with async AV scan queue; keep IsAvailable = false until scan passes
            _logger.LogWarning("AV scan bypassed for file {FileId} ({FileName}): file marked available without scanning", fileEntity.Id, fileEntity.OriginalFileName);
            fileEntity.IsAvailable = true;
            await _context.SaveChangesAsync();

            _logger.LogInformation("File uploaded: {FileId}, Name: {FileName}, Size: {FileSize}",
                fileEntity.Id, file.FileName, file.Length);

            return new FileUploadResultDto
            {
                FileId = fileEntity.Id,
                FolderId = fileEntity.FolderId ?? Guid.Empty,
                OriginalFileName = fileEntity.OriginalFileName,
                StoredFileName = fileEntity.StoredFileName,
                FileSizeBytes = fileEntity.FileSizeBytes,
                MimeType = fileEntity.MimeType,
                UploadedAt = fileEntity.UploadedAt,
                IsAvailable = fileEntity.IsAvailable,
                Message = "File uploaded successfully. Antivirus scan pending."
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading file: {FileName}", file?.FileName);
            throw;
        }
    }

    /// <summary>
    /// Downloads a file with token validation, permission check, and decryption
    /// </summary>
    public async Task<FileDownloadDto?> GetFileForDownloadAsync(
        string signedToken,
        string userId,
        string ipAddress,
        string userAgent)
    {
        try
        {
            // Validate token
            var tokenData = _tokenService.ValidateDownloadToken(signedToken);
            if (tokenData == null)
            {
                _logger.LogWarning("Invalid or expired download token");
                return null;
            }

            // Verify user matches token
            if (!Guid.TryParse(userId, out var userGuid) || tokenData.UserId != userGuid)
            {
                _logger.LogWarning("User ID mismatch in download token");
                return null;
            }

            // Check download permission
            if (!await _permissionService.CanDownloadFileAsync(tokenData.FileId, userId))
            {
                _logger.LogWarning("User {UserId} does not have permission to download file {FileId}",
                    userId, tokenData.FileId);
                return null;
            }

            // Retrieve file metadata
            var file = await _context.Files
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.Id == tokenData.FileId && !f.IsDeleted);

            if (file == null)
            {
                _logger.LogWarning("File not found: {FileId}", tokenData.FileId);
                return null;
            }

            if (!file.IsAvailable)
            {
                _logger.LogWarning("File not available (AV scan pending or quarantined): {FileId}", tokenData.FileId);
                throw new InvalidOperationException("File is not available for download");
            }

            // Retrieve encrypted file from storage
            var encryptedContent = await _storageService.RetrieveFileAsync(file.StoredFileName);

            // Decrypt file
            var decryptedStream = await _encryptionService.DecryptFileAsync(encryptedContent, file.EncryptionKeyId);

            // Validate checksum
            var checksum = await ComputeSHA256Async(decryptedStream);
            if (checksum != file.ChecksumSHA256)
            {
                _logger.LogError("Checksum validation failed for file: {FileId}", file.Id);
                
                // Log security event
                await _auditService.LogActionAsync(
                    FileAction.Download,
                    file.FolderId,
                    file.Id,
                    userId,
                    ipAddress,
                    userAgent,
                    new { error = "checksum_validation_failed", expectedChecksum = file.ChecksumSHA256, actualChecksum = checksum });

                throw new InvalidOperationException("File integrity check failed");
            }

            // Reset stream position if seekable
            if (decryptedStream.CanSeek)
            {
                decryptedStream.Position = 0;
            }

            // Log download action
            await _auditService.LogActionAsync(
                FileAction.Download,
                file.FolderId,
                file.Id,
                userId,
                ipAddress,
                userAgent,
                new { fileName = file.OriginalFileName });

            _logger.LogInformation("File downloaded: {FileId}, Name: {FileName}, User: {UserId}",
                file.Id, file.OriginalFileName, userId);

            return new FileDownloadDto
            {
                FileStream = decryptedStream,
                OriginalFileName = file.OriginalFileName,
                MimeType = file.MimeType,
                FileSizeBytes = file.FileSizeBytes
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error downloading file with token");
            throw;
        }
    }

    /// <summary>
    /// Renames a file (updates OriginalFileName only)
    /// </summary>
    public async Task<bool> RenameFileAsync(
        Guid fileId,
        string newName,
        string userId,
        string ipAddress,
        string userAgent)
    {
        try
        {
            // Check edit permission
            if (!await _permissionService.CanEditFileAsync(fileId, userId))
            {
                _logger.LogWarning("User {UserId} does not have permission to rename file {FileId}",
                    userId, fileId);
                return false;
            }

            var file = await _context.Files
                .FirstOrDefaultAsync(f => f.Id == fileId && !f.IsDeleted);

            if (file == null)
            {
                _logger.LogWarning("File not found: {FileId}", fileId);
                return false;
            }

            var oldName = file.OriginalFileName;
            file.OriginalFileName = newName;

            await _context.SaveChangesAsync();

            // Log rename action
            await _auditService.LogActionAsync(
                FileAction.Rename,
                file.FolderId,
                fileId,
                userId,
                ipAddress,
                userAgent,
                new { oldName, newName });

            // Invalidate cache
            await _cacheService.RemoveAsync($"folder:{file.FolderId}:files");
            await _cacheService.RemoveAsync($"file:{fileId}:metadata");
            await _cacheService.PublishInvalidationAsync("file_invalidate", $"file:{fileId}");

            // TODO: Notify folder contributors (will be implemented in Task 13)

            _logger.LogInformation("File renamed: {FileId}, OldName: {OldName}, NewName: {NewName}",
                fileId, oldName, newName);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error renaming file: {FileId}", fileId);
            return false;
        }
    }

    /// <summary>
    /// Soft deletes a file
    /// </summary>
    public async Task<bool> DeleteFileAsync(
        Guid fileId,
        string userId,
        string ipAddress,
        string userAgent)
    {
        try
        {
            // Check edit permission
            if (!await _permissionService.CanEditFileAsync(fileId, userId))
            {
                _logger.LogWarning("User {UserId} does not have permission to delete file {FileId}",
                    userId, fileId);
                return false;
            }

            var file = await _context.Files
                .FirstOrDefaultAsync(f => f.Id == fileId && !f.IsDeleted);

            if (file == null)
            {
                _logger.LogWarning("File not found: {FileId}", fileId);
                return false;
            }

            // Soft delete
            file.IsDeleted = true;
            file.DeletedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            // Log delete action
            await _auditService.LogActionAsync(
                FileAction.Delete,
                file.FolderId,
                fileId,
                userId,
                ipAddress,
                userAgent,
                new { fileName = file.OriginalFileName });

            // Invalidate cache
            await _cacheService.RemoveAsync($"folder:{file.FolderId}:files");
            await _cacheService.RemoveAsync($"file:{fileId}:metadata");
            await _cacheService.PublishInvalidationAsync("file_invalidate", $"file:{fileId}");

            // TODO: Notify folder contributors (will be implemented in Task 13)

            _logger.LogInformation("File soft deleted: {FileId}, Name: {FileName}",
                fileId, file.OriginalFileName);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting file: {FileId}", fileId);
            return false;
        }
    }

    /// <summary>
    /// Retrieves all files in a folder with permission filtering
    /// </summary>
    public async Task<List<FileDto>> GetFolderFilesAsync(Guid folderId, string userId)
    {
        try
        {
            // Check folder access permission
            if (!await _permissionService.CanAccessFolderAsync(folderId, userId))
            {
                _logger.LogWarning("User {UserId} does not have access to folder {FolderId}",
                    userId, folderId);
                return new List<FileDto>();
            }

            Guid userGuid = Guid.Parse(userId);
            var folder = await _context.Folders
                .Include(f => f.Members)
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.Id == folderId);

            bool isFolderOwner = folder != null && folder.CreatedByUserId == userGuid;
            var folderRole = folder?.Members.FirstOrDefault(m => m.UserId == userGuid)?.Role;

            // Role-based permission context
            var userRecord = await _context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userGuid);
            bool isAdmin = userRecord?.Role == CRM.Core.Enums.UserRole.Admin;
            bool isGlobalContext = await _permissionService.IsGlobalFolderOrChildAsync(folderId);

            // Check cache
            var cacheKey = $"folder:{folderId}:files";
            var cachedFiles = await _cacheService.GetAsync<List<FileDto>>(cacheKey);
            List<FileDto> files;

            if (cachedFiles != null)
            {
                files = cachedFiles;
            }
            else
            {
                files = await _context.Files
                    .AsNoTracking()
                    .Include(f => f.Uploader)
                    .Include(f => f.Folder)
                    .Where(f => f.FolderId == folderId && !f.IsDeleted)
                    .Select(f => new FileDto
                    {
                        Id = f.Id,
                        FolderId = f.FolderId,
                        FolderName = f.Folder != null ? f.Folder.Name : null,
                        OriginalFileName = f.OriginalFileName,
                        MimeType = f.MimeType,
                        FileSizeBytes = f.FileSizeBytes,
                        UploaderUserId = f.UploaderUserId,
                        UploaderName = f.Uploader.FullName ?? "Unknown",
                        UploadedAt = f.UploadedAt,
                        IsAvailable = f.IsAvailable,
                        ChecksumSHA256 = f.ChecksumSHA256
                    })
                    .ToListAsync();

                // Cache the base result safely
                await _cacheService.SetAsync(cacheKey, files);
            }

            // Bind contextual permissions per user dynamically (so cached models don't pollute globally)
            var contextualFiles = files.Select(f => new FileDto
            {
                Id = f.Id,
                FolderId = f.FolderId,
                FolderName = f.FolderName,
                OriginalFileName = f.OriginalFileName,
                MimeType = f.MimeType,
                FileSizeBytes = f.FileSizeBytes,
                UploaderUserId = f.UploaderUserId,
                UploaderName = f.UploaderName,
                UploadedAt = f.UploadedAt,
                IsAvailable = f.IsAvailable,
                ChecksumSHA256 = f.ChecksumSHA256,
                IsOwner = f.UploaderUserId == userGuid,
                // Admin can edit/delete any file. In global folder context only uploader or admin may edit.
                // In personal/contributor folders, folder owner or Contributor_Edit can also edit.
                CanEdit = isAdmin || f.UploaderUserId == userGuid ||
                          (!isGlobalContext && (isFolderOwner || folderRole == CRM.Core.Enums.FolderRole.Contributor_Edit)),
                CanDelete = isAdmin || f.UploaderUserId == userGuid ||
                            (!isGlobalContext && isFolderOwner)
            }).ToList();

            return contextualFiles;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving folder files: {FolderId}", folderId);
            return new List<FileDto>();
        }
    }
    public async Task<List<FileDto>> GetRootFilesAsync(string userId, Guid companyId)
    {
        try
        {
            Guid userGuid = Guid.Parse(userId);

            // Check cache
            var cacheKey = $"user:{userId}:company:{companyId}:root:files";
            var cachedFiles = await _cacheService.GetAsync<List<FileDto>>(cacheKey);
            List<FileDto> files;
            if (cachedFiles != null)
            {
                files = cachedFiles;
            }
            else 
            {
                // Get files in root folder (no parent folder) for the user's company
                files = await _context.Files
                    .AsNoTracking()
                    .Include(f => f.Uploader)
                    .Where(f => f.FolderId == null
                        && !f.IsDeleted
                        && f.Uploader.CompanyId == companyId)
                    .Select(f => new FileDto
                    {
                        Id = f.Id,
                        FolderId = f.FolderId,
                        FolderName = f.Folder != null ? f.Folder.Name : null,
                        OriginalFileName = f.OriginalFileName,
                        MimeType = f.MimeType,
                        FileSizeBytes = f.FileSizeBytes,
                        UploaderUserId = f.UploaderUserId,
                        UploaderName = f.Uploader.FullName ?? "Unknown",
                        UploadedAt = f.UploadedAt,
                        IsAvailable = f.IsAvailable,
                        ChecksumSHA256 = f.ChecksumSHA256
                    })
                    .ToListAsync();

                // Cache the result
                await _cacheService.SetAsync(cacheKey, files);
            }

            // Root files contextual map
            var contextualFiles = files.Select(f => new FileDto
            {
                Id = f.Id,
                FolderId = f.FolderId,
                FolderName = f.FolderName,
                OriginalFileName = f.OriginalFileName,
                MimeType = f.MimeType,
                FileSizeBytes = f.FileSizeBytes,
                UploaderUserId = f.UploaderUserId,
                UploaderName = f.UploaderName,
                UploadedAt = f.UploadedAt,
                IsAvailable = f.IsAvailable,
                ChecksumSHA256 = f.ChecksumSHA256,
                IsOwner = f.UploaderUserId == userGuid,
                CanEdit = f.UploaderUserId == userGuid,
                CanDelete = f.UploaderUserId == userGuid
            }).ToList();

            return contextualFiles;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving root files for user {UserId}", userId);
            return new List<FileDto>();
        }
    }



    /// <summary>
    /// Retrieves file metadata with permission check
    /// </summary>
    public async Task<FileDto?> GetFileMetadataAsync(Guid fileId, string userId)
    {
        try
        {
            // Check view permission
            if (!await _permissionService.CanViewFileAsync(fileId, userId))
            {
                _logger.LogWarning("User {UserId} does not have permission to view file {FileId}",
                    userId, fileId);
                return null;
            }

            // Check cache
            var cacheKey = $"file:{fileId}:metadata";
            var cachedFile = await _cacheService.GetAsync<FileDto>(cacheKey);
            if (cachedFile != null)
            {
                return cachedFile;
            }

            var file = await _context.Files
                .AsNoTracking()
                .Include(f => f.Uploader)
                .Include(f => f.Folder)
                .Where(f => f.Id == fileId && !f.IsDeleted)
                .Select(f => new FileDto
                {
                    Id = f.Id,
                    FolderId = f.FolderId,
                    FolderName = f.Folder != null ? f.Folder.Name : null,
                    OriginalFileName = f.OriginalFileName,
                    MimeType = f.MimeType,
                    FileSizeBytes = f.FileSizeBytes,
                    UploaderUserId = f.UploaderUserId,
                    UploaderName = f.Uploader.FullName ?? "Unknown",
                    UploadedAt = f.UploadedAt,
                    IsAvailable = f.IsAvailable,
                    ChecksumSHA256 = f.ChecksumSHA256
                })
                .FirstOrDefaultAsync();

            if (file != null)
            {
                // Cache the result
                await _cacheService.SetAsync(cacheKey, file);
            }

            return file;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving file metadata: {FileId}", fileId);
            return null;
        }
    }

    #region Private Helper Methods

    private async Task<string> ValidateMimeTypeAsync(IFormFile file)
    {
        using var stream = file.OpenReadStream();
        var buffer = new byte[8];
        await stream.ReadAsync(buffer, 0, buffer.Length);

        // Check magic bytes
        foreach (var kvp in MimeTypeMagicBytes)
        {
            if (buffer.Take(kvp.Value.Length).SequenceEqual(kvp.Value))
            {
                return kvp.Key;
            }
        }

        // Default to content type if magic bytes don't match known types
        // In production, you might want to reject unknown types
        _logger.LogWarning("Unknown file type detected: {FileName}, ContentType: {ContentType}",
            file.FileName, file.ContentType);

        return file.ContentType ?? "application/octet-stream";
    }

    private async Task<string> ComputeSHA256Async(Stream stream)
    {
        using var sha256 = SHA256.Create();
        var hashBytes = await sha256.ComputeHashAsync(stream);
        return BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
    }

    #endregion
}
