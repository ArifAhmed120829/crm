using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CRM.DataAccess.Data;
using CRM.Application.Services.FileManagement.Interfaces;

namespace CRM.Application.Controllers
{
    /// <summary>
    /// Controller for handling external, unauthenticated file/folder shares.
    /// </summary>
    [ApiController]
    [AllowAnonymous]
    public class PublicShareController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IStorageService _storageService;
        private readonly IEncryptionService _encryptionService;
        private readonly ILogger<PublicShareController> _logger;

        public PublicShareController(
            AppDbContext context,
            IStorageService storageService,
            IEncryptionService encryptionService,
            ILogger<PublicShareController> logger)
        {
            _context = context;
            _storageService = storageService;
            _encryptionService = encryptionService;
            _logger = logger;
        }

        /// <summary>
        /// Renders the online document viewer for a public share.
        /// </summary>
        [HttpGet("api/public/shares/{token}/preview")]
        public async Task<IActionResult> Preview(string token)
        {
            if (string.IsNullOrEmpty(token)) return BadRequest("Invalid token.");

            var share = await _context.ExternalShares
                .Include(s => s.SharedBy)
                .FirstOrDefaultAsync(s => s.Token == token);

            if (share == null)
                return NotFound("Share link not found.");

            if (share.ExpiresAt < DateTime.UtcNow)
                return BadRequest("This share link has expired.");

            if (share.EntityType == Core.Models.ExternalShareType.File)
            {
                var file = await _context.Files
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == share.EntityId && !f.IsDeleted);

                if (file == null) return NotFound("File no longer exists.");

                ViewBag.ShareToken = token;
                ViewBag.FileId = file.Id;
                ViewBag.FileName = file.OriginalFileName;
                ViewBag.MimeType = file.MimeType;
                ViewBag.FileSize = file.FileSizeBytes;
                ViewBag.SharedBy = share.SharedBy?.FullName;
                ViewBag.ExpiresAt = share.ExpiresAt;

                return View();
            }
            else
            {
                // For folders, we show the folder view (which lists files)
                // The viewer is primarily for individual files, so for a folder
                // we'll redirect to a generic "Folder View" or show a list.
                // For now, let's just show the share details which has the file list.
                return RedirectToAction("GetShareDetails", new { token });
            }
        }

        /// <summary>
        /// Simple route handler for /share/{token} that redirects to the preview page.
        /// This provides a cleaner URL for sharing.
        /// </summary>
        [HttpGet("/share/{token}")]
        public async Task<IActionResult> ShareRedirect(string token)
        {
            return RedirectToAction("Preview", new { token });
        }

        /// <summary>
        /// Gets the details of the share limit, and list of files if it's a folder.
        /// </summary>
        [HttpGet("api/public/shares/{token}")]
        public async Task<IActionResult> GetShareDetails(string token)
        {
            if (string.IsNullOrEmpty(token)) return BadRequest("Invalid token.");

            var share = await _context.ExternalShares
                .Include(s => s.SharedBy)
                .FirstOrDefaultAsync(s => s.Token == token);

            if (share == null)
                return NotFound("Share link not found.");

            if (share.ExpiresAt < DateTime.UtcNow)
                return BadRequest("This share link has expired.");

            var sharerCompanyId = share.SharedBy?.CompanyId;

            if (share.EntityType == Core.Models.ExternalShareType.File)
            {
                var file = await _context.Files
                    .AsNoTracking()
                    .Include(f => f.Folder)
                    .FirstOrDefaultAsync(f => f.Id == share.EntityId && !f.IsDeleted);

                if (file == null) return NotFound("File no longer exists.");

                // Company integrity check: file must belong to the same company as the share creator
                if (sharerCompanyId.HasValue && file.Folder?.CompanyId != sharerCompanyId)
                {
                    _logger.LogWarning("Company mismatch on share token {Token}: file company {FileCompany} vs sharer company {SharerCompany}", token, file.Folder?.CompanyId, sharerCompanyId);
                    return NotFound("Share link not found.");
                }

                return Ok(new
                {
                    Type = "File",
                    ShareDetails = new
                    {
                        share.RecipientEmail,
                        share.ExpiresAt,
                        SharedBy = share.SharedBy?.FullName
                    },
                    File = new
                    {
                        file.Id,
                        file.OriginalFileName,
                        file.MimeType,
                        file.FileSizeBytes
                    }
                });
            }
            else
            {
                // Folder share - list all available files
                var folder = await _context.Folders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == share.EntityId && !f.IsDeleted);

                // Company integrity check
                if (sharerCompanyId.HasValue && folder?.CompanyId != sharerCompanyId)
                {
                    _logger.LogWarning("Company mismatch on share token {Token}: folder company {FolderCompany} vs sharer company {SharerCompany}", token, folder?.CompanyId, sharerCompanyId);
                    return NotFound("Share link not found.");
                }

                var files = await _context.Files
                    .AsNoTracking()
                    .Where(f => f.FolderId == share.EntityId && !f.IsDeleted)
                    .Select(f => new
                    {
                        f.Id,
                        f.OriginalFileName,
                        f.MimeType,
                        f.FileSizeBytes
                    })
                    .ToListAsync();

                return Ok(new
                {
                    Type = "Folder",
                    ShareDetails = new
                    {
                        share.RecipientEmail,
                        share.ExpiresAt,
                        SharedBy = share.SharedBy?.FullName
                    },
                    Folder = new
                    {
                        Name = folder?.Name ?? "Shared Folder",
                        Files = files
                    }
                });
            }
        }

        /// <summary>
        /// Downloads a specific file from a public share using the token.
        /// If the share is a folder, `fileId` must be provided.
        /// Add ?inline=true to render the file in the browser instead of downloading.
        /// </summary>
        [HttpGet("api/public/shares/{token}/download")]
        public async Task<IActionResult> DownloadPublicShare(string token, [FromQuery] Guid? fileId, [FromQuery] bool inline = false)
        {
            try
            {
                if (string.IsNullOrEmpty(token)) return BadRequest("Invalid token.");

                var share = await _context.ExternalShares
                    .Include(s => s.SharedBy)
                    .FirstOrDefaultAsync(s => s.Token == token);

                if (share == null)
                    return NotFound("Share link not found.");

                if (!share.CanView)
                    return Unauthorized("This link does not allow downloading.");

                if (share.ExpiresAt < DateTime.UtcNow)
                    return BadRequest("This share link has expired.");

                Guid targetFileId;

                if (share.EntityType == Core.Models.ExternalShareType.File)
                {
                    targetFileId = share.EntityId;
                }
                else
                {
                    if (!fileId.HasValue)
                        return BadRequest("A fileId must be provided when downloading from a shared folder.");

                    targetFileId = fileId.Value;

                    // Verify the requested file is actually inside the shared folder
                    bool fileExistsInFolder = await _context.Files
                        .AnyAsync(f => f.Id == targetFileId && f.FolderId == share.EntityId && !f.IsDeleted);
                    if (!fileExistsInFolder)
                        return Unauthorized("Invalid file requested or file not in the shared folder.");
                }

                var file = await _context.Files
                    .AsNoTracking()
                    .Include(f => f.Folder)
                    .FirstOrDefaultAsync(f => f.Id == targetFileId && !f.IsDeleted);

                // Company integrity check
                var sharerCompany = share.SharedBy?.CompanyId;
                if (sharerCompany.HasValue && file?.Folder?.CompanyId != sharerCompany)
                {
                    _logger.LogWarning("Company mismatch on download token {Token}", token);
                    return NotFound("Share link not found.");
                }

                if (file == null)
                    return NotFound("The file couldn't be found on the server. It might have been deleted.");

                if (!file.IsAvailable)
                    return BadRequest("File is not available for download currently.");

                // Retrieve encrypted file from storage
                var encryptedContent = await _storageService.RetrieveFileAsync(file.StoredFileName);

                // Decrypt file
                var decryptedStream = await _encryptionService.DecryptFileAsync(encryptedContent, file.EncryptionKeyId);

                if (decryptedStream.CanSeek)
                {
                    decryptedStream.Position = 0;
                }

                if (inline)
                {
                    Response.Headers["Content-Disposition"] = $"inline; filename=\"{file.OriginalFileName}\"";
                    return File(decryptedStream, file.MimeType);
                }

                return File(decryptedStream, file.MimeType, file.OriginalFileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred during public file download for token {Token}", token);
                return StatusCode(500, "Error preparing your download.");
            }
        }
    }
}
