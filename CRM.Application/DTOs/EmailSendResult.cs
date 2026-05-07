namespace CRM.Application.DTOs
{
    /// <summary>
    /// Result of an email send operation, indicating success and which service was used
    /// </summary>
    public class EmailSendResult
    {
        /// <summary>
        /// Indicates if the email was sent successfully
        /// </summary>
        public bool Success { get; set; }

        /// <summary>
        /// MailCraft campaign ID if email was sent via MailCraft (null if sent via SMTP)
        /// </summary>
        public string? MailCraftCampaignId { get; set; }

        /// <summary>
        /// Indicates if MailCraft was used to send the email (true) or SMTP fallback (false)
        /// </summary>
        public bool UsedMailCraft { get; set; }

        /// <summary>
        /// Error message if the send operation failed
        /// </summary>
        public string? ErrorMessage { get; set; }
    }
}
