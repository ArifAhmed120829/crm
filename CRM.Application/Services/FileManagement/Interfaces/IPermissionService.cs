using CRM.Core.Enums;

namespace CRM.Application.Services.FileManagement.Interfaces;

/// <summary>
/// Service for enforcing role-based access control and file-level permissions
/// </summary>
public interface IPermissionService
{
    /// <summary>
    /// Checks if user can access a folder (owner or contributor with any role)
    /// </summary>
    Task<bool> CanAccessFolderAsync(Guid folderId, string userId);

    /// <summary>
    /// Checks if user can edit folder contents (owner or Contributor_Edit)
    /// </summary>
    Task<bool> CanEditFolderAsync(Guid folderId, string userId);

    /// <summary>
    /// Checks if user can delete a folder (owner only)
    /// </summary>
    Task<bool> CanDeleteFolderAsync(Guid folderId, string userId);

    /// <summary>
    /// Checks if user can view a file (folder-level access AND file-level CanView permission)
    /// </summary>
    Task<bool> CanViewFileAsync(Guid fileId, string userId);

    /// <summary>
    /// Checks if user can download a file (folder-level access AND file-level CanDownload permission)
    /// </summary>
    Task<bool> CanDownloadFileAsync(Guid fileId, string userId);

    /// <summary>
    /// Checks if user can edit a file (owner or Contributor_Edit)
    /// </summary>
    Task<bool> CanEditFileAsync(Guid fileId, string userId);

    /// <summary>
    /// Gets the user's role in a folder (null if not a member)
    /// </summary>
    Task<FolderRole?> GetUserFolderRoleAsync(Guid folderId, string userId);

    /// <summary>
    /// Grants file-level permissions to a user
    /// </summary>
    Task<bool> GrantFilePermissionAsync(
        Guid fileId,
        string grantedToUserId,
        bool canView,
        bool canDownload,
        string grantedByUserId);

    /// <summary>
    /// Revokes file-level permissions from a user
    /// </summary>
    Task<bool> RevokeFilePermissionAsync(Guid fileId, string userId);

    /// <summary>
    /// Checks if a folder is a global folder or within a global folder hierarchy
    /// </summary>
    Task<bool> IsGlobalFolderOrChildAsync(Guid folderId);

    /// <summary>
    /// Checks if user is an admin
    /// </summary>
    Task<bool> IsAdminAsync(string userId);

    /// <summary>
    /// Checks if user is a manager (CMO or CSO)
    /// </summary>
    Task<bool> IsManagerAsync(string userId);
}
