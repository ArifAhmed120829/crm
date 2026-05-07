using CRM.Core.Enums;

namespace CRM.Application.Services.FileManagement.DTOs;

public class NotificationDto
{
    public Guid Id { get; set; }
    public Guid RecipientUserId { get; set; }
    public FileNotificationType Type { get; set; }
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public Guid? RelatedFileId { get; set; }
    public Guid? RelatedFolderId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? FileName { get; set; }
    public string? FolderName { get; set; }
}
