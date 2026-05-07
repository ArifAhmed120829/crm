using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Security.Claims;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers.MobileApi
{
    [ApiController]
    [Route("api/mobile/notifications")]
    [Produces("application/json")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class MobileNotificationController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ILogger<MobileNotificationController> _logger;

        public MobileNotificationController(AppDbContext context, ILogger<MobileNotificationController> logger)
        {
            _context = context;
            _logger = logger;
        }

        private Guid? GetUserId() =>
            Guid.TryParse(User.FindFirst("uid")?.Value, out var id) ? id : null;

        private Guid? GetCompanyId() =>
            Guid.TryParse(User.FindFirst("cid")?.Value, out var id) ? id : null;

        /// <summary>Get notifications for current user</summary>
        [HttpGet]
        public async Task<IActionResult> GetNotifications([FromQuery] bool unreadOnly = false)
        {
            try
            {
                var userId = GetUserId();
                var companyId = GetCompanyId();

                if (userId == null || companyId == null)
                    return Unauthorized(new { success = false, message = "Invalid session" });

                var query = _context.Notifications
                    .Where(n => n.UserId == userId && n.CompanyId == companyId && !n.IsDeleted
                        && (n.ScheduledAt == null || n.ScheduledAt <= DateTime.UtcNow));

                if (unreadOnly)
                    query = query.Where(n => !n.IsRead);

                var notifications = await query
                    .OrderByDescending(n => n.IsRead ? 0 : 1)
                    .ThenByDescending(n => n.DateAdded)
                    .Take(50)
                    .Select(n => new
                    {
                        n.Id,
                        n.Title,
                        n.Message,
                        n.Type,
                        n.RelatedEntityId,
                        n.ActionUrl,
                        n.IsRead,
                        n.DateAdded
                    })
                    .ToListAsync();

                var unreadCount = await _context.Notifications
                    .CountAsync(n => n.UserId == userId && n.CompanyId == companyId
                        && !n.IsRead && !n.IsDeleted
                        && (n.ScheduledAt == null || n.ScheduledAt <= DateTime.UtcNow));

                return Ok(new { success = true, total = notifications.Count, unreadCount, data = notifications });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving notifications");
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Mark a single notification as read</summary>
        [HttpPost("{id}/read")]
        public async Task<IActionResult> MarkAsRead(Guid id)
        {
            try
            {
                var userId = GetUserId();
                var notification = await _context.Notifications.FindAsync(id);

                if (notification == null || notification.UserId != userId)
                    return NotFound(new { success = false, message = "Notification not found" });

                notification.IsRead = true;
                notification.ReadDate = DateTime.UtcNow;
                notification.DateUpdated = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Marked as read" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Mark all notifications as read</summary>
        [HttpPost("read-all")]
        public async Task<IActionResult> MarkAllAsRead()
        {
            try
            {
                var userId = GetUserId();
                var companyId = GetCompanyId();

                if (userId == null || companyId == null)
                    return Unauthorized(new { success = false, message = "Invalid session" });

                var unread = await _context.Notifications
                    .Where(n => n.UserId == userId && n.CompanyId == companyId && !n.IsRead && !n.IsDeleted)
                    .ToListAsync();

                foreach (var n in unread)
                {
                    n.IsRead = true;
                    n.ReadDate = DateTime.UtcNow;
                    n.DateUpdated = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = $"{unread.Count} notifications marked as read" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get unread notification count</summary>
        [HttpGet("unread-count")]
        public async Task<IActionResult> GetUnreadCount()
        {
            try
            {
                var userId = GetUserId();
                var companyId = GetCompanyId();

                if (userId == null || companyId == null)
                    return Unauthorized(new { success = false, message = "Invalid session" });

                var count = await _context.Notifications
                    .CountAsync(n => n.UserId == userId && n.CompanyId == companyId
                        && !n.IsRead && !n.IsDeleted
                        && (n.ScheduledAt == null || n.ScheduledAt <= DateTime.UtcNow));

                return Ok(new { success = true, count });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }
}
