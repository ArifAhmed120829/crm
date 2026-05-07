namespace CRM.Application.Services.FileManagement.DTOs;

/// <summary>
/// DTO for file upload result
/// </summary>
public class FileUploadResultDto
{
    public Guid FileId { get; set; }
    public Guid FolderId { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string MimeType { get; set; } = string.Empty;
    public DateTime UploadedAt { get; set; }
    public bool IsAvailable { get; set; }
    public string Message { get; set; } = string.Empty;
}

/// <summary>
/// DTO for file download
/// </summary>
public class FileDownloadDto
{
    public Stream FileStream { get; set; } = Stream.Null;
    public string OriginalFileName { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
}

/// <summary>
/// DTO for file information
/// </summary>
public class FileDto
{
    public Guid Id { get; set; }
    public Guid? FolderId { get; set; }
    public string? FolderName { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public Guid UploaderUserId { get; set; }
    public string UploaderName { get; set; } = string.Empty;
    public DateTime UploadedAt { get; set; }
    public bool IsAvailable { get; set; }
    public string ChecksumSHA256 { get; set; } = string.Empty;
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool IsOwner { get; set; }
}
