using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class EmailActivity : BaseMix
    {
        public Guid LeadId { get; set; }
        
        public string? Subject { get; set; }
        public string? BodyHtml { get; set; }

        /// <summary>Resolved, real email addresses for the To field (e.g. "John Doe &lt;john@co.com&gt;")</summary>
        public string? Recipients { get; set; }

        /// <summary>Resolved, real email addresses for the CC field</summary>
        public string? CcRecipients { get; set; }

        public string? StageName { get; set; }

        // // Not mapped – columns don't exist in DB and are not needed (To/CC already cover recipients)
        // [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        // public Guid? ContactPersonId { get; set; }
        // [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        // public string? ContactPersonName { get; set; }

        public Lead? Lead { get; set; }

        // ============================================================
        // MailCraft Integration Fields
        // ============================================================

        /// <summary>
        /// MailCraft campaign ID for emails sent via MailCraft API.
        /// Null if email was sent via SMTP.
        /// </summary>
        public string? MailCraftCampaignId { get; set; }

        /// <summary>
        /// MailCraft reply ID for emails received as replies.
        /// Used to prevent duplicate processing of replies.
        /// </summary>
        public string? MailCraftReplyId { get; set; }

        /// <summary>
        /// Indicates if this email is a reply (received, not sent).
        /// True for emails fetched from MailCraft as replies.
        /// </summary>
        public bool IsReply { get; set; }

        /// <summary>
        /// Timestamp when email was delivered (from MailCraft webhook).
        /// </summary>
        public DateTime? DeliveredAt { get; set; }

        /// <summary>
        /// Timestamp when email was first opened (from MailCraft webhook).
        /// </summary>
        public DateTime? OpenedAt { get; set; }

        /// <summary>
        /// Number of times email was opened (from MailCraft webhook).
        /// </summary>
        public int OpenCount { get; set; }

        /// <summary>
        /// Timestamp when email link was first clicked (from MailCraft webhook).
        /// </summary>
        public DateTime? ClickedAt { get; set; }

        /// <summary>
        /// Number of times email links were clicked (from MailCraft webhook).
        /// </summary>
        public int ClickCount { get; set; }
    }
}
