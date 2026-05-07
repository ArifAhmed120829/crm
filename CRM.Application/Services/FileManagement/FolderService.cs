using CRM.Application.Services.FileManagement.DTOs;
using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Core.Enums;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Services.FileManagement;

/// <summary>
/// Service for managing hierarchical folder structure, ownership, and contributor membership
/// </summary>
public class FolderService : IFolderService
{
    private readonly AppDbContext _context;
    private readonly IPermissionService _permissionService;
    private readonly IAuditService _auditService;
    private readonly ICacheService _cacheService;
    private readonly INotificationService _notificationService;
    private readonly ILogger<FolderService> _logger;

    private const int MaxFolderDepth = 5;

    public FolderService(
        AppDbContext context,
        IPermissionService permissionService,
        IAuditService auditService,
        ICacheService cacheService,
        INotificationService notificationService,
        ILogger<FolderService> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _permissionService = permissionService ?? throw new ArgumentNullException(nameof(permissionService));
        _auditService = auditService ?? throw new ArgumentNullException(nameof(auditService));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Creates a new folder with depth validation
    /// </summary>
    public async Task<FolderDto> CreateFolderAsync(CreateFolderRequest request, string userId, Guid companyId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                throw new ArgumentException("Invalid userId format", nameof(userId));
            }

            // Enforce role-based folder creation rules
            var userRecord = await _context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userGuid);

            if (userRecord == null)
                throw new ArgumentException("User not found");

            bool isAdmin = userRecord.Role == CRM.Core.Enums.UserRole.Admin;
            bool isManager = userRecord.Role == CRM.Core.Enums.UserRole.CMO || userRecord.Role == CRM.Core.Enums.UserRole.CSO;
            bool isSDR = userRecord.Role == CRM.Core.Enums.UserRole.SDR;

            // SDR cannot create any folders
            if (isSDR)
                throw new InvalidOperationException("You don't have permission to create folders");

            // Check if parent is global folder or within global hierarchy
            bool isWithinGlobalHierarchy = false;
            if (request.ParentFolderId.HasValue)
            {
                isWithinGlobalHierarchy = await _permissionService.IsGlobalFolderOrChildAsync(request.ParentFolderId.Value);

                if (isWithinGlobalHierarchy)
                {
                    // Only Admin and Manager can create sub-folders inside the Global Folder
                    if (!isAdmin && !isManager)
                        throw new InvalidOperationException("Only Admins and Managers can create folders in the shared space");
                }
                else
                {
                    // For regular folders, check edit permission
                    if (!await _permissionService.CanEditFolderAsync(request.ParentFolderId.Value, userId))
                    {
                        throw new UnauthorizedAccessException("Not authorized to create subfolder");
                    }
                }
            }

            // Validate folder depth
            if (!await ValidateFolderDepthAsync(request.ParentFolderId))
            {
                throw new InvalidOperationException($"Maximum folder depth of {MaxFolderDepth} levels exceeded");
            }

            // Create encryption key reference
            var encryptionKey = new EncryptionKey
            {
                KeyReference = $"folder-key-{Guid.NewGuid()}",
                WrappedDEK = string.Empty, // Will be set when first file is uploaded
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };

            _context.EncryptionKeys.Add(encryptionKey);
            await _context.SaveChangesAsync();

            // Create folder
            var folder = new Folder
            {
                Name = request.Name,
                CreatedByUserId = userGuid,
                ParentFolderId = request.ParentFolderId,
                CreatedAt = DateTime.UtcNow,
                IsDeleted = false,
                CompanyId = companyId,
                EncryptionKeyId = encryptionKey.Id,
                IsGlobalFolder = false // Subfolders are never marked as global
            };

            _context.Folders.Add(folder);
            await _context.SaveChangesAsync();

            // Invalidate cache
            if (isWithinGlobalHierarchy)
            {
                // Invalidate for all company users
                await _cacheService.RemoveByPatternAsync($"company:{companyId}:folder:*");
            }
            else
            {
                // Existing cache invalidation
                await _cacheService.RemoveByPatternAsync($"folder:*");
            }
            
            await _cacheService.PublishInvalidationAsync("folder_invalidate", $"user:{userId}");

