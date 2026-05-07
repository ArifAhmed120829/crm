using Microsoft.AspNetCore.Mvc;
using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Application.Services.FileManagement.DTOs;
using CRM.Application.Attributes;
using CRM.Core.Enums;
using System.Security.Claims;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
    public class FolderController : Controller
    {
        private readonly IFolderService _folderService;
        private readonly IAuditService _auditService;
        private readonly ILogger<FolderController> _logger;

        public FolderController(IFolderService folderService, IAuditService auditService, ILogger<FolderController> logger)
        {
            _folderService = folderService;
            _auditService = auditService;
            _logger = logger;
        }

        // POST: /api/folders
        [HttpPost]
        [Route("api/folders")]
        public async Task<IActionResult> CreateFolder([FromBody] CreateFolderRequest request)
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

                var folder = await _folderService.CreateFolderAsync(request, userId, companyId);
                return Json(new { success = true, data = folder });
            }
            catch (InvalidOperationException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating folder");
                return Json(new { success = false, message = "Error creating folder" });
            }
        }

        // GET: /api/folders
        [HttpGet]
        [Route("api/folders")]
        public async Task<IActionResult> GetUserFolders()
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

                var folders = await _folderService.GetUserFoldersAsync(userId, companyId);
                return Json(new { success = true, data = folders });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving folders");
                return Json(new { success = false, message = "Error retrieving folders" });
            }
        }

        // GET: /api/folders/tree
        [HttpGet]
        [Route("api/folders/tree")]
        public async Task<IActionResult> GetFolderTree()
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

                var tree = await _folderService.GetFolderTreeAsync(userId, companyId);
                return Json(new { success = true, data = tree });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving folder tree");
                return Json(new { success = false, message = "Error retrieving folder tree" });
            }
        }

        // GET: /api/folders/{id}
        [HttpGet]
        [Route("api/folders/{id:guid}")]
        public async Task<IActionResult> GetFolder(Guid id)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var folder = await _folderService.GetFolderAsync(id, userId);
                if (folder == null)
                {
                    return Json(new { success = false, message = "Folder not found or access denied" });
                }

                return Json(new { success = true, data = folder });
            }
            catch (UnauthorizedAccessException)
            {
                return Json(new { success = false, message = "Access denied" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving folder");
                return Json(new { success = false, message = "Error retrieving folder" });
            }
        }

        // DELETE: /api/folders/{id}
        [HttpDelete]
        [Route("api/folders/{id:guid}")]
        public async Task<IActionResult> DeleteFolder(Guid id)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                await _folderService.DeleteFolderAsync(id, userId);
                return Json(new { success = true, message = "Folder deleted successfully" });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting folder");
                return Json(new { success = false, message = "Error deleting folder" });
            }
        }

        // PUT: /api/folders/{id}/rename
        [HttpPut]
        [Route("api/folders/{id:guid}/rename")]
        public async Task<IActionResult> RenameFolder(Guid id, [FromBody] RenameFolderRequest request)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                await _folderService.RenameFolderAsync(id, request.NewName, userId);
                return Json(new { success = true, message = "Folder renamed successfully" });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error renaming folder");
                return Json(new { success = false, message = "Error renaming folder" });
            }
        }

        // POST: /api/folders/{id}/contributors
        [HttpPost]
        [Route("api/folders/{id:guid}/contributors")]
        public async Task<IActionResult> AddContributor(Guid id, [FromBody] AddContributorRequest request)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var contributorUserId = request.UserId.ToString();
                
                // Parse integer role to enum
                if (!Enum.IsDefined(typeof(FolderRole), request.Role))
                {
                    return Json(new { success = false, message = "Invalid role" });
                }
                
                var role = (FolderRole)request.Role;

                await _folderService.AddContributorAsync(id, userId, contributorUserId, role);
                return Json(new { success = true, message = "Contributor added successfully" });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding contributor");
                return Json(new { success = false, message = "Error adding contributor" });
            }
        }

        // DELETE: /api/folders/{id}/contributors/{userId}
        [HttpDelete]
        [Route("api/folders/{id:guid}/contributors/{userId:guid}")]
        public async Task<IActionResult> RemoveContributor(Guid id, Guid userId)
        {
            try
            {
                var actorId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(actorId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var contributorUserId = userId.ToString();
                await _folderService.RemoveContributorAsync(id, actorId, contributorUserId);
                return Json(new { success = true, message = "Contributor removed successfully" });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error removing contributor");
                return Json(new { success = false, message = "Error removing contributor" });
            }
        }

        // GET: /api/folders/{id}/contributors
        [HttpGet]
        [Route("api/folders/{id:guid}/contributors")]
        public async Task<IActionResult> GetFolderMembers(Guid id)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var members = await _folderService.GetFolderMembersAsync(id, userId);
                return Json(new { success = true, data = members });
            }
            catch (UnauthorizedAccessException)
            {
                return Json(new { success = false, message = "Access denied" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving folder members");
                return Json(new { success = false, message = "Error retrieving folder members" });
            }
        }

        // GET: /api/folders/{id}/logs
        [HttpGet]
        [Route("api/folders/{id:guid}/logs")]
        public async Task<IActionResult> GetFolderLogs(Guid id)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var logs = await _auditService.GetFolderLogsAsync(id, userId);
                return Json(new { success = true, data = logs });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving folder logs");
                return Json(new { success = false, message = "Error retrieving folder logs" });
            }
        }

        // GET: /api/folders/admin - Admin view: all users' folders grouped by user
        // For Admin: shows all users' folders
        // For CMO/CSO: shows only their assigned SDRs' folders
        [HttpGet]
        [Route("api/folders/admin")]
        public async Task<IActionResult> GetAdminFolderView()
        {
            try
            {
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                
                if (userRole != "Admin" && userRole != "CMO" && userRole != "CSO")
                {
                    return Json(new { success = false, message = "Access denied" });
                }

                var companyIdClaim = User.FindFirst("CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                {
                    return Json(new { success = false, message = "Company not found" });
                }

                if (!Guid.TryParse(userId, out var userGuid))
                {
                    return Json(new { success = false, message = "User not found" });
                }

                List<UserFolderTreeDto> userFolders;
                
                if (userRole == "Admin")
                {
                    // Admin sees all users' folders
                    userFolders = await _folderService.GetAdminFolderViewAsync(companyId);
                }
                else
                {
                    // CMO/CSO sees only their assigned SDRs' folders
                    userFolders = await _folderService.GetManagerFolderViewAsync(userGuid, companyId);
                }
                
                return Json(new { success = true, data = userFolders });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving admin folder view");
                return Json(new { success = false, message = "Error retrieving folder view" });
            }
        }

        // GET: /api/folders/{folderId}/activity
        [HttpGet]
        [Route("api/folders/{folderId:guid}/activity")]
        public async Task<IActionResult> GetFolderActivity(Guid folderId, [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                // Only Admin and Managers (CMO/CSO) can view activity logs
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
                if (userRole != "Admin" && userRole != "CMO" && userRole != "CSO")
                {
                    return Json(new { success = false, message = "Only Admins and Managers can view activity logs" });
                }

                // Get activity logs from audit service
                var logs = await _auditService.GetFolderActivityAsync(folderId, page, pageSize);
                
                return Json(new { success = true, data = logs });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error loading activity log" });
            }
        }
    }

    // Request DTOs


    public class RenameFolderRequest
    {
        public string NewName { get; set; } = string.Empty;
    }

    public class AddContributorRequest
    {
        public Guid UserId { get; set; }
        public int Role { get; set; } // Changed from string to int
    }
}
