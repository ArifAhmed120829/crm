using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Security.Claims;
using CRM.Application.Services.FileManagement.Interfaces;

namespace CRM.Application.Controllers.MobileApi
{
    [ApiController]
    [Route("api/mobile/files")]
    [Produces("application/json")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class MobileFileController : ControllerBase
    {
        private readonly IFileManagerService _fileManagerService;
        private readonly ITokenService _tokenService;
        private readonly ILogger<MobileFileController> _logger;
        private const long MaxFileSize = 50 * 1024 * 1024; // 50MB

        public MobileFileController(
            IFileManagerService fileManagerService,
            ITokenService tokenService,
            ILogger<MobileFileController> logger)
        {
            _fileManagerService = fileManagerService;
            _tokenService = tokenService;
            _logger = logger;
        }

        private string? GetUserId() => User.FindFirst("uid")?.Value;

        /// <summary>Upload a file to a folder</summary>
        [HttpPost("upload")]
        [RequestSizeLimit(MaxFileSize)]
        public async Task<IActionResult> UploadFile(IFormFile file, [FromForm] Guid folderId)
        {
            try
            {
                if (file == null || file.Length == 0)
                    return BadRequest(new { success = false, message = "No file provided" });

                if (file.Length > MaxFileSize)
                    return BadRequest(new { success = false, message = "File exceeds 50MB limit" });

                var userId = GetUserId();
                if (string.IsNullOrEmpty(userId))
                    return Unauthorized(new { success = false, message = "Invalid session" });

                var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
                var userAgent = HttpContext.Request.Headers["User-Agent"].ToString();

                var result = await _fileManagerService.UploadFileAsync(file, folderId, userId, ipAddress, userAgent);
                return Ok(new { success = true, data = result });
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error uploading file");
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Download a file using a token</summary>
        [HttpGet("download")]
        public async Task<IActionResult> DownloadFile([FromQuery] string token, [FromQuery] bool inline = false)
        {
            try
            {
                if (string.IsNullOrEmpty(token))
                    return BadRequest(new { success = false, message = "Token is required" });

                var userId = GetUserId();
                if (string.IsNullOrEmpty(userId))
                    return Unauthorized(new { success = false, message = "Invalid session" });

                var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
                var userAgent = HttpContext.Request.Headers["User-Agent"].ToString();

                var fileDownload = await _fileManagerService.GetFileForDownloadAsync(token, userId, ipAddress, userAgent);
                if (fileDownload == null)
                    return BadRequest(new { success = false, message = "Invalid or expired download link" });

                if (inline)
                {
                    Response.Headers["Content-Disposition"] = $"inline; filename=\"{fileDownload.OriginalFileName}\"";
                    return File(fileDownload.FileStream, fileDownload.MimeType);
                }

                return File(fileDownload.FileStream, fileDownload.MimeType, fileDownload.OriginalFileName);
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { success = false, message = ex.Message });
            }
            catch (FileNotFoundException)
            {
                return NotFound(new { success = false, message = "File not found on server" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error downloading file");
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get files in a folder</summary>
        [HttpGet("folder/{folderId}")]
        public async Task<IActionResult> GetFolderFiles(Guid folderId)
        {
            try
            {
                var userId = GetUserId();
                if (string.IsNullOrEmpty(userId))
                    return Unauthorized(new { success = false, message = "Invalid session" });

                var files = await _fileManagerService.GetFolderFilesAsync(folderId, userId);

                var result = files.Select(f => new
                {
                    f.Id,
                    f.OriginalFileName,
                    f.FileSizeBytes,
                    f.MimeType,
                    f.UploaderName,
                    f.UploadedAt,
                    f.IsAvailable,
                    f.CanEdit,
                    f.CanDelete,
                    f.IsOwner,
                    DownloadToken = _tokenService.GenerateDownloadToken(f.Id, Guid.Parse(userId), DateTime.UtcNow.AddMinutes(15))
                }).ToList();

                return Ok(new { success = true, data = result });
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving folder files");
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get file metadata and generate download token</summary>
        [HttpGet("{id}/metadata")]
        public async Task<IActionResult> GetFileMetadata(Guid id)
        {
            try
            {
                var userId = GetUserId();
                if (string.IsNullOrEmpty(userId))
                    return Unauthorized(new { success = false, message = "Invalid session" });

                var file = await _fileManagerService.GetFileMetadataAsync(id, userId);
                if (file == null)
                    return NotFound(new { success = false, message = "File not found or access denied" });

                var downloadToken = _tokenService.GenerateDownloadToken(file.Id, Guid.Parse(userId), DateTime.UtcNow.AddMinutes(15));

                return Ok(new
                {
                    success = true,
                    data = new
                    {
                        file.Id,
                        file.FolderId,
                        file.FolderName,
                        file.OriginalFileName,
                        file.MimeType,
                        file.FileSizeBytes,
                        file.UploaderName,
                        file.UploadedAt,
                        file.IsAvailable,
                        file.CanEdit,
                        file.CanDelete,
                        file.IsOwner,
                        DownloadToken = downloadToken
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving file metadata");
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Rename a file</summary>
        [HttpPut("{id}/rename")]
        public async Task<IActionResult> RenameFile(Guid id, [FromBody] MobileRenameFileRequest request)
        {
            try
            {
                var userId = GetUserId();
                if (string.IsNullOrEmpty(userId))
                    return Unauthorized(new { success = false, message = "Invalid session" });

                var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
                var userAgent = HttpContext.Request.Headers["User-Agent"].ToString();

                await _fileManagerService.RenameFileAsync(id, request.NewName, userId, ipAddress, userAgent);
                return Ok(new { success = true, message = "File renamed" });
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Delete a file</summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteFile(Guid id)
        {
            try
            {
                var userId = GetUserId();
                if (string.IsNullOrEmpty(userId))
                    return Unauthorized(new { success = false, message = "Invalid session" });

                var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
                var userAgent = HttpContext.Request.Headers["User-Agent"].ToString();

                await _fileManagerService.DeleteFileAsync(id, userId, ipAddress, userAgent);
                return Ok(new { success = true, message = "File deleted" });
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }

    public class MobileRenameFileRequest
    {
        public string NewName { get; set; } = string.Empty;
    }
}
