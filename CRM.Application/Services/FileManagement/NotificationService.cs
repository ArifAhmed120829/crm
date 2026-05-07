using CRM.Application.Services.FileManagement.DTOs;
using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Core.Enums;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Services.FileManagement;

public class NotificationService : INotificationService
{
    private readonly AppDbContext _context;
    private readonly ICacheService _cacheService;
    private readonly IHubContext<FileNotificationHub> _hubContext;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        AppDbContext context,
        ICacheService cacheService,
        IHubContext<FileNotificationHub> hubContext,
        ILogger<NotificationService> logger)
    {
        _context = context;
        _cacheService = cacheService;
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task NotifyFileUploadedAsync(Guid fileId, Guid folderId, string uploaderUserId)
    {
        try
        {
            // Get file and folder details
            var file = await _context.Files
                .Include(f => f.Folder)
                    .ThenInclude(f => f.Members)
                .Include(f => f.Uploader)
                .FirstOrDefaultAsync(f => f.Id == fileId);

            if (file == null)
            {
                _logger.LogWarning("File {FileId} not found for notification", fileId);
                return;
            }

            // Get all folder contributors (excluding uploader)
            var contributorIds = file.Folder.Members
                .Where(m => m.UserId.ToString() != uploaderUserId)
                .Select(m => m.UserId)
                .ToList();

            // Add folder owner if not the uploader
            if (file.Folder.CreatedByUserId.ToString() != uploaderUserId)
            {
                contributorIds.Add(file.Folder.CreatedByUserId);
            }

            var uploaderName = file.Uploader.FullName ?? "Unknown";
            var message = $"{uploaderName} uploaded {file.OriginalFileName} to {file.Folder.Name}";

            // Create notifications for each contributor
            foreach (var contributorId in contributorIds.Distinct())
            {
                var notification = new FileNotification
                {
                    Id = Guid.NewGuid(),
                    RecipientUserId = contributorId,
                    Type = FileNotificationType.FileUploaded,
                    Message = message,
                    IsRead = false,
                    RelatedFileId = fileId,
                    RelatedFolderId = folderId,
                    CreatedAt = DateTime.UtcNow,
                    CompanyId = file.Folder.CompanyId
                };

                _context.FileNotifications.Add(notification);

                // Send SignalR notification
                await _hubContext.Clients.Group($"user_{contributorId}")
                    .SendAsync("ReceiveNotification", new
                    {
                        notification.Id,
                        notification.Type,
                        notification.Message,
                        notification.CreatedAt,
                        FileId = fileId,
                        FolderId = folderId,
                        FileName = file.OriginalFileName
                    });

                // Invalidate notification count cache
                await _cacheService.RemoveAsync($"user:{contributorId}:notif_count");
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation("File upload notification sent for file {FileId} to {Count} users", 
                fileId, contributorIds.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending file upload notification for file {FileId}", fileId);
        }
    }

    public async Task NotifyFileSharedAsync(Guid fileId, string sharedByUserId, List<string> recipientUserIds, string? message)
    {
        try
        {
            // Get file details
            var file = await _context.Files
                .Include(f => f.Folder)
                .Include(f => f.Uploader)
                .FirstOrDefaultAsync(f => f.Id == fileId);

            if (file == null)
            {
                _logger.LogWarning("File {FileId} not found for share notification", fileId);
                return;
            }

            var sharedBy = await _context.Users.FindAsync(Guid.Parse(sharedByUserId));
            var sharedByName = sharedBy?.FullName ?? "Unknown";

            // Get CompanyId from folder or from uploader if root file
            Guid companyId;
            if (file.Folder != null)
            {
                companyId = file.Folder.CompanyId;
            }
            else
            {
                // Root file - get company from uploader
                companyId = file.Uploader?.CompanyId ?? Guid.Empty;
            }

            var notificationMessage = string.IsNullOrEmpty(message)
                ? $"{sharedByName} shared {file.OriginalFileName} with you"
                : $"{sharedByName} shared {file.OriginalFileName} with you: {message}";

            // Create notifications for each recipient
            foreach (var recipientUserId in recipientUserIds)
            {
                // Create FileNotification (for file management system)
                var fileNotification = new FileNotification
                {
                    Id = Guid.NewGuid(),
                    RecipientUserId = Guid.Parse(recipientUserId),
                    Type = FileNotificationType.FileShared,
                    Message = notificationMessage,
                    IsRead = false,
                    RelatedFileId = fileId,
                    RelatedFolderId = file.FolderId,
                    CreatedAt = DateTime.UtcNow,
                    CompanyId = companyId
                };

                _context.FileNotifications.Add(fileNotification);

                // ALSO create CRM Notification (for header bell icon)
                var crmNotification = new Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = Guid.Parse(recipientUserId),
                    CompanyId = companyId,
                    Title = "File Shared",
                    Message = notificationMessage,
                    Type = "FileShare",
                    RelatedEntityId = fileId,
                    ActionUrl = "/FileManager",
                    IsRead = false,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow
                };

                _context.Notifications.Add(crmNotification);

                // Send SignalR notification
                await _hubContext.Clients.Group($"user_{recipientUserId}")
                    .SendAsync("ReceiveNotification", new
                    {
                        fileNotification.Id,
                        fileNotification.Type,
                        fileNotification.Message,
                        fileNotification.CreatedAt,
                        FileId = fileId,
                        FolderId = file.FolderId,
                        FileName = file.OriginalFileName,
                        SharedByUserId = sharedByUserId,
                        SharedByUserName = sharedByName
                    });

                // Invalidate notification count cache
                await _cacheService.RemoveAsync($"user:{recipientUserId}:notif_count");
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation("File share notification sent for file {FileId} to {Count} users", 
                fileId, recipientUserIds.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending file share notification for file {FileId}", fileId);
        }
    }

    public async Task NotifyContributorAddedAsync(Guid folderId, string addedUserId, string addedByUserId, FolderRole role)
    {
        try
        {
            // Get folder details
            var folder = await _context.Folders.FindAsync(folderId);
            if (folder == null)
            {
                _logger.LogWarning("Folder {FolderId} not found for contributor notification", folderId);
                return;
            }

            var addedBy = await _context.Users.FindAsync(Guid.Parse(addedByUserId));
            var addedByName = addedBy?.FullName ?? "Unknown";

            var message = $"{addedByName} added you as a {role} to folder {folder.Name}";

            // Create FileNotification (for file management system)
            var fileNotification = new FileNotification
            {
                Id = Guid.NewGuid(),
                RecipientUserId = Guid.Parse(addedUserId),
                Type = FileNotificationType.ContributorAdded,
                Message = message,
                IsRead = false,
                RelatedFolderId = folderId,
                CreatedAt = DateTime.UtcNow,
                CompanyId = folder.CompanyId
            };

            _context.FileNotifications.Add(fileNotification);

            // ALSO create CRM Notification (for header bell icon)
            var crmNotification = new Notification
            {
                Id = Guid.NewGuid(),
                UserId = Guid.Parse(addedUserId),
                CompanyId = folder.CompanyId,
                Title = "Added as Contributor",
                Message = message,
                Type = "FolderContributor",
                RelatedEntityId = folderId,
                ActionUrl = "/FileManager",
                IsRead = false,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow
            };

            _context.Notifications.Add(crmNotification);

            await _context.SaveChangesAsync();

            // Send SignalR notification
            await _hubContext.Clients.Group($"user_{addedUserId}")
                .SendAsync("ReceiveNotification", new
                {
                    fileNotification.Id,
                    fileNotification.Type,
                    fileNotification.Message,
                    fileNotification.CreatedAt,
                    FolderId = folderId,
                    FolderName = folder.Name,
                    Role = role.ToString()
                });

            // Invalidate notification count cache
            await _cacheService.RemoveAsync($"user:{addedUserId}:notif_count");

            _logger.LogInformation("Contributor added notification sent for folder {FolderId} to user {UserId}", 
                folderId, addedUserId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending contributor added notification for folder {FolderId}", folderId);
        }
    }

    public async Task NotifyFileDeletedAsync(Guid fileId, Guid folderId, string deletedByUserId)
    {
        try
        {
            // Get file and folder details
            var file = await _context.Files
                .Include(f => f.Folder)
                    .ThenInclude(f => f.Members)
                .FirstOrDefaultAsync(f => f.Id == fileId);

            if (file == null)
            {
                _logger.LogWarning("File {FileId} not found for delete notification", fileId);
                return;
            }

            var deletedBy = await _context.Users.FindAsync(Guid.Parse(deletedByUserId));
            var deletedByName = deletedBy?.FullName ?? "Unknown";

            // Get all folder contributors (excluding deleter)
            var contributorIds = file.Folder.Members
                .Where(m => m.UserId.ToString() != deletedByUserId)
                .Select(m => m.UserId)
                .ToList();

            // Add folder owner if not the deleter
            if (file.Folder.CreatedByUserId.ToString() != deletedByUserId)
            {
                contributorIds.Add(file.Folder.CreatedByUserId);
            }

            var message = $"{deletedByName} deleted {file.OriginalFileName} from {file.Folder.Name}";

            // Create notifications for each contributor
            foreach (var contributorId in contributorIds.Distinct())
            {
                var notification = new FileNotification
                {
                    Id = Guid.NewGuid(),
                    RecipientUserId = contributorId,
                    Type = FileNotificationType.FileDeleted,
                    Message = message,
                    IsRead = false,
                    RelatedFileId = fileId,
                    RelatedFolderId = folderId,
                    CreatedAt = DateTime.UtcNow,
                    CompanyId = file.Folder.CompanyId
                };

                _context.FileNotifications.Add(notification);

                // Send SignalR notification
                await _hubContext.Clients.Group($"user_{contributorId}")
                    .SendAsync("ReceiveNotification", new
                    {
                        notification.Id,
                        notification.Type,
                        notification.Message,
                        notification.CreatedAt,
                        FileId = fileId,
                        FolderId = folderId,
                        FileName = file.OriginalFileName
                    });

                // Invalidate notification count cache
                await _cacheService.RemoveAsync($"user:{contributorId}:notif_count");
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation("File delete notification sent for file {FileId} to {Count} users", 
                fileId, contributorIds.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending file delete notification for file {FileId}", fileId);
        }
    }

    public async Task NotifyFileRenamedAsync(Guid fileId, string oldName, string newName, string renamedByUserId)
    {
        try
        {
            // Get file and folder details
            var file = await _context.Files
                .Include(f => f.Folder)
                    .ThenInclude(f => f.Members)
                .FirstOrDefaultAsync(f => f.Id == fileId);

            if (file == null)
            {
                _logger.LogWarning("File {FileId} not found for rename notification", fileId);
                return;
            }

            var renamedBy = await _context.Users.FindAsync(Guid.Parse(renamedByUserId));
            var renamedByName = renamedBy?.FullName ?? "Unknown";

            // Get all folder contributors (excluding renamer)
            var contributorIds = file.Folder.Members
                .Where(m => m.UserId.ToString() != renamedByUserId)
                .Select(m => m.UserId)
                .ToList();

            // Add folder owner if not the renamer
            if (file.Folder.CreatedByUserId.ToString() != renamedByUserId)
            {
                contributorIds.Add(file.Folder.CreatedByUserId);
            }

            var message = $"{renamedByName} renamed {oldName} to {newName} in {file.Folder.Name}";

            // Create notifications for each contributor
            foreach (var contributorId in contributorIds.Distinct())
            {
                var notification = new FileNotification
                {
                    Id = Guid.NewGuid(),
                    RecipientUserId = contributorId,
                    Type = FileNotificationType.FileRenamed,
                    Message = message,
                    IsRead = false,
                    RelatedFileId = fileId,
                    RelatedFolderId = file.FolderId,
                    CreatedAt = DateTime.UtcNow,
                    CompanyId = file.Folder.CompanyId
                };

                _context.FileNotifications.Add(notification);

                // Send SignalR notification
                await _hubContext.Clients.Group($"user_{contributorId}")
                    .SendAsync("ReceiveNotification", new
                    {
                        notification.Id,
                        notification.Type,
                        notification.Message,
                        notification.CreatedAt,
                        FileId = fileId,
                        FolderId = file.FolderId,
                        OldName = oldName,
                        NewName = newName
                    });

                // Invalidate notification count cache
                await _cacheService.RemoveAsync($"user:{contributorId}:notif_count");
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation("File rename notification sent for file {FileId} to {Count} users", 
                fileId, contributorIds.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending file rename notification for file {FileId}", fileId);
        }
    }

    public async Task<List<NotificationDto>> GetUserNotificationsAsync(string userId, bool unreadOnly = false)
    {
        try
        {
            var query = _context.FileNotifications
                .Include(n => n.RelatedFile)
                .Include(n => n.RelatedFolder)
                .Where(n => n.RecipientUserId == Guid.Parse(userId));

            if (unreadOnly)
            {
                query = query.Where(n => !n.IsRead);
            }

            var notifications = await query
                .OrderByDescending(n => n.CreatedAt)
                .Take(50) // Limit to 50 most recent
                .Select(n => new NotificationDto
                {
                    Id = n.Id,
                    RecipientUserId = n.RecipientUserId,
                    Type = n.Type,
                    Message = n.Message,
                    IsRead = n.IsRead,
                    RelatedFileId = n.RelatedFileId,
                    RelatedFolderId = n.RelatedFolderId,
                    CreatedAt = n.CreatedAt,
                    FileName = n.RelatedFile != null ? n.RelatedFile.OriginalFileName : null,
                    FolderName = n.RelatedFolder != null ? n.RelatedFolder.Name : null
                })
                .ToListAsync();

            return notifications;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting notifications for user {UserId}", userId);
            return new List<NotificationDto>();
        }
    }

    public async Task<int> GetUnreadCountAsync(string userId)
    {
        try
        {
            // Check cache first
            var cacheKey = $"user:{userId}:notif_count";
            var cached = await _cacheService.GetAsync<int?>(cacheKey);
            if (cached.HasValue)
            {
                return cached.Value;
            }

            // Query database
            var count = await _context.FileNotifications
                .Where(n => n.RecipientUserId == Guid.Parse(userId) && !n.IsRead)
                .CountAsync();

            // Cache the result with 1-minute TTL
            await _cacheService.SetAsync(cacheKey, count, TimeSpan.FromMinutes(1));

            return count;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting unread count for user {UserId}", userId);
            return 0;
        }
    }

    public async Task MarkAsReadAsync(Guid notificationId, string userId)
    {
        try
        {
            var notification = await _context.FileNotifications
                .FirstOrDefaultAsync(n => n.Id == notificationId && n.RecipientUserId == Guid.Parse(userId));

            if (notification == null)
            {
                _logger.LogWarning("Notification {NotificationId} not found for user {UserId}", notificationId, userId);
                return;
            }

            notification.IsRead = true;
            await _context.SaveChangesAsync();

            // Invalidate notification count cache
            await _cacheService.RemoveAsync($"user:{userId}:notif_count");

            _logger.LogInformation("Notification {NotificationId} marked as read for user {UserId}", notificationId, userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking notification {NotificationId} as read", notificationId);
        }
    }
}
