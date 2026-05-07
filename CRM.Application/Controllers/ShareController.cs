using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Application.Services.FileManagement.DTOs;
using CRM.Application.Attributes;
using System.Security.Claims;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
    public class ShareController : Controller
    {
        private readonly IShareService _shareService;
        private readonly ILogger<ShareController> _logger;

        public ShareController(IShareService shareService, ILogger<ShareController> logger)
        {
            _shareService = shareService;
            _logger = logger;
        }

        // POST: /api/shares
        [HttpPost]
        [Route("api/shares")]
        public async Task<IActionResult> ShareFile([FromBody] ShareFileRequest request)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var success = await _shareService.ShareFileAsync(request, userId);
                if (!success)
                {
                    return Json(new { success = false, message = "You do not have permission to share this file, or the file was not found." });
                }
                
                return Json(new { success = true, message = "File shared successfully" });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sharing file");
                return Json(new { success = false, message = "Error sharing file" });
            }
        }

        // POST: /api/shares/external
        [HttpPost]
        [Route("api/shares/external")]
        public async Task<IActionResult> ShareExternal([FromBody] ExternalShareRequest request)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                if (request.Emails == null || !request.Emails.Any())
                {
                    return BadRequest(new { success = false, message = "No emails provided" });
                }

                // Validate email format - matches frontend regex: /^[^\s@]+@[^\s@]+\.[^\s@]+$/
                var emailRegex = new System.Text.RegularExpressions.Regex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$");
                var invalidEmails = request.Emails
                    .Where(e => string.IsNullOrWhiteSpace(e) || !emailRegex.IsMatch(e.Trim()))
                    .ToList();
                    
                if (invalidEmails.Any())
                {
                    return BadRequest(new { success = false, message = $"Invalid email address(es): {string.Join(", ", invalidEmails)}" });
                }

                var shares = await _shareService.ShareExternalAsync(request, userId);
                if (shares == null || shares.Count == 0)
                {
                    return Json(new { success = false, message = "You do not have permission to share this link, or the file/folder was not found." });
                }
                
                return Json(new { success = true, data = shares });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating external share");
                return Json(new { success = false, message = "Error creating external share" });
            }
        }

        // POST: /api/shares/link
        [HttpPost]
        [Route("api/shares/link")]
        public async Task<IActionResult> GenerateShareLink([FromBody] LinkShareRequest request)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                // Allow 0 for no expiry
                if (request.ExpirationDays < 0 || request.ExpirationDays > 365)
                {
                    return BadRequest(new { success = false, message = "Expiration must be between 0 (no limit) and 365 days" });
                }

                var share = await _shareService.GenerateLinkShareAsync(request.FileId, request.ExpirationDays, userId);
                
                return Json(new 
                { 
                    success = true, 
                    data = new 
                    {
                        token = share.Token,
                        expiresAt = share.ExpiresAt
                    }
                });
            }
            catch (FileNotFoundException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating share link");
                return Json(new { success = false, message = "Error generating share link" });
            }
        }

        // GET: /api/shares/link/{token}/validate
        [HttpGet]
        [Route("api/shares/link/{token}/validate")]
        [AllowAnonymous]
        public async Task<IActionResult> ValidateLinkAccess(string token)
        {
            try
            {
                var result = await _shareService.ValidateLinkAccessAsync(token);
                return Json(new { success = result.IsValid, data = result });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating link access");
                return Json(new 
                { 
                    success = false, 
                    data = new LinkAccessResult 
                    { 
                        IsValid = false, 
                        ErrorMessage = "An error occurred while validating the link" 
                    } 
                });
            }
        }

        // GET: /api/shares/shared-with-me
        [HttpGet]
        [Route("api/shares/shared-with-me")]
        public async Task<IActionResult> GetSharedWithMe()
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

                var shares = await _shareService.GetSharedWithMeAsync(userId, companyId);
                return Json(new { success = true, data = shares });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving shared files");
                return Json(new { success = false, message = "Error retrieving shared files" });
            }
        }

        // GET: /api/shares/shared-with-me/count
        [HttpGet]
        [Route("api/shares/shared-with-me/count")]
        public async Task<IActionResult> GetUnviewedCount()
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "Not authenticated" });
                }

                var count = await _shareService.GetUnviewedSharedCountAsync(userId);
                return Json(new { success = true, count });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting unviewed share count");
                return Json(new { success = false, count = 0 });
            }
        }

        // POST: /api/shares/{shareId}/mark-viewed
        [HttpPost]
        [Route("api/shares/{shareId}/mark-viewed")]
        public async Task<IActionResult> MarkViewed(Guid shareId)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false });
                }

                await _shareService.MarkShareViewedAsync(shareId, userId);
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marking share viewed");
                return Json(new { success = false });
            }
        }

        // POST: /api/shares/mark-all-viewed
        [HttpPost]
        [Route("api/shares/mark-all-viewed")]
        public async Task<IActionResult> MarkAllViewed()
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false });
                }

                await _shareService.MarkAllSharesViewedAsync(userId);
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marking all shares viewed");
                return Json(new { success = false });
            }
        }

        // GET: /api/files/{fileId}/shares
        [HttpGet]
        [Route("api/files/{fileId}/shares")]
        public async Task<IActionResult> GetFileShares(Guid fileId)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var shares = await _shareService.GetFileSharesAsync(fileId, userId);
                return Json(new { success = true, data = shares });
            }
            catch (UnauthorizedAccessException)
            {
                return Json(new { success = false, message = "Access denied" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving file shares");
                return Json(new { success = false, message = "Error retrieving file shares" });
            }
        }

        // DELETE: /api/shares/{id}
        [HttpDelete]
        [Route("api/shares/{id}")]
        public async Task<IActionResult> RevokeShare(Guid id)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                await _shareService.RevokeShareAsync(id, userId);
                return Json(new { success = true, message = "Share revoked successfully" });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error revoking share");
                return Json(new { success = false, message = "Error revoking share" });
            }
        }
    }
}
