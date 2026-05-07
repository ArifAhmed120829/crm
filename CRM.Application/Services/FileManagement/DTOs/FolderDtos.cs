using CRM.Core.Enums;

namespace CRM.Application.Services.FileManagement.DTOs;

/// <summary>
/// Request DTO for creating a folder
/// </summary>
public class CreateFolderRequest
{
    public string Name { get; set; } = string.Empty;
    public Guid? ParentFolderId { get; set; }
}

/// <summary>
/// DTO for folder information
/// </summary>
public class FolderDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid CreatedByUserId { get; set; }
    public string CreatedByUserName { get; set; } = string.Empty;
    public Guid? ParentFolderId { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsDeleted { get; set; }
    public Guid CompanyId { get; set; }
    public int FileCount { get; set; }
    public int SubfolderCount { get; set; }
    public bool IsGlobalFolder { get; set; }
}

/// <summary>
/// DTO for hierarchical folder tree structure
/// </summary>
public class FolderTreeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid? ParentFolderId { get; set; }
    public bool IsOwner { get; set; }
    public FolderRole? UserRole { get; set; }
    public bool IsGlobalFolder { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public List<FolderTreeDto> Children { get; set; } = new();
}

/// <summary>
/// DTO for admin view of a user's folder tree
/// </summary>
public class UserFolderTreeDto
{
    public Guid UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public FolderTreeDto Folder { get; set; } = new();
}

/// <summary>
/// DTO for folder member information
/// </summary>
public class FolderMemberDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string UserEmail { get; set; } = string.Empty;
    public FolderRole Role { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public DateTime AddedAt { get; set; }
    public Guid AddedByUserId { get; set; }
    public string AddedByUserName { get; set; } = string.Empty;
}
