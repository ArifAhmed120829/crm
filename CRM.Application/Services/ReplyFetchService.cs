using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CRM.Application.DTOs;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Services
{
    /// <summary>
    /// Background service that periodically fetches email replies from MailCraft
    /// and creates EmailActivity records for them in the CRM system.
    /// </summary>
    public class ReplyFetchService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<ReplyFetchService> _logger;
        private readonly IConfiguration _configuration;

        public ReplyFetchService(
            IServiceProvider serviceProvider,
            ILogger<ReplyFetchService> logger,
            IConfiguration configuration)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
            _configuration = configuration;
        }

        /// <summary>
        /// Executes the background service, periodically fetching replies from MailCraft
        /// </summary>
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Read interval from configuration (default 5 minutes)
            var intervalMinutes = _configuration.GetValue<int>("MailCraft:ReplyFetchIntervalMinutes", 5);
            
            _logger.LogInformation(
                "ReplyFetchService started. Will fetch replies every {IntervalMinutes} minutes.",
                intervalMinutes);

            // Wait a bit before first execution to allow application to fully start
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await FetchRepliesAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while fetching MailCraft replies");
                    // Continue execution despite error
                }

                // Wait for the configured interval before next execution
                await Task.Delay(TimeSpan.FromMinutes(intervalMinutes), stoppingToken);
            }

            _logger.LogInformation("ReplyFetchService stopped.");
        }

        /// <summary>
        /// Fetches replies from MailCraft for all campaigns and creates EmailActivity records
        /// </summary>
        private async Task FetchRepliesAsync()
        {
            _logger.LogDebug("Starting reply fetch cycle");

            // Create a service scope to resolve scoped services
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var mailCraftService = scope.ServiceProvider.GetRequiredService<IMailCraftService>();

            // Query EmailActivities for records with non-null MailCraftCampaignId
            var campaigns = await context.EmailActivities
                .Where(e => e.MailCraftCampaignId != null && !e.IsDeleted)
                .Select(e => new
                {
                    e.Id,
                    e.MailCraftCampaignId,
                    e.LeadId,
                    e.CompanyId
                })
                .Distinct()
                .ToListAsync();

            _logger.LogDebug("Found {CampaignCount} campaigns to check for replies", campaigns.Count);

            var totalRepliesProcessed = 0;

            // Loop through each campaign
            foreach (var campaign in campaigns)
            {
                try
                {
                    // Call GetCampaignRepliesAsync for each campaign ID
                    var replies = await mailCraftService.GetCampaignRepliesAsync(campaign.MailCraftCampaignId!);

                    if (replies.Count == 0)
                    {
                        continue;
                    }

                    _logger.LogDebug(
                        "Found {ReplyCount} replies for campaign {CampaignId}",
                        replies.Count,
                        campaign.MailCraftCampaignId);

                    // Process each reply
                    foreach (var reply in replies)
                    {
                        try
                        {
                            // Check if MailCraftReplyId already exists in database
                            var exists = await context.EmailActivities
                                .AnyAsync(e => e.MailCraftReplyId == reply.ReplyId);

                            if (exists)
                            {
                                _logger.LogDebug(
                                    "Reply {ReplyId} already exists, skipping",
                                    reply.ReplyId);
                                continue;
                            }

                            // Create new EmailActivity with IsReply=true
                            var replyActivity = new EmailActivity
                            {
                                Id = Guid.NewGuid(),
                                LeadId = campaign.LeadId,
                                CompanyId = campaign.CompanyId,
                                Subject = reply.Subject,
                                BodyHtml = reply.BodyHtml,
                                Recipients = reply.FromEmail,
                                IsReply = true,
                                MailCraftReplyId = reply.ReplyId,
                                DateAdded = reply.ReceivedAt,
                                IsActive = true,
                                IsDeleted = false
                            };

                            context.EmailActivities.Add(replyActivity);
                            totalRepliesProcessed++;

                            _logger.LogInformation(
                                "Created EmailActivity for reply {ReplyId} from {FromEmail} for Lead {LeadId}",
                                reply.ReplyId,
                                reply.FromEmail,
                                campaign.LeadId);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(
                                ex,
                                "Error processing reply {ReplyId} for campaign {CampaignId}",
                                reply.ReplyId,
                                campaign.MailCraftCampaignId);
                            // Continue with next reply
                        }
                    }

                    // Save changes to database after processing all replies for this campaign
                    await context.SaveChangesAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Error fetching replies for campaign {CampaignId}",
                        campaign.MailCraftCampaignId);
                    // Continue with next campaign
                }
            }

            if (totalRepliesProcessed > 0)
            {
                _logger.LogInformation(
                    "Reply fetch cycle completed. Processed {TotalReplies} new replies.",
                    totalRepliesProcessed);
            }
            else
            {
                _logger.LogDebug("Reply fetch cycle completed. No new replies found.");
            }
        }
    }
}
