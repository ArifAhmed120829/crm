using CRM.DataAccess.Data;
using CRM.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Services.FileManagement
{
    /// <summary>
    /// Service for logging security events to SecurityLogs table
    /// </summary>
    public class SecurityEventLogger
    {
        private readonly AppDbContext _context;
        private readonly ILogger<SecurityEventLogger> _logger;

        public SecurityEventLogger(AppDbContext context, ILogger<SecurityEventLogger> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Logs a security event to the database
        /// </summary>
        public async Task LogSecurityEventAsync(
            string eventType,
            string severity,
            string message,
            string? userId = null,
            string? ipAddress = null,
            string? userAgent = null,
            Dictionary<string, string>? metadata = null)
        {
            try
            {
                var securityLog = new SecurityLog
                {
                    Id = Guid.NewGuid(),
                    EventType = eventType,
                    Severity = severity,
                    Message = message,
                    UserId = userId,
                    IPAddress = ipAddress,
                    UserAgent = userAgent,
                    Metadata = metadata != null ? System.Text.Json.JsonSerializer.Serialize(metadata) : null,
                    Timestamp = DateTime.UtcNow
                };

                _context.SecurityLogs.Add(securityLog);
                await _context.SaveChangesAsync();

                // Alert administrators for high-severity events
                if (severity == "Critical" || severity == "High")
                {
                    _logger.LogWarning(
                        "High-severity security event: {EventType} - {Message} (User: {UserId}, IP: {IPAddress})",
                        eventType, message, userId ?? "Unknown", ipAddress ?? "Unknown"
                    );
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to log security event: {EventType}", eventType);
            }
        }
    }
}
