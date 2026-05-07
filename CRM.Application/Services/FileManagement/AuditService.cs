using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Core.Enums;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace CRM.Application.Services.FileManagement;

/// <summary>
/// Service for creating and retrieving immutable audit log entries
/// </summary>
public class AuditService : IAuditService
{
    private readonly AppDbContext _context;
    private readonly ILogger<AuditService> _logger;

    public AuditService(AppDbContext context, ILogger<AuditService> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Creates an immutable audit log entry for a file operation
    /// </summary>
    public async Task LogActionAsync(
        FileAction action,
        Guid? folderId,
        Guid? fileId,
        string actorUserId,
        string ipAddress,
        string userAgent,
        object? metadata = null)
    {
        try
        {
            if (!Guid.TryParse(actorUserId, out var actorGuid))
            {
                _logger.LogError("Invalid actorUserId format: {ActorUserId}", actorUserId);
                return;
            }

            var log = new FileLog
            {
                Action = action,
                FolderId = folderId,
                FileId = fileId,
                ActorUserId = actorGuid,
                IPAddress = ipAddress ?? "Unknown",
                UserAgent = userAgent ?? "Unknown",
                Timestamp = DateTime.UtcNow,
                MetaJson = metadata != null ? JsonSerializer.Serialize(metadata) : null
            };

            _context.FileLogs.Add(log);
            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Audit log created: Action={Action}, FolderId={FolderId}, FileId={FileId}, Actor={ActorUserId}",
                action, folderId, fileId, actorUserId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating audit log for action: {Action}", action);
            // Don't throw - audit logging should not break the main operation
        }
    }

    /// <summary>
    /// Retrieves audit logs for a folder with permission-based filtering
    /// </summary>
    public async Task<List<FileLogDto>> GetFolderLogsAsync(
        Guid folderId,
        string userId,
        DateTime? startDate = null,
        DateTime? endDate = null,
        FileAction? actionFilter = null)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogError("Invalid userId format: {UserId}", userId);
                return new List<FileLogDto>();
            }

