using CRM.Application.Services.FileManagement.DTOs;
using Microsoft.AspNetCore.Http;

namespace CRM.Application.Services.FileManagement.Interfaces;

/// <summary>
/// Service for orchestrating file upload, download, rename, and delete operations
/// </summary>
public interface IFileManagerService
{
    /// <summary>
    /// Uploads a file with validation, encryption, and AV scanning
    /// </summary>
    Task<FileUploadResultDto> UploadFileAsync(
        IFormFile file,
        Guid folderId,
        string userId,
        string ipAddress,
        string userAgent);

    /// <summary>
    /// Downloads a file with token validation, permission check, and decryption
    /// </summary>
    Task<FileDownloadDto?> GetFileForDownloadAsync(
        string signedToken,
        string userId,
        string ipAddress,
        string userAgent);

    /// <summary>
    /// Renames a file (updates OriginalFileName only)
    /// </summary>
    Task<bool> RenameFileAsync(
        Guid fileId,
        string newName,
        string userId,
        string ipAddress,
        string userAgent);

    /// <summary>
    /// Soft deletes a file
    /// </summary>
    Task<bool> DeleteFileAsync(
        Guid fileId,
        string userId,
        string ipAddress,
        string userAgent);

    /// <summary>
    /// Retrieves all files in a folder with permission filtering
    /// </summary>
    Task<List<FileDto>> GetFolderFilesAsync(Guid folderId, string userId);

    /// <summary>
    /// Retrieves file metadata with permission check
    /// </summary>
    Task<FileDto?> GetFileMetadataAsync(Guid fileId, string userId);

    /// <summary>
    /// Retrieves all files in root folder (no parent folder) with permission filtering
    /// </summary>
    Task<List<FileDto>> GetRootFilesAsync(string userId, Guid companyId);
}