            _logger.LogInformation("Folder created: {FolderId}, Name: {Name}, Owner: {UserId}, IsGlobal: {IsGlobal}", 
                folder.Id, folder.Name, userId, isWithinGlobalHierarchy);

            return await MapToFolderDto(folder, userGuid);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating folder: {Name}", request.Name);
            throw;
        }
    }

    /// <summary>
    /// Retrieves a folder by ID with permission check
    /// </summary>
    public async Task<FolderDto?> GetFolderAsync(Guid folderId, string userId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogWarning("Invalid userId format: {UserId}", userId);
                return null;
            }

            // Check cache first
            var cacheKey = $"folder:{folderId}:metadata";
            var cachedFolder = await _cacheService.GetAsync<FolderDto>(cacheKey);
            if (cachedFolder != null)
            {
                // Still need to verify permission
                if (await _permissionService.CanAccessFolderAsync(folderId, userId))
                {
                    return cachedFolder;
                }
                return null;
            }

            // Check permission
            if (!await _permissionService.CanAccessFolderAsync(folderId, userId))
            {
                _logger.LogWarning("User {UserId} does not have access to folder {FolderId}", userId, folderId);
                return null;
            }

            var folder = await _context.Folders
                .AsNoTracking()
                .Include(f => f.CreatedBy)
                .FirstOrDefaultAsync(f => f.Id == folderId && !f.IsDeleted);

            if (folder == null)
            {
                return null;
            }

            var folderDto = await MapToFolderDto(folder, userGuid);

            // Cache the result for 5 minutes
            await _cacheService.SetAsync(cacheKey, folderDto, TimeSpan.FromMinutes(5));

            return folderDto;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving folder: {FolderId}", folderId);
            return null;
        }
    }

    /// <summary>
    /// Retrieves all folders accessible by the user
    /// </summary>
    public async Task<List<FolderDto>> GetUserFoldersAsync(string userId, Guid companyId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogWarning("Invalid userId format: {UserId}", userId);
                return new List<FolderDto>();
            }

            // Get folders where user is owner or contributor
            var folders = await _context.Folders
                .AsNoTracking()
                .Include(f => f.CreatedBy)
                .Include(f => f.Members)
                .Where(f => f.CompanyId == companyId && !f.IsDeleted &&
                           (f.CreatedByUserId == userGuid || f.Members.Any(m => m.UserId == userGuid)))
                .ToListAsync();

            var folderDtos = new List<FolderDto>();
            foreach (var folder in folders)
            {
                folderDtos.Add(await MapToFolderDto(folder, userGuid));
            }

            return folderDtos;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving user folders for user: {UserId}", userId);
            return new List<FolderDto>();
        }
    }

    /// <summary>
    /// Retrieves hierarchical folder tree structure
    /// </summary>
    public async Task<FolderTreeDto> GetFolderTreeAsync(string userId, Guid companyId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                throw new ArgumentException("Invalid userId format", nameof(userId));
            }

            // Get global folder for the company
            var globalFolder = await _context.Folders
                .AsNoTracking()
                .Include(f => f.Members)
                .FirstOrDefaultAsync(f => f.CompanyId == companyId && f.IsGlobalFolder && !f.IsDeleted);

            // Get user's accessible folders (existing logic)
            var userFolders = await _context.Folders
                .AsNoTracking()
                .Include(f => f.Members)
                .Where(f => f.CompanyId == companyId && !f.IsDeleted && !f.IsGlobalFolder &&
                           (f.CreatedByUserId == userGuid || f.Members.Any(m => m.UserId == userGuid)))
                .ToListAsync();

            // Get all subfolders of global folder
            var globalSubfolders = new List<Folder>();
            if (globalFolder != null)
            {
                globalSubfolders = await GetGlobalFolderHierarchyAsync(globalFolder.Id);
            }

            // Combine all folders
            var allFolders = new List<Folder>();
            if (globalFolder != null)
                allFolders.Add(globalFolder);
            allFolders.AddRange(globalSubfolders);
            allFolders.AddRange(userFolders);

            // Build tree structure
            var rootNode = new FolderTreeDto
            {
                Id = Guid.Empty,
                Name = "Root",
                ParentFolderId = null,
                IsOwner = false,
                UserRole = null,
                IsGlobalFolder = false,
                Children = new List<FolderTreeDto>()
            };

            BuildFolderTree(rootNode, allFolders, null, userGuid);

            return rootNode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving folder tree for user: {UserId}", userId);
            throw;
        }
    }

    /// <summary>
    /// Soft deletes a folder and cascades to child files
    /// </summary>
    public async Task<bool> DeleteFolderAsync(Guid folderId, string userId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogWarning("Invalid userId format: {UserId}", userId);
                return false;
            }

            // Check delete permission (handles global folder logic)
            if (!await _permissionService.CanDeleteFolderAsync(folderId, userId))
            {
                _logger.LogWarning("User {UserId} is not authorized to delete folder {FolderId}", userId, folderId);
                throw new UnauthorizedAccessException("Not authorized to delete this folder");
            }

            var folder = await _context.Folders
                .Include(f => f.ChildFolders)
                .Include(f => f.Files)
                .FirstOrDefaultAsync(f => f.Id == folderId && !f.IsDeleted);

            if (folder == null)
            {
                _logger.LogWarning("Folder not found: {FolderId}", folderId);
                return false;
            }

            // Soft delete folder
            folder.IsDeleted = true;
            folder.DeletedAt = DateTime.UtcNow;

            // Cascade soft delete to child folders
            await CascadeSoftDeleteFolders(folder.ChildFolders);

            // Cascade soft delete to files
            foreach (var file in folder.Files)
            {
                file.IsDeleted = true;
                file.DeletedAt = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();

            // Log action with admin override flag
            bool isAdminOverride = await _permissionService.IsAdminAsync(userId) && 
                                  folder.CreatedByUserId != userGuid;
            
            await _auditService.LogActionAsync(
                FileAction.Delete,
                folderId,
                null,
                userId,
                "System",
                "System",
                new { action = "folder_delete", cascaded = true, adminOverride = isAdminOverride });

            // Invalidate cache
            bool isGlobal = await _permissionService.IsGlobalFolderOrChildAsync(folderId);
            if (isGlobal)
            {
                await _cacheService.RemoveByPatternAsync($"company:{folder.CompanyId}:folder:*");
            }
            else
            {
                await _cacheService.RemoveByPatternAsync($"folder:*");
            }
            
            await _cacheService.PublishInvalidationAsync("folder_invalidate", $"folder:{folderId}");

            _logger.LogInformation("Folder soft deleted: {FolderId} by user: {UserId}, AdminOverride: {AdminOverride}", 
                folderId, userId, isAdminOverride);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting folder {FolderId}", folderId);
            throw;
        }
    }

        public async Task<bool> RenameFolderAsync(Guid folderId, string newName, string userId)
        {
            var userGuid = Guid.Parse(userId);
            var folder = await _context.Folders
                .Include(f => f.Members)
                .FirstOrDefaultAsync(f => f.Id == folderId && !f.IsDeleted);

            if (folder == null)
            {
                _logger.LogWarning("Folder not found for renaming: {FolderId}", folderId);
                throw new InvalidOperationException("Folder not found");
            }

            bool isOwner = folder.CreatedByUserId == userGuid;
            var member = folder.Members.FirstOrDefault(m => m.UserId == userGuid);
            bool isEditor = member != null && member.Role == FolderRole.Contributor_Edit;

            if (!isOwner && !isEditor)
            {
                _logger.LogWarning("User {UserId} attempted to rename folder {FolderId} without permissions", userId, folderId);
                throw new UnauthorizedAccessException("Not authorized to rename this folder");
            }

            if (string.IsNullOrWhiteSpace(newName))
            {
                throw new InvalidOperationException("Folder name cannot be empty");
            }

            folder.Name = newName.Trim();


            await _context.SaveChangesAsync();

            // Clear cache
            var companyId = folder.CompanyId;
            await _cacheService.RemoveAsync($"folder:{folderId}:metadata");
            await _cacheService.RemoveAsync($"user:{userId}:company:{companyId}:folders");
            await _cacheService.RemoveAsync($"user:{userId}:company:{companyId}:folders:tree");

            return true;
        }

    /// <summary>
    /// Adds a contributor to a folder with specified role
    /// </summary>
    public async Task<bool> AddContributorAsync(Guid folderId, string userId, string contributorUserId, FolderRole role)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid) || !Guid.TryParse(contributorUserId, out var contributorGuid))
            {
                _logger.LogWarning("Invalid userId format");
                return false;
            }

            // Only owners (or admins) can add contributors
            if (!await _permissionService.CanDeleteFolderAsync(folderId, userId))
            {
                _logger.LogWarning("User {UserId} is not authorized to add contributors to folder {FolderId}", userId, folderId);
                return false;
            }

            // Check if contributor already exists
            var existingMember = await _context.FolderMembers
                .FirstOrDefaultAsync(m => m.FolderId == folderId && m.UserId == contributorGuid);

            if (existingMember != null)
            {
                // Update role
                existingMember.Role = role;
                existingMember.AddedAt = DateTime.UtcNow;
                existingMember.AddedByUserId = userGuid;
            }
            else
            {
                // Add new member
                var member = new FolderMember
                {
                    FolderId = folderId,
                    UserId = contributorGuid,
                    Role = role,
                    AddedAt = DateTime.UtcNow,
                    AddedByUserId = userGuid
                };

                _context.FolderMembers.Add(member);
            }

            await _context.SaveChangesAsync();

            // Send notification to the added contributor
            await _notificationService.NotifyContributorAddedAsync(folderId, contributorUserId, userId, role);

            // Log action
            await _auditService.LogActionAsync(
                FileAction.AddContributor,
                folderId,
                null,
                userId,
                "System",
                "System",
                new { contributorUserId, role = role.ToString() });

            // Invalidate cache — also bust the new contributor's folder tree so they see it immediately
            await _cacheService.RemoveAsync($"folder:{folderId}:members");
            await _cacheService.RemoveByPatternAsync($"user:{contributorUserId}:*folders*");
            await _cacheService.PublishInvalidationAsync("folder_invalidate", $"folder:{folderId}:members");

            _logger.LogInformation("Contributor added to folder: {FolderId}, Contributor: {ContributorUserId}, Role: {Role}",
                folderId, contributorUserId, role);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding contributor to folder: {FolderId}", folderId);
            return false;
        }
    }

    /// <summary>
    /// Removes a contributor from a folder
    /// </summary>
    public async Task<bool> RemoveContributorAsync(Guid folderId, string userId, string contributorUserId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid) || !Guid.TryParse(contributorUserId, out var contributorGuid))
            {
                _logger.LogWarning("Invalid userId format");
                return false;
            }

            // Check if user is owner
            if (!await _permissionService.CanDeleteFolderAsync(folderId, userId))
            {
                _logger.LogWarning("User {UserId} is not authorized to remove contributors from folder {FolderId}", userId, folderId);
                return false;
            }

            var member = await _context.FolderMembers
                .FirstOrDefaultAsync(m => m.FolderId == folderId && m.UserId == contributorGuid);

            if (member == null)
            {
                _logger.LogWarning("Contributor not found in folder: {FolderId}, Contributor: {ContributorUserId}", 
                    folderId, contributorUserId);
                return false;
            }

            _context.FolderMembers.Remove(member);
            await _context.SaveChangesAsync();

            // Log action
            await _auditService.LogActionAsync(
                FileAction.RemoveContributor,
                folderId,
                null,
                userId,
                "System",
                "System",
                new { contributorUserId });

            // Invalidate cache
            await _cacheService.RemoveAsync($"folder:{folderId}:members");
            await _cacheService.PublishInvalidationAsync("folder_invalidate", $"folder:{folderId}:members");

            _logger.LogInformation("Contributor removed from folder: {FolderId}, Contributor: {ContributorUserId}", 
                folderId, contributorUserId);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing contributor from folder: {FolderId}", folderId);
            return false;
        }
    }

    /// <summary>
    /// Retrieves all members of a folder
    /// </summary>
    public async Task<List<FolderMemberDto>> GetFolderMembersAsync(Guid folderId, string userId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogWarning("Invalid userId format: {UserId}", userId);
                return new List<FolderMemberDto>();
            }

            // Check permission
            if (!await _permissionService.CanAccessFolderAsync(folderId, userId))
            {
                _logger.LogWarning("User {UserId} does not have access to folder {FolderId}", userId, folderId);
                return new List<FolderMemberDto>();
            }

            // Check cache
            var cacheKey = $"folder:{folderId}:members";
            var cachedMembers = await _cacheService.GetAsync<List<FolderMemberDto>>(cacheKey);
            if (cachedMembers != null)
            {
                return cachedMembers;
            }

            var members = await _context.FolderMembers
                .AsNoTracking()
                .Include(m => m.User)
                .Include(m => m.AddedBy)
                .Where(m => m.FolderId == folderId)
                .Select(m => new FolderMemberDto
                {
                    Id = m.Id,
                    UserId = m.UserId,
                    UserName = m.User.FullName ?? "Unknown",
                    UserEmail = m.User.ContactEmail ?? string.Empty,
                    Role = m.Role,
                    RoleName = m.Role.ToString(),
                    AddedAt = m.AddedAt,
                    AddedByUserId = m.AddedByUserId,
                    AddedByUserName = m.AddedBy.FullName ?? "Unknown"
                })
                .ToListAsync();

            // Cache the result for 5 minutes
            await _cacheService.SetAsync(cacheKey, members, TimeSpan.FromMinutes(5));

            return members;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving folder members for folder: {FolderId}", folderId);
            return new List<FolderMemberDto>();
        }
    }

    /// <summary>
    /// Validates that folder depth does not exceed 5 levels
    /// </summary>
    public async Task<bool> ValidateFolderDepthAsync(Guid? parentFolderId)
    {
        if (parentFolderId == null)
        {
            return true; // Root level folder
        }

        try
        {
            int depth = 1;
            var currentParentId = parentFolderId;

            while (currentParentId.HasValue && depth < MaxFolderDepth)
            {
                var parent = await _context.Folders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == currentParentId.Value);

                if (parent == null)
                {
                    break;
                }

                currentParentId = parent.ParentFolderId;
                depth++;
            }

            return depth < MaxFolderDepth;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating folder depth for parent: {ParentFolderId}", parentFolderId);
            return false;
        }
    }

    #region Private Helper Methods

    private async Task<FolderDto> MapToFolderDto(Folder folder, Guid userGuid)
    {
        var fileCount = await _context.Files
            .CountAsync(f => f.FolderId == folder.Id && !f.IsDeleted);

        var subfolderCount = await _context.Folders
            .CountAsync(f => f.ParentFolderId == folder.Id && !f.IsDeleted);

        return new FolderDto
        {
            Id = folder.Id,
            Name = folder.Name,
            CreatedByUserId = folder.CreatedByUserId,
            CreatedByUserName = folder.CreatedBy?.FullName ?? "Unknown",
            ParentFolderId = folder.ParentFolderId,
            CreatedAt = folder.CreatedAt,
            IsDeleted = folder.IsDeleted,
            CompanyId = folder.CompanyId,
            FileCount = fileCount,
            SubfolderCount = subfolderCount,
            IsGlobalFolder = folder.IsGlobalFolder
        };
    }

    private async Task<List<Folder>> GetGlobalFolderHierarchyAsync(Guid globalFolderId)
    {
        var result = new List<Folder>();
        var queue = new Queue<Guid>();
        queue.Enqueue(globalFolderId);

        while (queue.Count > 0)
        {
            var currentId = queue.Dequeue();
            var children = await _context.Folders
                .AsNoTracking()
                .Include(f => f.Members)
                .Where(f => f.ParentFolderId == currentId && !f.IsDeleted)
                .ToListAsync();

            result.AddRange(children);
            foreach (var child in children)
            {
                queue.Enqueue(child.Id);
            }
        }

        return result;
    }

    private void BuildFolderTree(FolderTreeDto parentNode, List<Folder> allFolders, Guid? parentId, Guid userGuid)
    {
        var childFolders = allFolders.Where(f => f.ParentFolderId == parentId).ToList();

        if (parentId == null)
        {
            var orphanedFolders = allFolders.Where(f => f.ParentFolderId != null && 
                                                        !allFolders.Any(a => a.Id == f.ParentFolderId)).ToList();
            childFolders.AddRange(orphanedFolders);
        }

        foreach (var folder in childFolders)
        {
            var node = new FolderTreeDto
            {
                Id = folder.Id,
                Name = folder.Name,
                ParentFolderId = folder.ParentFolderId,
                IsOwner = folder.CreatedByUserId == userGuid,
                UserRole = folder.Members.FirstOrDefault(m => m.UserId == userGuid)?.Role,
                IsGlobalFolder = folder.IsGlobalFolder,
                Children = new List<FolderTreeDto>()
            };

            parentNode.Children.Add(node);
            BuildFolderTree(node, allFolders, folder.Id, userGuid);
        }
    }

    private async Task CascadeSoftDeleteFolders(ICollection<Folder> folders)
    {
        foreach (var folder in folders)
        {
            folder.IsDeleted = true;
            folder.DeletedAt = DateTime.UtcNow;

            // Recursively delete child folders
            if (folder.ChildFolders != null && folder.ChildFolders.Any())
            {
                await CascadeSoftDeleteFolders(folder.ChildFolders);
            }

            // Delete files in this folder
            if (folder.Files != null)
            {
                foreach (var file in folder.Files)
                {
                    file.IsDeleted = true;
                    file.DeletedAt = DateTime.UtcNow;
                }
            }
        }
    }

    #endregion

    /// <summary>
    /// Ensures a user has a default "My Files" folder, creating one if it doesn't exist
    /// </summary>
    public async Task<Folder> EnsureUserDefaultFolderAsync(string userId, Guid companyId)
    {
        if (!Guid.TryParse(userId, out var userGuid))
            throw new ArgumentException("Invalid userId format", nameof(userId));

        var existing = await _context.Folders
            .FirstOrDefaultAsync(f =>
                f.CreatedByUserId == userGuid &&
                f.CompanyId == companyId &&
                f.Name == "My Files" &&
                f.ParentFolderId == null &&
                !f.IsDeleted &&
                !f.IsGlobalFolder);

        if (existing != null) return existing;

        var encryptionKey = new EncryptionKey
        {
            KeyReference = $"user-folder-key-{userGuid}-{companyId}",
            WrappedDEK = string.Empty,
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };
        _context.EncryptionKeys.Add(encryptionKey);
        await _context.SaveChangesAsync();

        var folder = new Folder
        {
            Name = "My Files",
            CreatedByUserId = userGuid,
            ParentFolderId = null,
            CreatedAt = DateTime.UtcNow,
            IsDeleted = false,
            CompanyId = companyId,
            EncryptionKeyId = encryptionKey.Id,
            IsGlobalFolder = false
        };
        _context.Folders.Add(folder);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Default 'My Files' folder created for user: {UserId}", userId);
        return folder;
    }

    /// <summary>
    /// Returns all users' root folders for the admin view, grouped by user
    /// </summary>
    public async Task<List<UserFolderTreeDto>> GetAdminFolderViewAsync(Guid companyId)
    {
        var users = await _context.Users
            .AsNoTracking()
            .Where(u => u.CompanyId == companyId && !u.IsDeleted)
            .ToListAsync();

        var result = new List<UserFolderTreeDto>();

        foreach (var user in users)
        {
            var rootFolder = await _context.Folders
                .AsNoTracking()
                .FirstOrDefaultAsync(f =>
                    f.CreatedByUserId == user.Id &&
                    f.CompanyId == companyId &&
                    f.ParentFolderId == null &&
                    !f.IsDeleted &&
                    !f.IsGlobalFolder);

            if (rootFolder == null) continue;

            var allUserFolders = await _context.Folders
                .AsNoTracking()
                .Include(f => f.Members)
                .Where(f => f.CompanyId == companyId && !f.IsDeleted && !f.IsGlobalFolder &&
                            f.CreatedByUserId == user.Id)
                .ToListAsync();

            var rootNode = new FolderTreeDto
            {
                Id = rootFolder.Id,
                Name = rootFolder.Name,
                ParentFolderId = null,
                IsOwner = false,
                UserRole = null,
                IsGlobalFolder = false,
                OwnerName = user.FullName ?? user.ContactEmail ?? "Unknown",
                Children = new List<FolderTreeDto>()
            };

            BuildFolderTree(rootNode, allUserFolders, rootFolder.Id, user.Id);

            result.Add(new UserFolderTreeDto
            {
                UserId = user.Id,
                UserName = user.FullName ?? user.ContactEmail ?? "Unknown",
                Folder = rootNode
            });
        }

        return result;
    }

    /// <summary>
    /// Creates a global shared folder for a company
    /// </summary>
    public async Task<Folder> CreateGlobalFolderAsync(Guid companyId, string createdByUserId)
    {
        try
        {
            if (!Guid.TryParse(createdByUserId, out var userGuid))
            {
                throw new ArgumentException("Invalid userId format", nameof(createdByUserId));
            }

            // Check if global folder already exists
            var existing = await _context.Folders
                .FirstOrDefaultAsync(f => f.CompanyId == companyId && f.IsGlobalFolder);

            if (existing != null)
            {
                _logger.LogWarning("Global folder already exists for company: {CompanyId}", companyId);
                return existing;
            }

            // Create encryption key
            var encryptionKey = new EncryptionKey
            {
                KeyReference = $"global-folder-key-{companyId}",
                WrappedDEK = string.Empty,
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };

            _context.EncryptionKeys.Add(encryptionKey);
            await _context.SaveChangesAsync();

            // Create global folder
            var globalFolder = new Folder
            {
                Name = "Global Shared Folder",
                CompanyId = companyId,
                IsGlobalFolder = true,
                CreatedByUserId = userGuid,
                ParentFolderId = null,
                CreatedAt = DateTime.UtcNow,
                IsDeleted = false,
                EncryptionKeyId = encryptionKey.Id
            };

            _context.Folders.Add(globalFolder);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Global folder created for company: {CompanyId}", companyId);

            return globalFolder;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating global folder for company: {CompanyId}", companyId);
            throw;
        }
    }

    /// <summary>
    /// Returns folders for SDRs assigned to a manager (CMO/CSO)
    /// </summary>
    public async Task<List<UserFolderTreeDto>> GetManagerFolderViewAsync(Guid managerId, Guid companyId)
    {
        try
        {
            // Get all SDRs assigned to this manager
            var assignedSdrIds = await _context.ManagerSdrAssignments
                .Where(a => a.ManagerUserId == managerId && a.CompanyId == companyId)
                .Select(a => a.SdrUserId)
                .ToListAsync();

            if (!assignedSdrIds.Any())
            {
                return new List<UserFolderTreeDto>();
            }

            // Get the SDR users
            var users = await _context.Users
                .AsNoTracking()
                .Where(u => assignedSdrIds.Contains(u.Id) && !u.IsDeleted)
                .ToListAsync();

            var result = new List<UserFolderTreeDto>();

            foreach (var user in users)
            {
                var rootFolder = await _context.Folders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f =>
                        f.CreatedByUserId == user.Id &&
                        f.CompanyId == companyId &&
                        f.ParentFolderId == null &&
                        !f.IsDeleted &&
                        !f.IsGlobalFolder);

                if (rootFolder == null) continue;

                var allUserFolders = await _context.Folders
                    .AsNoTracking()
                    .Include(f => f.Members)
                    .Where(f => f.CompanyId == companyId && !f.IsDeleted && !f.IsGlobalFolder &&
                                f.CreatedByUserId == user.Id)
                    .ToListAsync();

                var rootNode = new FolderTreeDto
                {
                    Id = rootFolder.Id,
                    Name = rootFolder.Name,
                    ParentFolderId = null,
                    IsOwner = false,
                    UserRole = null,
                    IsGlobalFolder = false,
                    OwnerName = user.FullName ?? user.ContactEmail ?? "Unknown",
                    Children = new List<FolderTreeDto>()
                };

                BuildFolderTree(rootNode, allUserFolders, rootFolder.Id, user.Id);

                result.Add(new UserFolderTreeDto
                {
                    UserId = user.Id,
                    UserName = user.FullName ?? user.ContactEmail ?? "Unknown",
                    Folder = rootNode
                });
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting manager folder view for manager: {ManagerId}", managerId);
            throw;
        }
    }
}
