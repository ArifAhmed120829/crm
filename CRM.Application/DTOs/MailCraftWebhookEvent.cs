using System;
using System.Collections.Generic;

namespace CRM.Application.DTOs
{
    /// <summary>
    /// DTO for webhook events received from MailCraft API
    /// </summary>
    public class MailCraftWebhookEvent
    {
        /// <summary>
        /// Type of event: "delivered", "opened", or "clicked"
        /// </summary>
        public string Event { get; set; } = string.Empty;

        /// <summary>
        /// MailCraft campaign ID that triggered this event
        /// </summary>
        public string CampaignId { get; set; } = string.Empty;

        /// <summary>
        /// Email address of the subscriber who triggered the event
        /// </summary>
        public string SubscriberEmail { get; set; } = string.Empty;

        /// <summary>
        /// Timestamp when the event occurred
        /// </summary>
        public DateTime Timestamp { get; set; }

        /// <summary>
        /// Additional metadata for the event (e.g., clicked link URL)
        /// </summary>
        public Dictionary<string, string>? Metadata { get; set; }
    }
}
