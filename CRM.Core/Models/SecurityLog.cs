namespace CRM.Core.Models
{
    /// <summary>
    /// Security log entity for tracking security events
    /// </summary>
    public class SecurityLog
    {
        public Guid Id { get; set; }
        public string EventType { get; set; } = string.Empty;
        public string Severity { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? UserId { get; set; }
        public string? IPAddress { get; set; }
        public string? UserAgent { get; set; }
        public string? Metadata { get; set; }
        public DateTime Timestamp { get; set; }
    }
}
