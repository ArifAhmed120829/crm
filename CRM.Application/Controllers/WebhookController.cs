using CRM.Application.DTOs;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace CRM.Application.Controllers
{
    /// <summary>
    /// Controller for handling webhook events from external services
    /// </summary>
    [ApiController]
    [Route("api/webhooks")]
    public class WebhookController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ILogger<WebhookController> _logger;

        public WebhookController(AppDbContext context, ILogger<WebhookController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Webhook endpoint for MailCraft email tracking events (delivered, opened, clicked)
        /// </summary>
        /// <param name="webhookEvent">Webhook event payload from MailCraft</param>
        /// <returns>HTTP 200 OK to acknowledge receipt</returns>
        [HttpPost("mailcraft")]
        public async Task<IActionResult> MailCraftWebhook([FromBody] MailCraftWebhookEvent webhookEvent)
        {
            try
            {
                // Validate payload
                if (string.IsNullOrEmpty(webhookEvent?.CampaignId))
                {
                    _logger.LogWarning("MailCraft webhook received with missing campaign ID");
                    return BadRequest(new { error = "Campaign ID is required" });
                }

                _logger.LogInformation("MailCraft webhook received: Event={Event}, CampaignId={CampaignId}", 
                    webhookEvent.Event, webhookEvent.CampaignId);

                // Find EmailActivity by MailCraftCampaignId
                var emailActivity = await _context.EmailActivities
                    .FirstOrDefaultAsync(e => e.MailCraftCampaignId == webhookEvent.CampaignId && !e.IsDeleted);

                if (emailActivity == null)
                {
                    _logger.LogWarning("Webhook received for unknown campaign: {CampaignId}", webhookEvent.CampaignId);
                    return Ok(new { message = "Campaign not found, but acknowledged" });
                }

                // Update EmailActivity based on event type
                var eventType = webhookEvent.Event?.ToLower() ?? "";
                switch (eventType)
                {
                    case "delivered":
                        emailActivity.DeliveredAt = webhookEvent.Timestamp;
                        _logger.LogInformation("Email {ActivityId} marked as delivered at {Timestamp}", 
                            emailActivity.Id, webhookEvent.Timestamp);
                        break;

                    case "opened":
                        if (emailActivity.OpenedAt == null)
                        {
                            emailActivity.OpenedAt = webhookEvent.Timestamp;
                        }
                        emailActivity.OpenCount++;
                        _logger.LogInformation("Email {ActivityId} opened (count: {Count}) at {Timestamp}", 
                            emailActivity.Id, emailActivity.OpenCount, webhookEvent.Timestamp);
                        break;

                    case "clicked":
                        if (emailActivity.ClickedAt == null)
                        {
                            emailActivity.ClickedAt = webhookEvent.Timestamp;
                        }
                        emailActivity.ClickCount++;
                        _logger.LogInformation("Email {ActivityId} clicked (count: {Count}) at {Timestamp}", 
                            emailActivity.Id, emailActivity.ClickCount, webhookEvent.Timestamp);
                        break;

                    default:
                        _logger.LogWarning("Unknown webhook event type: {EventType}", webhookEvent.Event);
                        break;
                }

                // Save changes to database
                await _context.SaveChangesAsync();

                return Ok(new { message = "Webhook processed successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing MailCraft webhook");
                return StatusCode(500, new { error = "Internal server error processing webhook" });
            }
        }
    }
}
