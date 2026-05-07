namespace CRM.Core.Models
{
    public class EmailLog
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        /// <summary>Type of email: WelcomeEmail, CompanyInvitation, etc.</summary>
        public string EmailType { get; set; } = string.Empty;

        public string ToEmail { get; set; } = string.Empty;
        public string? ToName { get; set; }
        public string Subject { get; set; } = string.Empty;

        /// <summary>Sent, Failed, Skipped (when SMTP not configured)</summary>
        public string Status { get; set; } = string.Empty;

        public string? ErrorMessage { get; set; }

        /// <summary>Optional: link to the user this email was sent for</summary>
        public Guid? UserId { get; set; }

        /// <summary>Optional: link to the company context</summary>
        public Guid? CompanyId { get; set; }

        public DateTime SentAt { get; set; } = DateTime.UtcNow;
    }
}
