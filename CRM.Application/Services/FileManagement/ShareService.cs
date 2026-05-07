using CRM.Application.Services.FileManagement.DTOs;
using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Core.Enums;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Services.FileManagement;

public class ShareService : IShareService
{
    private readonly AppDbContext _context;
    private readonly IPermissionService _permissionService;
    private readonly IAuditService _auditService;
    private readonly ICacheService _cacheService;
    private readonly INotificationService _notificationService;
    private readonly ITokenService _tokenService;
    private readonly IEmailService _emailService;
    private readonly Microsoft.Extensions.Configuration.IConfiguration _configuration;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<ShareService> _logger;

    public ShareService(
        AppDbContext context,
        IPermissionService permissionService,
        IAuditService auditService,
        ICacheService cacheService,
        INotificationService notificationService,
        ITokenService tokenService,
        IEmailService emailService,
        Microsoft.Extensions.Configuration.IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor,
        ILogger<ShareService> logger)
    {
        _context = context;
        _permissionService = permissionService;
        _auditService = auditService;
        _cacheService = cacheService;
        _notificationService = notificationService;
        _tokenService = tokenService;
        _emailService = emailService;
        _configuration = configuration;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    private string GetRequestIp()
        => _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";

    private string GetRequestUserAgent()
        => _httpContextAccessor.HttpContext?.Request.Headers["User-Agent"].ToString() ?? "Unknown";

    public async Task<bool> ShareFileAsync(ShareFileRequest request, string sharedByUserId)
    {
        try
        {
            // Verify the file exists and user has permission to share it
            var file = await _context.Files
                .Include(f => f.Folder)
                .FirstOrDefaultAsync(f => f.Id == request.FileId && !f.IsDeleted);

            if (file == null)
            {
                _logger.LogWarning("File {FileId} not found or deleted", request.FileId);
                return false;
            }

            // Check if user can share the file (must have access to folder)
            // For root files (FolderId == null), check if user is the uploader
            bool canShare;
            if (file.FolderId.HasValue)
            {
                // Allowing any member with access to share (viewers and editors)
                canShare = await _permissionService.CanAccessFolderAsync(file.FolderId.Value, sharedByUserId);
            }
            else
            {
                // Root file - only uploader can share
                canShare = file.UploaderUserId.ToString() == sharedByUserId;
            }
            
            if (!canShare)
            {
                _logger.LogWarning("User {UserId} does not have permission to share file {FileId}", 
                    sharedByUserId, request.FileId);
                return false;
            }

            // Calculate expiration
            DateTime? expiresAt = null;
            if (!request.NoExpiry && request.ExpirationDays > 0)
            {
                expiresAt = DateTime.UtcNow.AddDays(request.ExpirationDays);
            }

            // Create FileShare and FilePermission records for each recipient
            foreach (var recipient in request.Recipients)
            {
                // Check if share already exists
                var existingShare = await _context.FileShares
                    .FirstOrDefaultAsync(fs => fs.FileId == request.FileId && 
                                              fs.SharedToUserId == Guid.Parse(recipient.UserId));

                if (existingShare != null)
                {
                    _logger.LogInformation("Share already exists for file {FileId} to user {UserId}", 
                        request.FileId, recipient.UserId);
                    continue;
                }

                // Create FileShare record
                var fileShare = new Core.Models.FileShareEntity
                {
                    Id = Guid.NewGuid(),
                    FileId = request.FileId,
                    SharedByUserId = Guid.Parse(sharedByUserId),
                    SharedToUserId = Guid.Parse(recipient.UserId),
                    SharedAt = DateTime.UtcNow,
                    Message = request.Message,
                    ExpiresAt = expiresAt,
                    NoExpiry = request.NoExpiry,
                    IsViewed = false
                };

                _context.FileShares.Add(fileShare);

                // Create or update FilePermission record
                // Simplified permissions: always grant both view and download
                await _permissionService.GrantFilePermissionAsync(
                    request.FileId,
                    recipient.UserId,
                    true,  // CanView - always true
                    true,  // CanDownload - always true
                    sharedByUserId);

                // Log the share action
                await _auditService.LogActionAsync(
                    FileAction.Share,
                    file.FolderId,
                    request.FileId,
                    sharedByUserId,
                    GetRequestIp(),
                    GetRequestUserAgent(),
                    new
                    {
                        SharedToUserId = recipient.UserId,
                        CanView = true,
                        CanDownload = true,
                        Message = request.Message,
                        NoExpiry = request.NoExpiry,
                        ExpiresAt = expiresAt
                    });
            }

            await _context.SaveChangesAsync();

            // Send notifications to all recipients
            var recipientUserIds = request.Recipients.Select(r => r.UserId).ToList();
            await _notificationService.NotifyFileSharedAsync(
                request.FileId,
                sharedByUserId,
                recipientUserIds,
                request.Message);

            // Invalidate cache for all recipients
            foreach (var recipient in request.Recipients)
            {
                await _cacheService.RemoveAsync($"user:{recipient.UserId}:shared");
                await _cacheService.PublishInvalidationAsync("share_invalidate", $"user:{recipient.UserId}:shared");
            }

            _logger.LogInformation("File {FileId} shared by user {UserId} with {Count} recipients", 
                request.FileId, sharedByUserId, request.Recipients.Count);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sharing file {FileId}", request.FileId);
            return false;
        }
    }

    public async Task<List<FileShareDto>> GetSharedWithMeAsync(string userId, Guid companyId)
    {
        try
        {
            // Check cache first
            var cacheKey = $"user:{userId}:shared";
            var cached = await _cacheService.GetAsync<List<FileShareDto>>(cacheKey);
            if (cached != null)
            {
                return cached;
            }

            var now = DateTime.UtcNow;

            // Query database - filter expired shares at query time
            var shares = await _context.FileShares
                .Include(fs => fs.File)
                    .ThenInclude(f => f.Folder)
                .Include(fs => fs.File)
                    .ThenInclude(f => f.Uploader)
                .Include(fs => fs.SharedBy)
                .Include(fs => fs.SharedTo)
                .Where(fs => fs.SharedToUserId == Guid.Parse(userId) && 
                            !fs.File.IsDeleted &&
                            // Filter expired shares
                            (fs.NoExpiry || fs.ExpiresAt == null || fs.ExpiresAt > now) &&
                            // Handle both folder files and root files
                            (fs.File.Folder != null ? fs.File.Folder.CompanyId == companyId : fs.File.Uploader.CompanyId == companyId))
                .Select(fs => new FileShareDto
                {
                    ShareId = fs.Id,
                    FileId = fs.FileId,
                    FileName = fs.File.OriginalFileName,
                    MimeType = fs.File.MimeType,
                    FileSizeBytes = fs.File.FileSizeBytes,
                    SharedByUserId = fs.SharedByUserId.ToString(),
                    SharedByUserName = fs.SharedBy.FullName ?? "Unknown",
                    SharedToUserId = fs.SharedToUserId.ToString(),
                    SharedToUserName = fs.SharedTo.FullName ?? "Unknown",
                    SharedAt = fs.SharedAt,
                    Message = fs.Message,
                    ExpiresAt = fs.ExpiresAt,
                    NoExpiry = fs.NoExpiry,
                    IsViewed = fs.IsViewed,
                    CanView = fs.File.Permissions
                        .Where(p => p.GrantedToUserId == Guid.Parse(userId))
                        .Select(p => p.CanView)
                        .FirstOrDefault(),
                    CanDownload = fs.File.Permissions
                        .Where(p => p.GrantedToUserId == Guid.Parse(userId))
                        .Select(p => p.CanDownload)
                        .FirstOrDefault()
                })
                .OrderByDescending(fs => fs.SharedAt)
                .ToListAsync();

            // Generate download tokens for each file
            var userGuid = Guid.Parse(userId);
            foreach (var share in shares)
            {
                if (share.CanDownload)
                {
                    var expiry = DateTime.UtcNow.AddMinutes(15);
                    share.DownloadToken = _tokenService.GenerateDownloadToken(share.FileId, userGuid, expiry);
                }
            }

            // Cache the results
            await _cacheService.SetAsync(cacheKey, shares, TimeSpan.FromMinutes(5));

            return shares;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting shared files for user {UserId}", userId);
            return new List<FileShareDto>();
        }
    }

    public async Task<List<FileShareDto>> GetFileSharesAsync(Guid fileId, string userId)
    {
        try
        {
            // Verify user has permission to view file shares
            var file = await _context.Files
                .Include(f => f.Folder)
                .FirstOrDefaultAsync(f => f.Id == fileId && !f.IsDeleted);

            if (file == null)
            {
                _logger.LogWarning("File {FileId} not found or deleted", fileId);
                return new List<FileShareDto>();
            }

            // Check if user can access the folder
            // For root files (FolderId == null), check if user is in the same company
            bool canAccess;
            if (file.FolderId.HasValue)
            {
                canAccess = await _permissionService.CanAccessFolderAsync(file.FolderId.Value, userId);
            }
            else
            {
                // Root file - check if user is in the same company as uploader
                var uploader = await _context.Users.FindAsync(file.UploaderUserId);
                var currentUser = await _context.Users.FindAsync(userId);
                canAccess = uploader != null && currentUser != null && uploader.CompanyId == currentUser.CompanyId;
            }
            
            if (!canAccess)
            {
                _logger.LogWarning("User {UserId} does not have permission to view shares for file {FileId}", 
                    userId, fileId);
                return new List<FileShareDto>();
            }

            // Query file shares
            var shares = await _context.FileShares
                .Include(fs => fs.File)
                .Include(fs => fs.SharedBy)
                .Include(fs => fs.SharedTo)
                .Where(fs => fs.FileId == fileId)
                .Select(fs => new FileShareDto
                {
                    ShareId = fs.Id,
                    FileId = fs.FileId,
                    FileName = fs.File.OriginalFileName,
                    MimeType = fs.File.MimeType,
                    FileSizeBytes = fs.File.FileSizeBytes,
                    SharedByUserId = fs.SharedByUserId.ToString(),
                    SharedByUserName = fs.SharedBy.FullName ?? "Unknown",
                    SharedToUserId = fs.SharedToUserId.ToString(),
                    SharedToUserName = fs.SharedTo.FullName ?? "Unknown",
                    SharedAt = fs.SharedAt,
                    Message = fs.Message,
                    CanView = fs.File.Permissions
                        .Where(p => p.GrantedToUserId == fs.SharedToUserId)
                        .Select(p => p.CanView)
                        .FirstOrDefault(),
                    CanDownload = fs.File.Permissions
                        .Where(p => p.GrantedToUserId == fs.SharedToUserId)
                        .Select(p => p.CanDownload)
                        .FirstOrDefault()
                })
                .OrderByDescending(fs => fs.SharedAt)
                .ToListAsync();

            return shares;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting shares for file {FileId}", fileId);
            return new List<FileShareDto>();
        }
    }

    public async Task<bool> RevokeShareAsync(Guid shareId, string userId)
    {
        try
        {
            // Find the share
            var share = await _context.FileShares
                .Include(fs => fs.File)
                    .ThenInclude(f => f.Folder)
                .FirstOrDefaultAsync(fs => fs.Id == shareId);

            if (share == null)
            {
                _logger.LogWarning("Share {ShareId} not found", shareId);
                return false;
            }

            // Verify user has permission to revoke (must be the one who shared or folder owner)
            if (!Guid.TryParse(userId, out var revokerGuid))
            {
                _logger.LogWarning("Invalid userId format in RevokeShareAsync: {UserId}", userId);
                return false;
            }
            var isSharer = share.SharedByUserId == revokerGuid;
            // Folder may be null for root-level files; only check folder ownership when folder exists
            var isOwner = share.File.Folder != null && share.File.Folder.CreatedByUserId == revokerGuid;

            if (!isSharer && !isOwner)
            {
                _logger.LogWarning("User {UserId} does not have permission to revoke share {ShareId}", 
                    userId, shareId);
                return false;
            }

            // Delete FilePermission record
            var permission = await _context.FilePermissions
                .FirstOrDefaultAsync(fp => fp.FileId == share.FileId && 
                                          fp.GrantedToUserId == share.SharedToUserId);

            if (permission != null)
            {
                _context.FilePermissions.Remove(permission);
            }

            // Delete FileShare record
            _context.FileShares.Remove(share);

            // Log the revoke action
            await _auditService.LogActionAsync(
                FileAction.RevokeShare,
                share.File.FolderId,
                share.FileId,
                userId,
                GetRequestIp(),
                GetRequestUserAgent(),
                new
                {
                    SharedToUserId = share.SharedToUserId.ToString(),
                    RevokedByUserId = userId
                });

            await _context.SaveChangesAsync();

            // Invalidate cache
            await _cacheService.RemoveAsync($"user:{share.SharedToUserId}:shared");
            await _cacheService.PublishInvalidationAsync("share_invalidate", $"user:{share.SharedToUserId}:shared");

            _logger.LogInformation("Share {ShareId} revoked by user {UserId}", shareId, userId);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error revoking share {ShareId}", shareId);
            return false;
        }
    }
    public async Task<List<ExternalShareDto>> ShareExternalAsync(ExternalShareRequest request, string sharedByUserId)
    {
        try
        {
            if (!Guid.TryParse(sharedByUserId, out var userGuid))
                return new List<ExternalShareDto>();

            DateTime? expirationDate = null;
            if (!request.NoExpiry)
            {
                expirationDate = request.ExpirationDays > 0 
                    ? DateTime.UtcNow.AddDays(request.ExpirationDays) 
                    : request.CustomExpirationDate ?? DateTime.UtcNow.AddDays(7); // default 7 days
            }

            bool canShare = false;
            
            if (request.EntityType == Core.Models.ExternalShareType.Folder)
            {
                // Can user share context folder? 
                // Any member can share
                canShare = await _permissionService.CanAccessFolderAsync(request.EntityId, sharedByUserId);
            }
            else
            {
                // File sharing
                var file = await _context.Files.FirstOrDefaultAsync(f => f.Id == request.EntityId && !f.IsDeleted);
                if (file != null)
                {
                    if (file.FolderId.HasValue)
                        canShare = await _permissionService.CanAccessFolderAsync(file.FolderId.Value, sharedByUserId);
                    else
                    {
                        var uploader = await _context.Users.FindAsync(file.UploaderUserId);
                        var currentUser = await _context.Users.FindAsync(userGuid);
                        canShare = (file.UploaderUserId == userGuid) || (uploader != null && currentUser != null && uploader.CompanyId == currentUser.CompanyId);
                    }
                }
            }

            if (!canShare)
            {
                _logger.LogWarning("User {UserId} does not have permission to external share {EntityType} {EntityId}", sharedByUserId, request.EntityType, request.EntityId);
                return new List<ExternalShareDto>();
            }

            var generatedShares = new List<ExternalShareDto>();
            var sharedByUser = await _context.Users.FindAsync(userGuid);

            foreach (var email in request.Emails)
            {
                var cleanEmail = email.Trim().ToLowerInvariant();
                if (string.IsNullOrEmpty(cleanEmail)) continue;

                var share = new Core.Models.ExternalShareEntity
                {
                    Id = Guid.NewGuid(),
                    Token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"), // Make it securely long
                    EntityType = request.EntityType,
                    EntityId = request.EntityId,
                    RecipientEmail = cleanEmail,
                    CanView = request.CanView,
                    CanEdit = request.CanEdit,
                    ExpiresAt = expirationDate ?? DateTime.UtcNow.AddYears(100), // Far future if no expiry
                    NoExpiry = request.NoExpiry,
                    SharedByUserId = userGuid,
                    CreatedAt = DateTime.UtcNow
                };

                _context.ExternalShares.Add(share);

                generatedShares.Add(new ExternalShareDto
                {
                    Token = share.Token,
                    EntityType = share.EntityType,
                    EntityId = share.EntityId,
                    RecipientEmail = share.RecipientEmail,
                    ExpiresAt = share.ExpiresAt,
                    SharedByUserName = sharedByUser?.FullName ?? "Unknown"
                });
            }

            await _context.SaveChangesAsync();

            // Send Email Notifications
            var baseUrl = _configuration["ApplicationSettings:BaseUrl"]?.TrimEnd('/') ?? "http://localhost:5047/crm";
            
            // Get folder name or file name for the email subject/body
            string entityName = "Shared Item";
            if (request.EntityType == Core.Models.ExternalShareType.Folder)
            {
                var folder = await _context.Folders.FindAsync(request.EntityId);
                entityName = folder?.Name ?? "Folder";
            }
            else
            {
                var file = await _context.Files.FindAsync(request.EntityId);
                entityName = file?.OriginalFileName ?? "File";
            }

            foreach (var share in generatedShares)
            {
                try
                {
                    // The link points to the interactive preview page
                    var shareLink = $"{baseUrl}/api/public/shares/{share.Token}/preview";
                    
                    await _emailService.SendFileShareEmailAsync(
                        share.RecipientEmail,
                        share.SharedByUserName,
                        entityName,
                        shareLink,
                        share.ExpiresAt,
                        userGuid,
                        sharedByUser?.CompanyId
                    );
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to send share email to {Email}", share.RecipientEmail);
                }
            }


            // Log the action
            await _auditService.LogActionAsync(
                FileAction.Share,
                request.EntityType == Core.Models.ExternalShareType.Folder ? request.EntityId : null,
                request.EntityType == Core.Models.ExternalShareType.File ? request.EntityId : null,
                sharedByUserId,
                GetRequestIp(),
                GetRequestUserAgent(),
                new { externalShares = request.Emails.Count, expirationDate, noExpiry = request.NoExpiry }
            );

            return generatedShares;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating external shares");
            return new List<ExternalShareDto>();
        }
    }

    public async Task<ExternalShareDto> GenerateLinkShareAsync(Guid fileId, int expirationDays, string sharedByUserId)
    {
        try
        {
            if (!Guid.TryParse(sharedByUserId, out var userGuid))
            {
                _logger.LogWarning("Invalid user ID format: {UserId}", sharedByUserId);
                throw new ArgumentException("Invalid user ID format", nameof(sharedByUserId));
            }

            // Validate file exists
            var file = await _context.Files
                .FirstOrDefaultAsync(f => f.Id == fileId && !f.IsDeleted);
            
            if (file == null)
            {
                _logger.LogWarning("File {FileId} not found", fileId);
                throw new FileNotFoundException($"File {fileId} not found");
            }
            
            // Validate user has permission to share
            bool canShare;
            if (file.FolderId.HasValue)
            {
                canShare = await _permissionService.CanAccessFolderAsync(file.FolderId.Value, sharedByUserId);
            }
            else
            {
                // Root file - check if user is uploader or in same company
                var uploader = await _context.Users.FindAsync(file.UploaderUserId);
                var currentUser = await _context.Users.FindAsync(userGuid);
                canShare = (file.UploaderUserId == userGuid) || 
                          (uploader != null && currentUser != null && uploader.CompanyId == currentUser.CompanyId);
            }
            
            if (!canShare)
            {
                _logger.LogWarning(
                    "User {UserId} lacks permission to share file {FileId}", 
                    sharedByUserId, fileId);
                throw new UnauthorizedAccessException(
                    "You don't have permission to share this file");
            }
            
            // Validate expiration days (0 means no expiry)
            bool noExpiry = expirationDays == 0;
            if (!noExpiry && (expirationDays < 1 || expirationDays > 365))
            {
                throw new ArgumentException(
                    "Expiration must be between 1 and 365 days, or 0 for no limit", 
                    nameof(expirationDays));
            }
            
            // Calculate expiration timestamp
            var createdAt = DateTime.UtcNow;
            var expiresAt = noExpiry ? createdAt.AddYears(100) : createdAt.AddDays(expirationDays);

            // Generate unique token and insert — retry on the rare duplicate-key race condition
            Core.Models.ExternalShareEntity share;
            int attempts = 0;
            while (true)
            {
                attempts++;
                if (attempts > 10)
                {
                    _logger.LogError("Failed to insert unique share token after 10 attempts");
                    throw new InvalidOperationException("Unable to generate unique share link");
                }

                var token = GenerateSecureToken();

                share = new Core.Models.ExternalShareEntity
                {
                    Id = Guid.NewGuid(),
                    Token = token,
                    EntityType = Core.Models.ExternalShareType.File,
                    EntityId = fileId,
                    RecipientEmail = "anonymous",
                    CanView = true,
                    CanEdit = false,
                    ExpiresAt = expiresAt,
                    NoExpiry = noExpiry,
                    SharedByUserId = userGuid,
                    CreatedAt = createdAt
                };

                _context.ExternalShares.Add(share);
                try
                {
                    await _context.SaveChangesAsync();
                    break; // success
                }
                catch (Microsoft.EntityFrameworkCore.DbUpdateException ex)
                    when (ex.InnerException?.Message.Contains("unique", StringComparison.OrdinalIgnoreCase) == true
                       || ex.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true)
                {
                    _context.ExternalShares.Remove(share);
                    _logger.LogWarning("Token collision detected on attempt {Attempt}, retrying", attempts);
                }
            }
            
            // Log audit trail
            await _auditService.LogActionAsync(
                FileAction.Share,
                file.FolderId,
                fileId,
                sharedByUserId,
                GetRequestIp(),
                GetRequestUserAgent(),
                new { expirationDays, token = share.Token, linkShare = true, noExpiry });
            
            // Get shared by user name
            var sharedByUser = await _context.Users.FindAsync(userGuid);
            
            return new ExternalShareDto
            {
                Token = share.Token,
                EntityType = share.EntityType,
                EntityId = share.EntityId,
                RecipientEmail = share.RecipientEmail,
                ExpiresAt = share.ExpiresAt,
                SharedByUserName = sharedByUser?.FullName ?? "Unknown"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, 
                "Error generating link share for file {FileId}", fileId);
            throw;
        }
    }

    private string GenerateSecureToken()
    {
        // Generate a secure random token (64 characters)
        return Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
    }

    public async Task<LinkAccessResult> ValidateLinkAccessAsync(string token)
    {
        try
        {
            var share = await _context.ExternalShares
                .Include(s => s.SharedBy)
                .FirstOrDefaultAsync(s => s.Token == token);
            
            if (share == null)
            {
                return new LinkAccessResult
                {
                    IsValid = false,
                    ErrorMessage = "This link is invalid or has been removed"
                };
            }
            
            // Skip expiry check if NoExpiry is true
            if (!share.NoExpiry && share.ExpiresAt < DateTime.UtcNow)
            {
                return new LinkAccessResult
                {
                    IsValid = false,
                    IsExpired = true,
                    ExpiresAt = share.ExpiresAt,
                    ErrorMessage = $"This link expired on {share.ExpiresAt:MMM dd, yyyy}"
                };
            }
            
            // Get file information
            var file = await _context.Files
                .FirstOrDefaultAsync(f => f.Id == share.EntityId && !f.IsDeleted);
            
            if (file == null)
            {
                return new LinkAccessResult
                {
                    IsValid = false,
                    ErrorMessage = "The shared file is no longer available"
                };
            }
            
            return new LinkAccessResult
            {
                IsValid = true,
                IsExpired = false,
                FileId = file.Id,
                FileName = file.OriginalFileName,
                MimeType = file.MimeType,
                SharedByName = share.SharedBy?.FullName ?? "Unknown",
                ExpiresAt = share.ExpiresAt
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating link access for token {Token}", token);
            return new LinkAccessResult
            {
                IsValid = false,
                ErrorMessage = "An error occurred while validating the link"
            };
        }
    }

    public async Task<int> GetUnviewedSharedCountAsync(string userId)
    {
        try
        {
            var now = DateTime.UtcNow;
            return await _context.FileShares
                .Where(s => s.SharedToUserId == Guid.Parse(userId)
                         && !s.IsViewed
                         && !s.File.IsDeleted
                         && (s.NoExpiry || s.ExpiresAt == null || s.ExpiresAt > now))
                .CountAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting unviewed share count for user {UserId}", userId);
            return 0;
        }
    }

    public async Task MarkShareViewedAsync(Guid shareId, string userId)
    {
        try
        {
            var share = await _context.FileShares
                .FirstOrDefaultAsync(s => s.Id == shareId && s.SharedToUserId == Guid.Parse(userId));
            
            if (share != null && !share.IsViewed)
            {
                share.IsViewed = true;
                share.ViewedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                
                // Invalidate cache
                await _cacheService.RemoveAsync($"user:{userId}:shared");
                await _cacheService.PublishInvalidationAsync("share_invalidate", $"user:{userId}:shared");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking share {ShareId} as viewed", shareId);
        }
    }

    public async Task MarkAllSharesViewedAsync(string userId)
    {
        try
        {
            var now = DateTime.UtcNow;
            var unviewed = await _context.FileShares
                .Where(s => s.SharedToUserId == Guid.Parse(userId)
                         && !s.IsViewed
                         && !s.File.IsDeleted
                         && (s.NoExpiry || s.ExpiresAt == null || s.ExpiresAt > now))
                .ToListAsync();

            foreach (var share in unviewed)
            {
                share.IsViewed = true;
                share.ViewedAt = now;
            }

            if (unviewed.Any())
            {
                await _context.SaveChangesAsync();
                
                // Invalidate cache
                await _cacheService.RemoveAsync($"user:{userId}:shared");
                await _cacheService.PublishInvalidationAsync("share_invalidate", $"user:{userId}:shared");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking all shares as viewed for user {UserId}", userId);
        }
    }

}
