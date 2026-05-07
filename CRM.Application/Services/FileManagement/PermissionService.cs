using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Core.Enums;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Services.FileManagement;

/// <summary>
/// Service for enforcing role-based access control and file-level permissions
/// </summary>
public class PermissionService : IPermissionService
{
    private readonly AppDbContext _context;
    private readonly ICacheService _cacheService;
    private readonly ILogger<PermissionService> _logger;

    public PermissionService(
        AppDbContext context,
        ICacheService cacheService,
        ILogger<PermissionService> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Checks if user can access a folder (owner or contributor with any role)
    /// </summary>
    public async Task<bool> CanAccessFolderAsync(Guid folderId, string userId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogWarning("Invalid userId format: {UserId}", userId);
                return false;
            }

            // Check if user is Admin - admins can access all folders
            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userGuid);
            
            if (user == null) return false;

            // Admin can access all folders
            if (user.Role == UserRole.Admin)
            {
                return true;
            }

            // Handle empty GUID - treat as global folder lookup
            if (folderId == Guid.Empty)
            {
                // Find the global folder for this user's company
                var globalFolder = await _context.Folders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.CompanyId == user.CompanyId && f.IsGlobalFolder && !f.IsDeleted);
                
                // All users in the same company can access the global folder
                return globalFolder != null;
            }

            // Check if global folder
            if (await IsGlobalFolderOrChildAsync(folderId))
            {
                // All users in the same company can access
                var folder = await _context.Folders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == folderId);
                
                if (folder == null) return false;
                
                return user.CompanyId == folder.CompanyId;
            }

            // For CMO/CSO, check if the folder belongs to one of their assigned SDRs
            if (user.Role == UserRole.CMO || user.Role == UserRole.CSO)
            {
                var folder = await _context.Folders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == folderId);
                
                if (folder != null)
                {
                    // Check if the folder owner is an SDR assigned to this manager
                    var isAssignedSdr = await _context.ManagerSdrAssignments
                        .AnyAsync(a => a.ManagerUserId == userGuid && 
                                      a.SdrUserId == folder.CreatedByUserId && 
                                      a.CompanyId == user.CompanyId);
                    
                    if (isAssignedSdr)
                    {
                        return true;
                    }
                }
            }

            // Existing logic for regular folders
            var regularFolder = await _context.Folders
                .AsNoTracking()
                .Include(f => f.Members)
                .FirstOrDefaultAsync(f => f.Id == folderId && !f.IsDeleted);

            if (regularFolder == null)
            {
                return false;
            }

            // Check if user is owner
            if (regularFolder.CreatedByUserId == userGuid)
            {
                return true;
            }

            // Check if user is a contributor (any role)
            return regularFolder.Members.Any(m => m.UserId == userGuid);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking folder access for folder: {FolderId}, user: {UserId}", folderId, userId);
            return false;
        }
    }

    /// <summary>
    /// Checks if user can edit folder contents (owner or Contributor_Edit)
    /// </summary>
    public async Task<bool> CanEditFolderAsync(Guid folderId, string userId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogWarning("Invalid userId format: {UserId}", userId);
                return false;
            }

            // Check if user is Admin - admins can edit all folders
            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userGuid);
            
            if (user == null) return false;

            // Admin can edit all folders
            if (user.Role == UserRole.Admin)
            {
                return true;
            }

            // Handle empty GUID - treat as global folder lookup
            if (folderId == Guid.Empty)
            {
                // Find the global folder for this user's company
                var globalFolder = await _context.Folders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.CompanyId == user.CompanyId && f.IsGlobalFolder && !f.IsDeleted);
                
                // All users in the same company can edit the global folder
                return globalFolder != null;
            }

            // Check if global folder
            if (await IsGlobalFolderOrChildAsync(folderId))
            {
                // All users in the same company can edit
                var folder = await _context.Folders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == folderId);
                
                if (folder == null) return false;
                
                return user.CompanyId == folder.CompanyId;
            }

            // For CMO/CSO, check if the folder belongs to one of their assigned SDRs
            if (user.Role == UserRole.CMO || user.Role == UserRole.CSO)
            {
                var folder = await _context.Folders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == folderId);
                
                if (folder != null)
                {
                    // Check if the folder owner is an SDR assigned to this manager
                    var isAssignedSdr = await _context.ManagerSdrAssignments
                        .AnyAsync(a => a.ManagerUserId == userGuid && 
                                      a.SdrUserId == folder.CreatedByUserId && 
                                      a.CompanyId == user.CompanyId);
                    
                    if (isAssignedSdr)
                    {
                        return true;
                    }
                }
            }

            // Existing logic for regular folders
            var regularFolder = await _context.Folders
                .AsNoTracking()
                .Include(f => f.Members)
                .FirstOrDefaultAsync(f => f.Id == folderId && !f.IsDeleted);

            if (regularFolder == null)
            {
                return false;
            }

            // Check if user is owner
            if (regularFolder.CreatedByUserId == userGuid)
            {
                return true;
            }

            // Check if user is Contributor_Edit
            return regularFolder.Members.Any(m => m.UserId == userGuid && m.Role == FolderRole.Contributor_Edit);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking folder edit permission for folder: {FolderId}, user: {UserId}", folderId, userId);
            return false;
        }
    }

    /// <summary>
    /// Checks if user can delete a folder (owner only)
    /// </summary>
    public async Task<bool> CanDeleteFolderAsync(Guid folderId, string userId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogWarning("Invalid userId format: {UserId}", userId);
                return false;
            }

            var folder = await _context.Folders
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.Id == folderId && !f.IsDeleted);

            if (folder == null)
            {
                return false;
            }

            // Cannot delete root global folder
            if (folder.IsGlobalFolder && folder.ParentFolderId == null)
                return false;

            // Check if within global folder hierarchy
            if (await IsGlobalFolderOrChildAsync(folderId))
            {
                // Admins can delete anything
                if (await IsAdminAsync(userId))
                    return true;

                // Regular users can only delete their own content
                return folder.CreatedByUserId == userGuid;
            }

            // Existing logic for regular folders (owner only)
            return folder.CreatedByUserId == userGuid;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking folder delete permission for folder: {FolderId}, user: {UserId}", folderId, userId);
            return false;
        }
    }

    /// <summary>
    /// Checks if user can view a file (folder-level access OR file-level CanView permission)
    /// </summary>
    public async Task<bool> CanViewFileAsync(Guid fileId, string userId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogWarning("Invalid userId format: {UserId}", userId);
                return false;
            }

            var file = await _context.Files
                .AsNoTracking()
                .Include(f => f.Folder)
                    .ThenInclude(folder => folder.Members)
                .Include(f => f.Permissions)
                .FirstOrDefaultAsync(f => f.Id == fileId && !f.IsDeleted);

            if (file == null)
            {
                return false;
            }

            // Uploader always has access to their own files
            if (file.UploaderUserId == userGuid)
            {
                return true;
            }

            // Admin can view all files in their company
            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userGuid);
            
            if (user != null && user.Role == UserRole.Admin)
            {
                // Check if file is in the same company
                if (file.Folder != null && file.Folder.CompanyId == user.CompanyId)
                {
                    return true;
                }
            }

            // CMO/CSO can view files in folders of their assigned SDRs
            if (user != null && (user.Role == UserRole.CMO || user.Role == UserRole.CSO))
            {
                if (file.Folder != null)
                {
                    var isAssignedSdr = await _context.ManagerSdrAssignments
                        .AnyAsync(a => a.ManagerUserId == userGuid && 
                                      a.SdrUserId == file.Folder.CreatedByUserId && 
                                      a.CompanyId == user.CompanyId);
                    
                    if (isAssignedSdr)
                    {
                        return true;
                    }
                }
            }

            // Check file-level permission override first
            var filePermission = file.Permissions.FirstOrDefault(p => p.GrantedToUserId == userGuid);
            
            if (filePermission != null)
            {
                return filePermission.CanView;
            }

            // Fallback to checking overarching folder-level access
            if (file.Folder != null)
            {
                return file.Folder.CreatedByUserId == userGuid ||
                       file.Folder.Members.Any(m => m.UserId == userGuid);
            }

            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking file view permission for file: {FileId}, user: {UserId}", fileId, userId);
            return false;
        }
    }

    /// <summary>
    /// Checks if user can download a file (folder-level access OR file-level CanDownload permission)
    /// </summary>
    public async Task<bool> CanDownloadFileAsync(Guid fileId, string userId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogWarning("Invalid userId format: {UserId}", userId);
                return false;
            }

            var file = await _context.Files
                .AsNoTracking()
                .Include(f => f.Folder)
                    .ThenInclude(folder => folder.Members)
                .Include(f => f.Permissions)
                .FirstOrDefaultAsync(f => f.Id == fileId && !f.IsDeleted);

            if (file == null)
            {
                return false;
            }

            // Uploader always has access to their own files
            if (file.UploaderUserId == userGuid)
            {
                return true;
            }

            // Admin can download all files in their company
            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userGuid);
            
            if (user != null && user.Role == UserRole.Admin)
            {
                // Check if file is in the same company
                if (file.Folder != null && file.Folder.CompanyId == user.CompanyId)
                {
                    return true;
                }
            }

            // CMO/CSO can download files in folders of their assigned SDRs
            if (user != null && (user.Role == UserRole.CMO || user.Role == UserRole.CSO))
            {
                if (file.Folder != null)
                {
                    var isAssignedSdr = await _context.ManagerSdrAssignments
                        .AnyAsync(a => a.ManagerUserId == userGuid && 
                                      a.SdrUserId == file.Folder.CreatedByUserId && 
                                      a.CompanyId == user.CompanyId);
                    
                    if (isAssignedSdr)
                    {
                        return true;
                    }
                }
            }

            // Check file-level permission override first
            var filePermission = file.Permissions.FirstOrDefault(p => p.GrantedToUserId == userGuid);
            
            if (filePermission != null)
            {
                return filePermission.CanDownload;
            }

            // Fallback to checking overarching folder-level access
            if (file.Folder != null)
            {
                return file.Folder.CreatedByUserId == userGuid ||
                       file.Folder.Members.Any(m => m.UserId == userGuid);
            }

            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking file download permission for file: {FileId}, user: {UserId}", fileId, userId);
            return false;
        }
    }

    /// <summary>
    /// Checks if user can edit a file (owner or Contributor_Edit)
    /// </summary>
    public async Task<bool> CanEditFileAsync(Guid fileId, string userId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogWarning("Invalid userId format: {UserId}", userId);
                return false;
            }

            // Admin can edit any file in their company
            if (await IsAdminAsync(userId))
            {
                var file = await _context.Files
                    .AsNoTracking()
                    .Include(f => f.Folder)
                    .FirstOrDefaultAsync(f => f.Id == fileId && !f.IsDeleted);
                
                if (file != null && file.Folder != null)
                {
                    var adminUser = await _context.Users
                        .AsNoTracking()
                        .FirstOrDefaultAsync(u => u.Id == userGuid);
                    
                    if (adminUser != null && adminUser.CompanyId == file.Folder.CompanyId)
                    {
                        return true;
                    }
                }
            }

            var fileEntity = await _context.Files
                .AsNoTracking()
                .Include(f => f.Folder)
                    .ThenInclude(folder => folder.Members)
                .FirstOrDefaultAsync(f => f.Id == fileId && !f.IsDeleted);

            if (fileEntity == null)
            {
                return false;
            }

            // Uploader always has edit access
            if (fileEntity.UploaderUserId == userGuid)
            {
                return true;
            }

            if (fileEntity.Folder != null)
            {
                // Check if user is folder owner
                if (fileEntity.Folder.CreatedByUserId == userGuid)
                {
                    return true;
                }

                // Check if user is Contributor_Edit
                return fileEntity.Folder.Members.Any(m => m.UserId == userGuid && m.Role == FolderRole.Contributor_Edit);
            }

            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking file edit permission for file: {FileId}, user: {UserId}", fileId, userId);
            return false;
        }
    }

    /// <summary>
    /// Gets the user's role in a folder (null if not a member)
    /// </summary>
    public async Task<FolderRole?> GetUserFolderRoleAsync(Guid folderId, string userId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogWarning("Invalid userId format: {UserId}", userId);
                return null;
            }

            var folder = await _context.Folders
                .AsNoTracking()
                .Include(f => f.Members)
                .FirstOrDefaultAsync(f => f.Id == folderId && !f.IsDeleted);

            if (folder == null)
            {
                return null;
            }

            // If user is owner, they have full control (not a specific role)
            if (folder.CreatedByUserId == userGuid)
            {
                return null; // Owner doesn't have a FolderRole, they have full control
            }

            // Get user's role as contributor
            var member = folder.Members.FirstOrDefault(m => m.UserId == userGuid);
            return member?.Role;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user folder role for folder: {FolderId}, user: {UserId}", folderId, userId);
            return null;
        }
    }

    /// <summary>
    /// Grants file-level permissions to a user
    /// </summary>
    public async Task<bool> GrantFilePermissionAsync(
        Guid fileId,
        string grantedToUserId,
        bool canView,
        bool canDownload,
        string grantedByUserId)
    {
        try
        {
            if (!Guid.TryParse(grantedToUserId, out var grantedToGuid) ||
                !Guid.TryParse(grantedByUserId, out var grantedByGuid))
            {
                _logger.LogWarning("Invalid userId format");
                return false;
            }

            // Check if permission already exists
            var existingPermission = await _context.FilePermissions
                .FirstOrDefaultAsync(p => p.FileId == fileId && p.GrantedToUserId == grantedToGuid);

            if (existingPermission != null)
            {
                // Update existing permission
                existingPermission.CanView = canView;
                existingPermission.CanDownload = canDownload;
                existingPermission.GrantedByUserId = grantedByGuid;
                existingPermission.GrantedAt = DateTime.UtcNow;
            }
            else
            {
                // Create new permission
                var permission = new FilePermission
                {
                    FileId = fileId,
                    GrantedToUserId = grantedToGuid,
                    CanView = canView,
                    CanDownload = canDownload,
                    GrantedByUserId = grantedByGuid,
                    GrantedAt = DateTime.UtcNow
                };

                _context.FilePermissions.Add(permission);
            }

            await _context.SaveChangesAsync();

            // Invalidate permission cache
            await _cacheService.RemoveAsync($"file:{fileId}:permissions");

            _logger.LogInformation(
                "File permission granted: FileId={FileId}, GrantedTo={GrantedToUserId}, CanView={CanView}, CanDownload={CanDownload}",
                fileId, grantedToUserId, canView, canDownload);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error granting file permission for file: {FileId}", fileId);
            return false;
        }
    }

    /// <summary>
    /// Revokes file-level permissions from a user
    /// </summary>
    public async Task<bool> RevokeFilePermissionAsync(Guid fileId, string userId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogWarning("Invalid userId format: {UserId}", userId);
                return false;
            }

            var permission = await _context.FilePermissions
                .FirstOrDefaultAsync(p => p.FileId == fileId && p.GrantedToUserId == userGuid);

            if (permission == null)
            {
                _logger.LogWarning("File permission not found for file: {FileId}, user: {UserId}", fileId, userId);
                return false;
            }

            _context.FilePermissions.Remove(permission);
            await _context.SaveChangesAsync();

            // Invalidate permission cache
            await _cacheService.RemoveAsync($"file:{fileId}:permissions");

            _logger.LogInformation("File permission revoked: FileId={FileId}, UserId={UserId}", fileId, userId);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error revoking file permission for file: {FileId}, user: {UserId}", fileId, userId);
            return false;
        }
    }

    /// <summary>
    /// Checks if a folder is a global folder or within a global folder hierarchy
    /// </summary>
    public async Task<bool> IsGlobalFolderOrChildAsync(Guid folderId)
    {
        try
        {
            var cacheKey = $"folder:{folderId}:is_global";
            var cached = await _cacheService.GetAsync<bool?>(cacheKey);
            if (cached.HasValue)
                return cached.Value;

            var folder = await _context.Folders
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.Id == folderId);

            if (folder == null)
                return false;

            // Check if this folder is global
            if (folder.IsGlobalFolder)
            {
                await _cacheService.SetAsync(cacheKey, true);
                return true;
            }

            // Traverse up the hierarchy to check if any parent is global
            var currentParentId = folder.ParentFolderId;
            while (currentParentId.HasValue)
            {
                var parent = await _context.Folders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == currentParentId.Value);

                if (parent == null)
                    break;

                if (parent.IsGlobalFolder)
                {
                    await _cacheService.SetAsync(cacheKey, true);
                    return true;
                }

                currentParentId = parent.ParentFolderId;
            }

            await _cacheService.SetAsync(cacheKey, false);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking if folder is global: {FolderId}", folderId);
            return false;
        }
    }

    /// <summary>
    /// Checks if user is an admin
    /// </summary>
    public async Task<bool> IsAdminAsync(string userId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
                return false;

            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userGuid);

            return user != null && user.Role == UserRole.Admin;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking if user is admin: {UserId}", userId);
            return false;
        }
    }

    /// <summary>
    /// Checks if user is a manager (CMO or CSO)
    /// </summary>
    public async Task<bool> IsManagerAsync(string userId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
                return false;

            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userGuid);

            return user != null && (user.Role == UserRole.CMO || user.Role == UserRole.CSO);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking if user is manager: {UserId}", userId);
            return false;
        }
    }
}