using CRM.Application.Services.FileManagement.DTOs;
using CRM.Core.Enums;
using CRM.Core.Models;

namespace CRM.Application.Services.FileManagement.Interfaces;

/// <summary>
/// Service for managing hierarchical folder structure, ownership, and contributor membership
/// </summary>
public interface IFolderService
{
    /// <summary>
    /// Creates a new folder with depth validation
    /// </summary>
    Task<FolderDto> CreateFolderAsync(CreateFolderRequest request, string userId, Guid companyId);

    /// <summary>
    /// Retrieves a folder by ID with permission check
    /// </summary>
    Task<FolderDto?> GetFolderAsync(Guid folderId, string userId);

    /// <summary>
    /// Retrieves all folders accessible by the user
    /// </summary>
    Task<List<FolderDto>> GetUserFoldersAsync(string userId, Guid companyId);

    /// <summary>
    /// Retrieves hierarchical folder tree structure
    /// </summary>
    Task<FolderTreeDto> GetFolderTreeAsync(string userId, Guid companyId);

    /// <summary>
    /// Soft deletes a folder and cascades to child files
    /// </summary>
    Task<bool> DeleteFolderAsync(Guid folderId, string userId);

    /// <summary>
    /// Renames a folder if the user is owner or editor
    /// </summary>
    Task<bool> RenameFolderAsync(Guid folderId, string newName, string userId);

    /// <summary>
    /// Adds a contributor to a folder with specified role
    /// </summary>
    Task<bool> AddContributorAsync(Guid folderId, string userId, string contributorUserId, FolderRole role);

    /// <summary>
    /// Removes a contributor from a folder
    /// </summary>
    Task<bool> RemoveContributorAsync(Guid folderId, string userId, string contributorUserId);

    /// <summary>
    /// Retrieves all members of a folder
    /// </summary>
    Task<List<FolderMemberDto>> GetFolderMembersAsync(Guid folderId, string userId);

    /// <summary>
    /// Validates that folder depth does not exceed 5 levels
    /// </summary>
    Task<bool> ValidateFolderDepthAsync(Guid? parentFolderId);

    /// <summary>
    /// Creates a global shared folder for a company
    /// </summary>
    Task<Folder> CreateGlobalFolderAsync(Guid companyId, string createdByUserId);

    /// <summary>
    /// Ensures a user has a default "My Files" folder, creating one if it doesn't exist
    /// </summary>
    Task<Folder> EnsureUserDefaultFolderAsync(string userId, Guid companyId);

    /// <summary>
    /// Returns all users' root folders for the admin view
    /// </summary>
    Task<List<UserFolderTreeDto>> GetAdminFolderViewAsync(Guid companyId);

    /// <summary>
    /// Returns folders for SDRs assigned to a manager (CMO/CSO)
    /// </summary>
    Task<List<UserFolderTreeDto>> GetManagerFolderViewAsync(Guid managerId, Guid companyId);
}