            // Check if user is folder owner
            var folder = await _context.Folders
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.Id == folderId);

            if (folder == null)
            {
                _logger.LogWarning("Folder not found: {FolderId}", folderId);
                return new List<FileLogDto>();
            }

            var isOwner = folder.CreatedByUserId == userGuid;

            // Build query
            var query = _context.FileLogs
                .AsNoTracking()
                .Include(l => l.Actor)
                .Include(l => l.File)
                .Include(l => l.Folder)
                .Where(l => l.FolderId == folderId);

            // If not owner, only show user's own logs
            if (!isOwner)
            {
                query = query.Where(l => l.ActorUserId == userGuid);
            }

            // Apply date filters
            if (startDate.HasValue)
            {
                query = query.Where(l => l.Timestamp >= startDate.Value);
            }

            if (endDate.HasValue)
            {
                query = query.Where(l => l.Timestamp <= endDate.Value);
            }

            // Apply action filter
            if (actionFilter.HasValue)
            {
                query = query.Where(l => l.Action == actionFilter.Value);
            }

            // Order by timestamp descending (most recent first)
            query = query.OrderByDescending(l => l.Timestamp);

            var logs = await query.ToListAsync();

            return logs.Select(l => new FileLogDto
            {
                Id = l.Id,
                FolderId = l.FolderId,
                FileId = l.FileId,
                ActorUserId = l.ActorUserId,
                ActorName = l.Actor?.FullName ?? "Unknown",
                Action = l.Action,
                ActionName = l.Action.ToString(),
                Timestamp = l.Timestamp,
                IPAddress = l.IPAddress,
                UserAgent = l.UserAgent,
                MetaJson = l.MetaJson,
                FileName = l.File?.OriginalFileName,
                FolderName = l.Folder?.Name
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving folder logs for folder: {FolderId}", folderId);
            return new List<FileLogDto>();
        }
    }

    /// <summary>
    /// Retrieves all audit logs where the user is the actor
    /// </summary>
    public async Task<List<FileLogDto>> GetUserLogsAsync(
        string userId,
        DateTime? startDate = null,
        DateTime? endDate = null)
    {
        try
        {
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogError("Invalid userId format: {UserId}", userId);
                return new List<FileLogDto>();
            }

            // Build query
            var query = _context.FileLogs
                .AsNoTracking()
                .Include(l => l.Actor)
                .Include(l => l.File)
                .Include(l => l.Folder)
                .Where(l => l.ActorUserId == userGuid);

            // Apply date filters
            if (startDate.HasValue)
            {
                query = query.Where(l => l.Timestamp >= startDate.Value);
            }

            if (endDate.HasValue)
            {
                query = query.Where(l => l.Timestamp <= endDate.Value);
            }

            // Order by timestamp descending (most recent first)
            query = query.OrderByDescending(l => l.Timestamp);

            var logs = await query.ToListAsync();

            return logs.Select(l => new FileLogDto
            {
                Id = l.Id,
                FolderId = l.FolderId,
                FileId = l.FileId,
                ActorUserId = l.ActorUserId,
                ActorName = l.Actor?.FullName ?? "Unknown",
                Action = l.Action,
                ActionName = l.Action.ToString(),
                Timestamp = l.Timestamp,
                IPAddress = l.IPAddress,
                UserAgent = l.UserAgent,
                MetaJson = l.MetaJson,
                FileName = l.File?.OriginalFileName,
                FolderName = l.Folder?.Name
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving user logs for user: {UserId}", userId);
            return new List<FileLogDto>();
        }
    }

    /// <summary>
    /// Retrieves paginated activity logs for a global folder (admin only)
    /// </summary>
    public async Task<ActivityLogResponse> GetFolderActivityAsync(Guid folderId, int page, int pageSize)
    {
        try
        {
            // Get all logs for the folder and its children
            var folderIds = await GetFolderHierarchyIdsAsync(folderId);

            // Build query for all logs in the folder hierarchy
            var query = _context.FileLogs
                .AsNoTracking()
                .Include(l => l.Actor)
                .Include(l => l.File)
                .Include(l => l.Folder)
                .Where(l => l.FolderId.HasValue && folderIds.Contains(l.FolderId.Value))
                .OrderByDescending(l => l.Timestamp);

            // Get total count
            var totalCount = await query.CountAsync();

            // Apply pagination
            var logs = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var logDtos = logs.Select(l => new FileLogDto
            {
                Id = l.Id,
                FolderId = l.FolderId,
                FileId = l.FileId,
                ActorUserId = l.ActorUserId,
                ActorName = l.Actor?.FullName ?? "Unknown",
                Action = l.Action,
                ActionName = l.Action.ToString(),
                Timestamp = l.Timestamp,
                IPAddress = l.IPAddress,
                UserAgent = l.UserAgent,
                MetaJson = l.MetaJson,
                FileName = l.File?.OriginalFileName,
                FolderName = l.Folder?.Name
            }).ToList();

            return new ActivityLogResponse
            {
                Logs = logDtos,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving folder activity for folder: {FolderId}", folderId);
            return new ActivityLogResponse
            {
                Logs = new List<FileLogDto>(),
                TotalCount = 0,
                Page = page,
                PageSize = pageSize,
                TotalPages = 0
            };
        }
    }

    /// <summary>
    /// Gets all folder IDs in the hierarchy (folder and all descendants)
    /// </summary>
    private async Task<List<Guid>> GetFolderHierarchyIdsAsync(Guid folderId)
    {
        var folderIds = new List<Guid> { folderId };
        var queue = new Queue<Guid>();
        queue.Enqueue(folderId);

        while (queue.Count > 0)
        {
            var currentId = queue.Dequeue();
            var children = await _context.Folders
                .AsNoTracking()
                .Where(f => f.ParentFolderId == currentId && !f.IsDeleted)
                .Select(f => f.Id)
                .ToListAsync();

            foreach (var childId in children)
            {
                folderIds.Add(childId);
                queue.Enqueue(childId);
            }
        }

        return folderIds;
    }
}
