using CRM.Core.Enums;

namespace CRM.Application.Services.FileManagement.Interfaces;

/// <summary>
/// Service for creating immutable audit log entries for all file operations
/// </summary>
public interface IAuditService
{
    /// <summary>
    /// Creates an immutable audit log entry for a file operation
    /// </summary>
    /// <param name="action">Type of action performed</param>
    /// <param name="folderId">Folder ID (optional)</param>
    /// <param name="fileId">File ID (optional)</param>
    /// <param name="actorUserId">User ID of who performed the action</param>
    /// <param name="ipAddress">IP address of the actor</param>
    /// <param name="userAgent">User agent of the actor</param>
    /// <param name="metadata">Additional metadata to store as JSON (optional)</param>
    Task LogActionAsync(
        FileAction action,
        Guid? folderId,
        Guid? fileId,
        string actorUserId,
        string ipAddress,
        string userAgent,
        object? metadata = null);

    /// <summary>
    /// Retrieves audit logs for a folder with permission-based filtering
    /// </summary>
    /// <param name="folderId">Folder ID</param>
    /// <param name="userId">User ID requesting the logs</param>
    /// <param name="startDate">Optional start date filter</param>
    /// <param name="endDate">Optional end date filter</param>
    /// <param name="actionFilter">Optional action type filter</param>
    /// <returns>List of audit logs (all logs for owner, only user's own logs for contributors)</returns>
    Task<List<FileLogDto>> GetFolderLogsAsync(
        Guid folderId,
        string userId,
        DateTime? startDate = null,
        DateTime? endDate = null,
        FileAction? actionFilter = null);

    /// <summary>
    /// Retrieves all audit logs where the user is the actor
    /// </summary>
    /// <param name="userId">User ID</param>
    /// <param name="startDate">Optional start date filter</param>
    /// <param name="endDate">Optional end date filter</param>
    /// <returns>List of audit logs for the user's own actions</returns>
    Task<List<FileLogDto>> GetUserLogsAsync(
        string userId,
        DateTime? startDate = null,
        DateTime? endDate = null);

    /// <summary>
    /// Retrieves paginated activity logs for a global folder (admin only)
    /// </summary>
    /// <param name="folderId">Folder ID</param>
    /// <param name="page">Page number (1-based)</param>
    /// <param name="pageSize">Number of items per page</param>
    /// <returns>Paginated list of activity logs with total count</returns>
    Task<ActivityLogResponse> GetFolderActivityAsync(Guid folderId, int page, int pageSize);
}

/// <summary>
/// DTO for file log entries
/// </summary>
public class FileLogDto
{
    public Guid Id { get; set; }
    public Guid? FolderId { get; set; }
    public Guid? FileId { get; set; }
    public Guid ActorUserId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public FileAction Action { get; set; }
    public string ActionName { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public string IPAddress { get; set; } = string.Empty;
    public string UserAgent { get; set; } = string.Empty;
    public string? MetaJson { get; set; }
    public string? FileName { get; set; }
    public string? FolderName { get; set; }
}

/// <summary>
/// Response DTO for paginated activity logs
/// </summary>
public class ActivityLogResponse
{
    public List<FileLogDto> Logs { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
}
