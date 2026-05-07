using Microsoft.AspNetCore.Mvc;
using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Application.Attributes;
using CRM.Core.Enums;
using System.Security.Claims;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "Manager", "SDR")]
    public class AuditController : Controller
    {
        private readonly IAuditService _auditService;
        private readonly ILogger<AuditController> _logger;

        public AuditController(IAuditService auditService, ILogger<AuditController> logger)
        {
            _auditService = auditService;
            _logger = logger;
        }

        // GET: /api/audit/folders/{folderId}
        [HttpGet]
        [Route("api/audit/folders/{folderId}")]
        public async Task<IActionResult> GetFolderLogs(
            Guid folderId,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] string? actionType = null,
            [FromQuery] Guid? userId = null)
        {
            try
            {
                var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(currentUserId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                FileAction? action = null;
                if (!string.IsNullOrEmpty(actionType) && Enum.TryParse<FileAction>(actionType, true, out var parsedAction))
                {
                    action = parsedAction;
                }

                var logs = await _auditService.GetFolderLogsAsync(
                    folderId,
                    currentUserId,
                    startDate,
                    endDate,
                    action
                );

                return Json(new { success = true, data = logs });
            }
            catch (UnauthorizedAccessException)
            {
                return Json(new { success = false, message = "Access denied" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving folder logs");
                return Json(new { success = false, message = "Error retrieving folder logs" });
            }
        }

        // GET: /api/audit/my-actions
        [HttpGet]
        [Route("api/audit/my-actions")]
        public async Task<IActionResult> GetMyActions(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] string? actionType = null)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                FileAction? action = null;
                if (!string.IsNullOrEmpty(actionType) && Enum.TryParse<FileAction>(actionType, true, out var parsedAction))
                {
                    action = parsedAction;
                }

                var logs = await _auditService.GetUserLogsAsync(userId, startDate, endDate);
                return Json(new { success = true, data = logs });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user logs");
                return Json(new { success = false, message = "Error retrieving user logs" });
            }
        }
    }
}
