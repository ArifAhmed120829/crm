using Microsoft.AspNetCore.Mvc;
using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Application.Attributes;
using System.Security.Claims;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
    public class FileController : Controller
    {
        private readonly IFileManagerService _fileManagerService;
        private readonly ITokenService _tokenService;
        private readonly ILogger<FileController> _logger;
        private const long MaxFileSize = 50 * 1024 * 1024; // 50MB

        public FileController(
            IFileManagerService fileManagerService,
            ITokenService tokenService,
            ILogger<FileController> logger)
        {
            _fileManagerService = fileManagerService;
            _tokenService = tokenService;
            _logger = logger;
        }

        // POST: /api/files/upload
        [HttpPost]
        [Route("api/files/upload")]
        [RequestSizeLimit(MaxFileSize)]
        public async Task<IActionResult> UploadFile(IFormFile file, [FromForm] Guid folderId)
        {
            try
            {
                if (file == null || file.Length == 0)
                {
                    return Json(new { success = false, message = "No file provided" });
                }

                if (file.Length > MaxFileSize)
                {
                    return Json(new { success = false, message = "Sorry, this file is over the 50MB limit. Please choose a smaller file." });
                }

                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
                var userAgent = HttpContext.Request.Headers["User-Agent"].ToString();

                var result = await _fileManagerService.UploadFileAsync(
                    file,
                    folderId,
                    userId,
                    ipAddress,
                    userAgent
                );

                return Json(new { success = true, data = result });
            }
            catch (InvalidOperationException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error uploading file. Inner: {Inner}", ex.InnerException?.Message);
                return Json(new { 
                    success = false, 
                    message = ex.Message,
                    inner = ex.InnerException?.Message,
                    type = ex.GetType().Name,
                    stack = ex.StackTrace
                });
            }
        }
        [HttpGet]
        [Route("api/files/diagnose")]
        public IActionResult DiagnoseAuth()
        {
            var isAuthenticated = User.Identity?.IsAuthenticated ?? false;
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            var userName = User.FindFirst(ClaimTypes.Name)?.Value;
            var companyId = User.FindFirst("CompanyId")?.Value;

            var allClaims = User.Claims.Select(c => new { c.Type, c.Value }).ToList();

            return Json(new
            {
                success = true,
                isAuthenticated,
                userId,
                userRole,
                userName,
                companyId,
                allClaims,
                message = $"Auth check: User '{userName}' with role '{userRole}' - Required roles: Admin, CMO, CSO, SDR"
            });
        }



        // GET: /api/files/download
        // Add ?inline=true to render the file in the browser instead of downloading it
        [HttpGet]
        [Route("api/files/download")]
        public async Task<IActionResult> DownloadFile([FromQuery] string token, [FromQuery] bool inline = false)
        {
            try
            {
                if (string.IsNullOrEmpty(token))
                {
                    return BadRequest("Token is required");
                }

                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized("User not authenticated");
                }

                var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
                var userAgent = HttpContext.Request.Headers["User-Agent"].ToString();

                var fileDownload = await _fileManagerService.GetFileForDownloadAsync(
                    token,
                    userId,
                    ipAddress,
                    userAgent
                );

                if (fileDownload == null)
                {
                    return BadRequest("We couldn't download the file. The link might be expired or you may not have permission.");
                }

                if (inline)
                {
                    Response.Headers["Content-Disposition"] = $"inline; filename=\"{fileDownload.OriginalFileName}\"";
                    return File(fileDownload.FileStream, fileDownload.MimeType);
                }

                return File(fileDownload.FileStream, fileDownload.MimeType, fileDownload.OriginalFileName);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Unauthorized(ex.Message);
            }
            catch (FileNotFoundException ex)
            {
                _logger.LogWarning(ex, "File not found on disk");
                return NotFound("The file couldn't be found on the server. it might have been moved or deleted.");
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (System.Security.Cryptography.CryptographicException ex)
            {
                _logger.LogWarning(ex, "Cryptographic failure during download - likely a legacy or corrupted file");
                return BadRequest("This file was saved in an older version of the system and cannot be opened. Please delete and upload it again to fix this.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Detailed Error for support: {Message} ({Type})", ex.Message, ex.GetType().Name);
                return StatusCode(500, "Something went wrong on our end while preparing your download. Please try again in a few minutes.");
            }
        }

        // PUT: /api/files/{id}/rename
        [HttpPut]
        [Route("api/files/{id:guid}/rename")]
        public async Task<IActionResult> RenameFile(Guid id, [FromBody] RenameFileRequest request)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
                var userAgent = HttpContext.Request.Headers["User-Agent"].ToString();

                await _fileManagerService.RenameFileAsync(
                    id,
                    request.NewName,
                    userId,
                    ipAddress,
                    userAgent
                );

                return Json(new { success = true, message = "File renamed successfully" });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error renaming file");
                return Json(new { success = false, message = "Error renaming file" });
            }
        }

        // DELETE: /api/files/{id}
        [HttpDelete]
        [Route("api/files/{id:guid}")]
        public async Task<IActionResult> DeleteFile(Guid id)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
                var userAgent = HttpContext.Request.Headers["User-Agent"].ToString();

                await _fileManagerService.DeleteFileAsync(id, userId, ipAddress, userAgent);
                return Json(new { success = true, message = "File deleted successfully" });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting file");
                return Json(new { success = false, message = "Error deleting file" });
            }
        }

        // GET: /api/folders/{folderId}/files
        [HttpGet]
        [Route("api/folders/{folderId:guid}/files")]
        public async Task<IActionResult> GetFolderFiles(Guid folderId)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var files = await _fileManagerService.GetFolderFilesAsync(folderId, userId);
                
                // Generate download tokens for each file
                var filesWithTokens = files.Select(f => new
                {
                    f.Id,
                    f.OriginalFileName,
                    f.FileSizeBytes,
                    f.MimeType,
                    UploaderName = f.UploaderName,
                    UploadedAt = f.UploadedAt,
                    f.IsAvailable,
                    f.CanEdit,
                    f.CanDelete,
                    f.IsOwner,
                    DownloadToken = _tokenService.GenerateDownloadToken(f.Id, Guid.Parse(userId), DateTime.UtcNow.AddMinutes(15))
                }).ToList();

                return Json(new { success = true, data = filesWithTokens });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Json(new { success = false, message = "Access denied", detail = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving folder files. Inner: {Inner}", ex.InnerException?.Message);
                return Json(new { 
                    success = false, 
                    message = ex.Message,
                    inner = ex.InnerException?.Message,
                    type = ex.GetType().Name,
                    stack = ex.StackTrace
                });
            }
        }
        // GET: /api/folders/root/files
        [HttpGet]
        [Route("api/folders/root/files")]
        public async Task<IActionResult> GetRootFiles()
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var companyIdClaim = User.FindFirst("CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                {
                    return Json(new { success = false, message = "Company not found" });
                }

                // Get files in root folder (no parent folder)
                var files = await _fileManagerService.GetRootFilesAsync(userId, companyId);

                // Generate download tokens for each file
                var filesWithTokens = files.Select(f => new
                {
                    f.Id,
                    f.OriginalFileName,
                    f.FileSizeBytes,
                    f.MimeType,
                    UploaderName = f.UploaderName,
                    UploadedAt = f.UploadedAt,
                    f.IsAvailable,
                    f.CanEdit,
                    f.CanDelete,
                    f.IsOwner,
                    DownloadToken = _tokenService.GenerateDownloadToken(f.Id, Guid.Parse(userId), DateTime.UtcNow.AddMinutes(15))
                }).ToList();

                return Json(new { success = true, data = filesWithTokens });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving root files. Inner: {Inner}", ex.InnerException?.Message);
                return Json(new { 
                    success = false, 
                    message = ex.Message,
                    inner = ex.InnerException?.Message,
                    type = ex.GetType().Name,
                    stack = ex.StackTrace
                });
            }
        }



        // GET: /api/files/{id}/metadata
        [HttpGet]
        [Route("api/files/{id:guid}/metadata")]
        public async Task<IActionResult> GetFileMetadata(Guid id)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var file = await _fileManagerService.GetFileMetadataAsync(id, userId);
                if (file == null)
                {
                    return Json(new { success = false, message = "File not found or access denied" });
                }

                // Generate download token for the file
                var downloadToken = _tokenService.GenerateDownloadToken(file.Id, Guid.Parse(userId), DateTime.UtcNow.AddMinutes(15));

                // Return file metadata with download token
                var fileWithToken = new
                {
                    file.Id,
                    file.FolderId,
                    file.FolderName,
                    file.OriginalFileName,
                    file.MimeType,
                    file.FileSizeBytes,
                    file.UploaderUserId,
                    file.UploaderName,
                    file.UploadedAt,
                    file.IsAvailable,
                    file.ChecksumSHA256,
                    file.CanEdit,
                    file.CanDelete,
                    file.IsOwner,
                    DownloadToken = downloadToken
                };

                return Json(new { success = true, data = fileWithToken });
            }
            catch (UnauthorizedAccessException)
            {
                return Json(new { success = false, message = "Access denied" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving file metadata");
                return Json(new { success = false, message = "Error retrieving file metadata" });
            }
        }
    }

    // Request DTOs
    public class RenameFileRequest
    {
        public string NewName { get; set; } = string.Empty;
    }
}
