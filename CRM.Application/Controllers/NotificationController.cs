using Microsoft.AspNetCore.Mvc;
using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Application.Attributes;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
    public class NotificationController : Controller
    {
        private readonly AppDbContext _context;
        private readonly INotificationService _fileNotificationService;
        private readonly ILogger<NotificationController> _logger;

        public NotificationController(
            AppDbContext context,
            INotificationService fileNotificationService,
            ILogger<NotificationController> logger)
        {
            _context = context;
            _fileNotificationService = fileNotificationService;
            _logger = logger;
        }

        // GET: /api/notifications - CRM Notifications (not file management)
        [HttpGet]
        [Route("api/notifications")]
        public async Task<IActionResult> GetNotifications([FromQuery] bool? unreadOnly = null)
        {
            try
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out Guid userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                // Get current user's CompanyId from claims
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
                {
                    return Json(new { success = false, message = "Company context not found" });
                }

                // Get last 50 notifications (unread first, then recent)
                // Filter by both UserId AND CompanyId to ensure company isolation
                // ScheduledAt gate uses UTC to match DB storage.
                // Non-reminder notifications have ScheduledAt = null and always show.
                var rawNotifications = await _context.Notifications
                    .Where(n => n.UserId == userId && n.CompanyId == companyId && !n.IsDeleted
                        && (n.ScheduledAt == null || n.ScheduledAt <= DateTime.UtcNow))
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
                        n.DateAdded,
                        n.Category,
                        n.Channel,
                        n.IsDismissed
                    })
                    .ToListAsync();

                // For Reminder notifications that have no ActionUrl, resolve the lead ID
                // from the activity so we can build the pipeline URL client-side.
                var reminderActivityIds = rawNotifications
                    .Where(n => n.Type == "Reminder" && string.IsNullOrEmpty(n.ActionUrl) && n.RelatedEntityId.HasValue)
                    .Select(n => n.RelatedEntityId!.Value)
                    .ToList();

                var activityLeadMap = new Dictionary<Guid, Guid>();
                if (reminderActivityIds.Any())
                {
                    var fromMeetings = await _context.Meetings
                        .Where(m => reminderActivityIds.Contains(m.Id))
                        .Select(m => new { m.Id, m.LeadId }).ToListAsync();
                    var fromTasks = await _context.Tasks
                        .Where(t => reminderActivityIds.Contains(t.Id))
                        .Select(t => new { t.Id, t.LeadId }).ToListAsync();
                    var fromLocations = await _context.Locations
                        .Where(l => reminderActivityIds.Contains(l.Id))
                        .Select(l => new { l.Id, l.LeadId }).ToListAsync();

                    foreach (var x in fromMeetings) activityLeadMap[x.Id] = x.LeadId;
                    foreach (var x in fromTasks) activityLeadMap[x.Id] = x.LeadId;
                    foreach (var x in fromLocations) activityLeadMap[x.Id] = x.LeadId;
                }

                var notifications = rawNotifications.Select(n =>
                {
                    // Resolve ActionUrl for reminders that were saved without one
                    var actionUrl = n.ActionUrl;
                    if (string.IsNullOrEmpty(actionUrl) && n.Type == "Reminder" &&
                        n.RelatedEntityId.HasValue && activityLeadMap.TryGetValue(n.RelatedEntityId.Value, out var leadId))
                    {
                        actionUrl = $"/Lead/Pipeline/{leadId}?activityId={n.RelatedEntityId.Value}";
                    }
                    return new
                    {
                        n.Id,
                        n.Title,
                        n.Message,
                        n.Type,
                        n.RelatedEntityId,
                        ActionUrl = actionUrl,
                        n.IsRead,
                        n.DateAdded,
                        n.Category,
                        n.Channel,
                        n.IsDismissed
                    };
                }).ToList();

                var unreadCount = await _context.Notifications
                    .CountAsync(n => n.UserId == userId && n.CompanyId == companyId && !n.IsRead && !n.IsDeleted
                        && (n.ScheduledAt == null || n.ScheduledAt <= DateTime.UtcNow));

                var userRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "";

                return Json(new { success = true, notifications, unreadCount, userRole });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving notifications");
                return Json(new { success = false, message = "Error retrieving notifications" });
            }
        }

        // POST: Notification/MarkAsRead - CRM Notifications
        [HttpPost]
        public async Task<IActionResult> MarkAsRead([FromBody] MarkAsReadDto dto)
        {
            try
            {
                var notification = await _context.Notifications.FindAsync(dto.NotificationId);
                
                if (notification == null)
                {
                    return Json(new { success = false, message = "Notification not found" });
                }

                notification.IsRead = true;
                notification.ReadDate = DateTime.UtcNow;
                notification.DateUpdated = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error marking notification as read", error = ex.Message });
            }
        }

        // POST: Notification/MarkAllAsRead - CRM Notifications
        [HttpPost]
        public async Task<IActionResult> MarkAllAsRead()
        {
            try
            {
                var userIdClaim = User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;
                
                if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out Guid userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                // Get current user's CompanyId from claims
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
                {
                    return Json(new { success = false, message = "Company context not found" });
                }

                var unreadNotifications = await _context.Notifications
                    .Where(n => n.UserId == userId && n.CompanyId == companyId && !n.IsRead && !n.IsDeleted)
                    .ToListAsync();

                foreach (var notification in unreadNotifications)
                {
                    notification.IsRead = true;
                    notification.ReadDate = DateTime.UtcNow;
                    notification.DateUpdated = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = $"{unreadNotifications.Count} notifications marked as read" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error marking notifications as read", error = ex.Message });
            }
        }

        // GET: Notification/DebugReminders - Debug endpoint to check reminder notifications
        [HttpGet]
        public async Task<IActionResult> DebugReminders()
        {
            try
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out Guid userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                // Get current user's CompanyId from claims
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
                {
                    return Json(new { success = false, message = "Company context not found" });
                }

                var allReminders = await _context.Notifications
                    .Where(n => n.UserId == userId && n.CompanyId == companyId && n.Type == "Reminder" && !n.IsDeleted)
                    .OrderByDescending(n => n.DateAdded)
                    .Take(20)
                    .Select(n => new
                    {
                        n.Id,
                        n.Title,
                        n.Message,
                        n.ScheduledAt,
                        n.DateAdded,
                        n.IsRead,
                        n.IsDeleted,
                        n.RelatedEntityId,
                        UtcNow = DateTime.UtcNow,
                        WillShow = n.ScheduledAt == null || n.ScheduledAt <= DateTime.UtcNow
                    })
                    .ToListAsync();

                return Json(new { success = true, reminders = allReminders, currentUtc = DateTime.UtcNow });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving reminders", error = ex.Message });
            }
        }

        // GET: /api/notifications/unread-count - File Management Notifications
        [HttpGet]
        [Route("api/notifications/unread-count")]
        public async Task<IActionResult> GetUnreadCount()
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var count = await _fileNotificationService.GetUnreadCountAsync(userId);
                return Json(new { success = true, count });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving unread count");
                return Json(new { success = false, message = "Error retrieving unread count" });
            }
        }

        // GET: /api/notifications/file - File Management Notifications List
        [HttpGet]
        [Route("api/notifications/file")]
        public async Task<IActionResult> GetFileNotifications([FromQuery] bool unreadOnly = false)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var notifications = await _fileNotificationService.GetUserNotificationsAsync(userId, unreadOnly);
                return Json(new { success = true, data = notifications });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving file notifications");
                return Json(new { success = false, message = "Error retrieving file notifications" });
            }
        }

        // PUT: /api/notifications/{id}/read - File Management Notifications
        [HttpPut]
        [Route("api/notifications/{id}/read")]
        public async Task<IActionResult> MarkFileNotificationAsRead(Guid id)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                await _fileNotificationService.MarkAsReadAsync(id, userId);
                return Json(new { success = true, message = "Notification marked as read" });
            }
            catch (UnauthorizedAccessException)
            {
                return Json(new { success = false, message = "Access denied" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marking notification as read");
                return Json(new { success = false, message = "Error marking notification as read" });
            }
        }

        // GET: /api/notifications/push - Push notifications (undismissed, channels include Push)
        [HttpGet]
        [Route("api/notifications/push")]
        public async Task<IActionResult> GetPushNotifications()
        {
            try
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out Guid userId))
                    return Json(new { success = false, message = "User not authenticated" });

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
                    return Json(new { success = false, message = "Company context not found" });

                // Get undismissed push notifications from last 24 hours
                var since = DateTime.UtcNow.AddHours(-24);
                var pushNotifications = await _context.Notifications
                    .Where(n => n.UserId == userId && n.CompanyId == companyId && !n.IsDeleted
                        && !n.IsDismissed
                        && n.Channel.Contains("Push")
                        && (n.ScheduledAt == null || n.ScheduledAt <= DateTime.UtcNow)
                        && n.DateAdded >= since)
                    .OrderByDescending(n => n.DateAdded)
                    .Take(5)
                    .Select(n => new
                    {
                        n.Id,
                        n.Title,
                        n.Message,
                        n.Type,
                        n.Category,
                        n.ActionUrl,
                        n.DateAdded
                    })
                    .ToListAsync();

                return Json(new { success = true, pushNotifications });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving push notifications");
                return Json(new { success = false, message = "Error retrieving push notifications" });
            }
        }

        // POST: Notification/Dismiss - Dismiss a push notification toast
        [HttpPost]
        public async Task<IActionResult> Dismiss([FromBody] MarkAsReadDto dto)
        {
            try
            {
                var notification = await _context.Notifications.FindAsync(dto.NotificationId);
                if (notification == null)
                    return Json(new { success = false, message = "Notification not found" });

                notification.IsDismissed = true;
                notification.DismissedAt = DateTime.UtcNow;
                notification.DateUpdated = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error dismissing notification", error = ex.Message });
            }
        }
    }

    // DTO for MarkAsRead
    public class MarkAsReadDto
    {
        public Guid NotificationId { get; set; }
    }
}
