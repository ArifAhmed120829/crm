using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using CRM.Application.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Services
{
    /// <summary>
    /// Service for integrating with MailCraft email marketing platform API
    /// Uses API Key authentication via X-API-KEY header
    /// </summary>
    public class MailCraftService : IMailCraftService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<MailCraftService> _logger;
        private readonly HttpClient _httpClient;

        // Configuration property accessors
        private string? BaseUrl => _configuration["MailCraft:BaseUrl"];
        private string? ApiKey => _configuration["MailCraft:ApiKey"];
        private int EmailListId => _configuration.GetValue<int>("MailCraft:EmailListId", 5);

        public MailCraftService(
            IConfiguration configuration,
            ILogger<MailCraftService> logger,
            HttpClient httpClient)
        {
            _configuration = configuration;
            _logger = logger;
            _httpClient = httpClient;

            // Configure HttpClient timeout
            _httpClient.Timeout = TimeSpan.FromSeconds(30);
        }

        /// <inheritdoc/>
        public async Task<string> SendPersonalizedCampaignAsync(
            string subject,
            string bodyHtml,
            string bodyText,
            string recipientEmail,
            string? recipientFirstName = null,
            string? recipientLastName = null)
        {
            _logger.LogInformation("Sending personalized campaign via MailCraft to {Email}", recipientEmail);

            if (string.IsNullOrEmpty(BaseUrl) || string.IsNullOrEmpty(ApiKey))
            {
                throw new InvalidOperationException("MailCraft configuration is incomplete. Check BaseUrl and ApiKey settings.");
            }

            try
            {
                // Extract first and last name from recipient if not provided
                if (string.IsNullOrEmpty(recipientFirstName))
                {
                    var nameParts = recipientEmail.Split('@')[0].Split('.');
                    recipientFirstName = nameParts.Length > 0 ? nameParts[0] : "User";
                    recipientLastName = nameParts.Length > 1 ? nameParts[1] : "";
                }

                // Build the payload exactly as shown in the example
                var payload = new
                {
                    campaignName = $"CRM Email - {DateTime.Now:yyyyMMdd-HHmm}",
                    emailListId = EmailListId,
                    alibabaTag = "crm_email",
                    recipients = new[]
                    {
                        new
                        {
                            email = recipientEmail,
                            firstName = recipientFirstName ?? "User",
                            lastName = recipientLastName ?? "",
                            subject = subject,
                            htmlContent = bodyHtml,
                            textContent = bodyText,
                            priority = 10,
                            priorityScore = 100,
                            sendType = "immediate"
                        }
                    }
                };

                string jsonPayload = JsonSerializer.Serialize(payload);
                _logger.LogDebug("MailCraft Payload: {Payload}", jsonPayload);

                var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/api/Campaigns/personalized")
                {
                    Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json")
                };

                // Add API Key header
                request.Headers.Add("X-API-KEY", ApiKey);

                var response = await _httpClient.SendAsync(request);
                var responseBody = await response.Content.ReadAsStringAsync();

                _logger.LogDebug("MailCraft Response: Status={Status}, Body={Body}", 
                    response.StatusCode, responseBody);

                response.EnsureSuccessStatusCode();

                // Parse campaign ID from response
                var result = JsonSerializer.Deserialize<JsonElement>(responseBody);
                string? campaignId = null;

                if (result.TryGetProperty("data", out var data) && data.TryGetProperty("campaignId", out var idElement))
                {
                    campaignId = idElement.GetString();
                }
                else if (result.TryGetProperty("campaignId", out idElement))
                {
                    campaignId = idElement.GetString();
                }
                else if (result.TryGetProperty("id", out idElement))
                {
                    campaignId = idElement.GetString();
                }

                if (string.IsNullOrEmpty(campaignId))
                {
                    // Use a generated ID if not returned
                    campaignId = $"mc_{DateTime.Now:yyyyMMddHHmmss}_{recipientEmail.GetHashCode():X}";
                    _logger.LogWarning("Campaign ID not found in response, using generated ID: {CampaignId}", campaignId);
                }

                _logger.LogInformation("Successfully sent MailCraft campaign {CampaignId} to {Email}", 
                    campaignId, recipientEmail);

                return campaignId;
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "Failed to send MailCraft campaign to {Email}", recipientEmail);
                throw new InvalidOperationException($"MailCraft API request failed: {ex.Message}", ex);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error sending MailCraft campaign to {Email}", recipientEmail);
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<List<EmailReplyDto>> GetCampaignRepliesAsync(string campaignId)
        {
            _logger.LogDebug("Fetching replies for MailCraft campaign {CampaignId}", campaignId);

            if (string.IsNullOrEmpty(BaseUrl) || string.IsNullOrEmpty(ApiKey))
            {
                throw new InvalidOperationException("MailCraft configuration is incomplete.");
            }

            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, 
                    $"{BaseUrl}/api/Campaigns/{campaignId}/replies");
                request.Headers.Add("X-API-KEY", ApiKey);

                var response = await _httpClient.SendAsync(request);
                
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Failed to fetch replies for campaign {CampaignId}: {Status}", 
                        campaignId, response.StatusCode);
                    return new List<EmailReplyDto>();
                }

                var responseBody = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<JsonElement>(responseBody);
                
                var replies = new List<EmailReplyDto>();

                // Extract replies array from response
                JsonElement repliesArray;
                if (result.TryGetProperty("data", out var data) && data.TryGetProperty("replies", out repliesArray))
                {
                    // replies nested in data.replies
                }
                else if (result.TryGetProperty("replies", out repliesArray))
                {
                    // replies at root level
                }
                else
                {
                    // No replies found
                    return replies;
                }

                foreach (var reply in repliesArray.EnumerateArray())
                {
                    replies.Add(new EmailReplyDto
                    {
                        ReplyId = reply.GetProperty("replyId").GetString() ?? "",
                        FromEmail = reply.GetProperty("fromEmail").GetString() ?? "",
                        Subject = reply.GetProperty("subject").GetString() ?? "",
                        BodyHtml = reply.GetProperty("bodyHtml").GetString() ?? "",
                        ReceivedAt = reply.GetProperty("receivedAt").GetDateTime()
                    });
                }

                _logger.LogDebug("Fetched {Count} replies for campaign {CampaignId}", replies.Count, campaignId);
                return replies;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching replies for campaign {CampaignId}", campaignId);
                return new List<EmailReplyDto>();
            }
        }
    }
}
