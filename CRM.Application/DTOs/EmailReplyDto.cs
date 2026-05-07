using System;

namespace CRM.Application.DTOs
{
    /// <summary>
    /// DTO for email replies fetched from MailCraft API
    /// </summary>
    public class EmailReplyDto
    {
        /// <summary>
        /// Unique identifier for the reply in MailCraft system
        /// </summary>
        public string ReplyId { get; set; } = string.Empty;

        /// <summary>
        /// Email address of the person who sent the reply
        /// </summary>
        public string FromEmail { get; set; } = string.Empty;

        /// <summary>
        /// Subject line of the reply email
        /// </summary>
        public string Subject { get; set; } = string.Empty;

        /// <summary>
        /// HTML body content of the reply
        /// </summary>
        public string BodyHtml { get; set; } = string.Empty;

        /// <summary>
        /// Timestamp when the reply was received by MailCraft
        /// </summary>
        public DateTime ReceivedAt { get; set; }
    }
}
