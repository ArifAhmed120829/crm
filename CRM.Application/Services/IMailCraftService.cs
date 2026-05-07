using System.Collections.Generic;
using System.Threading.Tasks;
using CRM.Application.DTOs;

namespace CRM.Application.Services
{
    /// <summary>
    /// Service interface for MailCraft email marketing platform API integration
    /// </summary>
    public interface IMailCraftService
    {
        /// <summary>
        /// Sends a personalized email campaign via MailCraft API
        /// </summary>
        /// <param name="subject">Email subject line</param>
        /// <param name="bodyHtml">HTML body content</param>
        /// <param name="bodyText">Plain text body content</param>
        /// <param name="recipientEmail">Recipient email address</param>
        /// <param name="recipientFirstName">Recipient first name</param>
        /// <param name="recipientLastName">Recipient last name</param>
        /// <returns>Campaign ID from MailCraft</returns>
        Task<string> SendPersonalizedCampaignAsync(
            string subject,
            string bodyHtml,
            string bodyText,
            string recipientEmail,
            string? recipientFirstName = null,
            string? recipientLastName = null);

        /// <summary>
        /// Fetches email replies for a specific campaign from MailCraft
        /// </summary>
        /// <param name="campaignId">Campaign ID to fetch replies for</param>
        /// <returns>List of email replies</returns>
        Task<List<EmailReplyDto>> GetCampaignRepliesAsync(string campaignId);
    }
}
