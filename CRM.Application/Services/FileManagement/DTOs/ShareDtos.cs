namespace CRM.Application.Services.FileManagement.DTOs;

public class ShareFileRequest
{
    public Guid FileId { get; set; }
    public List<ShareRecipient> Recipients { get; set; } = new();
    public string? Message { get; set; }
    public bool NoExpiry { get; set; } = false;
    public int ExpirationDays { get; set; } = 7;
}

public class ShareRecipient
{
    public string UserId { get; set; } = string.Empty;
    public bool CanView { get; set; }
    public bool CanDownload { get; set; }
}

public class FileShareDto
{
    public Guid ShareId { get; set; }
    public Guid FileId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string SharedByUserId { get; set; } = string.Empty;
    public string SharedByUserName { get; set; } = string.Empty;
    public string SharedToUserId { get; set; } = string.Empty;
    public string SharedToUserName { get; set; } = string.Empty;
    public DateTime SharedAt { get; set; }
    public string? Message { get; set; }
    public bool CanView { get; set; }
    public bool CanDownload { get; set; }
    public string? DownloadToken { get; set; }  // Added for file download
    public FileDto? File { get; set; }  // Added for complete file info
    public DateTime? ExpiresAt { get; set; }
    public bool NoExpiry { get; set; }
    public bool IsViewed { get; set; }
}

public class ExternalShareRequest
{
    public Core.Models.ExternalShareType EntityType { get; set; }
    public Guid EntityId { get; set; }
    public List<string> Emails { get; set; } = new();
    public int ExpirationDays { get; set; } // 1, 3, 7, 15, 30, or 0 for no limit
    public DateTime? CustomExpirationDate { get; set; }
    public bool CanView { get; set; } = true;
    public bool CanEdit { get; set; } // If they can edit folders
    public bool NoExpiry { get; set; } = false;
}

public class ExternalShareDto
{
    public string Token { get; set; } = string.Empty;
    public Core.Models.ExternalShareType EntityType { get; set; }
    public Guid EntityId { get; set; }
    public string RecipientEmail { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public string SharedByUserName { get; set; } = string.Empty;
}

public class LinkShareRequest
{
    public Guid FileId { get; set; }
    public int ExpirationDays { get; set; } // 0 for no limit
    public bool NoExpiry { get; set; } = false;
}

public class LinkAccessResult
{
    public bool IsValid { get; set; }
    public bool IsExpired { get; set; }
    public Guid? FileId { get; set; }
    public string? FileName { get; set; }
    public string? MimeType { get; set; }
    public string? SharedByName { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public string? ErrorMessage { get; set; }
}
