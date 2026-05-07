using CRM.Application.Services.FileManagement.DTOs;
using CRM.Core.Enums;

namespace CRM.Application.Services.FileManagement.Interfaces;

public interface INotificationService
{
    Task NotifyFileUploadedAsync(Guid fileId, Guid folderId, string uploaderUserId);
    Task NotifyFileSharedAsync(Guid fileId, string sharedByUserId, List<string> recipientUserIds, string? message);
    Task NotifyContributorAddedAsync(Guid folderId, string addedUserId, string addedByUserId, FolderRole role);
    Task NotifyFileDeletedAsync(Guid fileId, Guid folderId, string deletedByUserId);
    Task NotifyFileRenamedAsync(Guid fileId, string oldName, string newName, string renamedByUserId);
    Task<List<NotificationDto>> GetUserNotificationsAsync(string userId, bool unreadOnly = false);
    Task<int> GetUnreadCountAsync(string userId);
    Task MarkAsReadAsync(Guid notificationId, string userId);
}
