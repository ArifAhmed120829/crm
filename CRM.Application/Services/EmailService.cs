using System.Net;
using System.Net.Mail;
using CRM.Application.DTOs;
using CRM.Core.Models;
using CRM.DataAccess.Data;

namespace CRM.Application.Services
{
    public interface IEmailService
    {
        Task SendWelcomeEmailAsync(string toEmail, string fullName, string loginUrl, string temporaryPassword, Guid? userId = null, Guid? companyId = null);
        Task SendCompanyInvitationEmailAsync(string toEmail, string fullName, string loginUrl, Guid companyId, Guid? userId = null);
        Task SendFileShareEmailAsync(string toEmail, string sharedByName, string fileName, string shareLink, DateTime expiresAt, Guid? userId = null, Guid? companyId = null);
        Task<bool> TrySendWelcomeEmailAsync(string toEmail, string fullName, string loginUrl, string temporaryPassword, Guid? userId = null, Guid? companyId = null);
        Task<EmailSendResult> SendEmailAsync(string toEmail, string subject, string bodyHtml, string? ccEmails = null, Guid? userId = null, Guid? companyId = null);
        Task SendNotificationEmailAsync(string toEmail, string subject, string bodyHtml, Guid? userId = null, Guid? companyId = null);
    }

    public class EmailService : IEmailService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailService> _logger;
        private readonly AppDbContext _db;
        private readonly IMailCraftService? _mailCraftService;

        public EmailService(
            IConfiguration configuration, 
            ILogger<EmailService> logger, 
            AppDbContext db,
            IMailCraftService? mailCraftService = null)
        {
            _configuration = configuration;
            _logger = logger;
            _db = db;
            _mailCraftService = mailCraftService;
        }

        private async Task LogEmailAsync(string emailType, string toEmail, string? toName, string subject, string status, string? errorMessage = null, Guid? userId = null, Guid? companyId = null)
        {
            try
            {
                _db.EmailLogs.Add(new EmailLog
                {
                    EmailType = emailType,
                    ToEmail = toEmail,
                    ToName = toName,
                    Subject = subject,
                    Status = status,
                    ErrorMessage = errorMessage,
                    UserId = userId,
                    CompanyId = companyId,
                    SentAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to write EmailLog entry for {Email}", toEmail);
            }
        }

        public async Task SendWelcomeEmailAsync(string toEmail, string fullName, string loginUrl, string temporaryPassword, Guid? userId = null, Guid? companyId = null)
        {
            const string subject = "Welcome to CRM System - Your Account Details";
            try
            {
                var smtpHost = _configuration["Email:SmtpHost"];
                var smtpPortStr = _configuration["Email:SmtpPort"];
                var smtpUser = _configuration["Email:SmtpUser"];
                var smtpPass = _configuration["Email:SmtpPassword"];
                var fromEmail = _configuration["Email:FromEmail"];
                var fromName = _configuration["Email:FromName"] ?? "CRM System";
                var enableSslStr = _configuration["Email:EnableSSL"];

                if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpUser) || string.IsNullOrEmpty(smtpPass))
                {
                    _logger.LogWarning("SMTP not configured. Welcome email for {Email} not sent. Temp Password: {Password}", toEmail, temporaryPassword);
                    Console.WriteLine($"=== WELCOME EMAIL FOR {toEmail} ===");
                    Console.WriteLine($"Login URL: {loginUrl}");
                    Console.WriteLine($"Email: {toEmail}");
                    Console.WriteLine($"Temporary Password: {temporaryPassword}");
                    Console.WriteLine($"=========================");
                    await LogEmailAsync("WelcomeEmail", toEmail, fullName, subject, "Skipped", "SMTP not configured", userId, companyId);
                    return;
                }

                var smtpPort = int.Parse(smtpPortStr ?? "587");
                var enableSsl = bool.Parse(enableSslStr ?? "true");

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(fromEmail ?? smtpUser, fromName),
                    Subject = "Welcome to CRM System - Your Account Details",
                    Body = $@"
                        <html>
                        <body style='font-family: Arial, sans-serif; padding: 20px; background-color: #f9fafb;'>
                            <div style='max-width: 600px; margin: 0 auto; background-color: white; padding: 30px; border-radius: 8px; box-shadow: 0 2px 4px rgba(0,0,0,0.1);'>
                                <h2 style='color: #111827; margin-bottom: 20px;'>Welcome to CRM System!</h2>
                                <p style='color: #374151; font-size: 16px; line-height: 1.5;'>Hi {fullName},</p>
                                <p style='color: #374151; font-size: 16px; line-height: 1.5;'>Your account has been created successfully. You can now access the CRM system using the credentials below:</p>
                                
                                <div style='background-color: #f3f4f6; padding: 20px; border-radius: 8px; margin: 30px 0;'>
                                    <p style='color: #374151; font-size: 14px; margin: 8px 0;'><strong>Login URL:</strong></p>
                                    <p style='color: #4F46E5; font-size: 14px; margin: 8px 0;'><a href='{loginUrl}' style='color: #4F46E5; text-decoration: none;'>{loginUrl}</a></p>
                                    
                                    <p style='color: #374151; font-size: 14px; margin: 16px 0 8px 0;'><strong>Email:</strong></p>
                                    <p style='color: #111827; font-size: 14px; margin: 8px 0;'>{toEmail}</p>
                                    
                                    <p style='color: #374151; font-size: 14px; margin: 16px 0 8px 0;'><strong>Temporary Password:</strong></p>
                                    <p style='color: #111827; font-size: 18px; font-weight: 600; margin: 8px 0; letter-spacing: 2px;'>{temporaryPassword}</p>
                                </div>
                                
                                <p style='color: #dc2626; font-size: 14px; line-height: 1.5; margin: 20px 0;'><strong>Important:</strong> Please change your password after your first login for security purposes.</p>
                                
                                <p style='color: #6b7280; font-size: 14px; line-height: 1.5;'>If you have any questions or need assistance, please contact your administrator.</p>
                                
                                <hr style='border: none; border-top: 1px solid #e5e7eb; margin: 30px 0;'>
                                <p style='color: #9ca3af; font-size: 12px; text-align: center;'>© 2024 CRM System. All rights reserved.</p>
                            </div>
                        </body>
                        </html>
                    ",
                    IsBodyHtml = true
                };
                mailMessage.To.Add(toEmail);

                using var smtpClient = new SmtpClient(smtpHost, smtpPort)
                {
                    Credentials = new NetworkCredential(smtpUser, smtpPass),
                    EnableSsl = enableSsl
                };

                await smtpClient.SendMailAsync(mailMessage);
                _logger.LogInformation("Welcome email sent successfully to {Email}", toEmail);
                await LogEmailAsync("WelcomeEmail", toEmail, fullName, subject, "Sent", null, userId, companyId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send welcome email to {Email}", toEmail);
                await LogEmailAsync("WelcomeEmail", toEmail, fullName, subject, "Failed", ex.Message, userId, companyId);
                Console.WriteLine($"=== WELCOME EMAIL FOR {toEmail} (Email Failed) ===");
                Console.WriteLine($"Login URL: {loginUrl}");
                Console.WriteLine($"Email: {toEmail}");
                Console.WriteLine($"Temporary Password: {temporaryPassword}");
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine($"=========================");
                throw;
            }
        }

        public async Task<bool> TrySendWelcomeEmailAsync(string toEmail, string fullName, string loginUrl, string temporaryPassword, Guid? userId = null, Guid? companyId = null)
        {
            try
            {
                await SendWelcomeEmailAsync(toEmail, fullName, loginUrl, temporaryPassword, userId, companyId);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send welcome email to {Email}", toEmail);
                return false;
            }
        }

        public async Task SendCompanyInvitationEmailAsync(string toEmail, string fullName, string loginUrl, Guid companyId, Guid? userId = null)
        {
            const string subject = "You've Been Invited to a New Company - CRM System";
            try
            {
                var smtpHost = _configuration["Email:SmtpHost"];
                var smtpPortStr = _configuration["Email:SmtpPort"];
                var smtpUser = _configuration["Email:SmtpUser"];
                var smtpPass = _configuration["Email:SmtpPassword"];
                var fromEmail = _configuration["Email:FromEmail"];
                var fromName = _configuration["Email:FromName"] ?? "CRM System";
                var enableSslStr = _configuration["Email:EnableSSL"];

                if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpUser) || string.IsNullOrEmpty(smtpPass))
                {
                    _logger.LogWarning("SMTP not configured. Company invitation email for {Email} not sent.", toEmail);
                    Console.WriteLine($"=== COMPANY INVITATION EMAIL FOR {toEmail} ===");
                    Console.WriteLine($"Login URL: {loginUrl}");
                    Console.WriteLine($"Email: {toEmail}");
                    Console.WriteLine($"Company ID: {companyId}");
                    Console.WriteLine($"=========================");
                    await LogEmailAsync("CompanyInvitation", toEmail, fullName, subject, "Skipped", "SMTP not configured", userId, companyId);
                    return;
                }

                var smtpPort = int.Parse(smtpPortStr ?? "587");
                var enableSsl = bool.Parse(enableSslStr ?? "true");

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(fromEmail ?? smtpUser, fromName),
                    Subject = "You've Been Invited to a New Company - CRM System",
                    Body = $@"
                        <html>
                        <body style='font-family: Arial, sans-serif; padding: 20px; background-color: #f9fafb;'>
                            <div style='max-width: 600px; margin: 0 auto; background-color: white; padding: 30px; border-radius: 8px; box-shadow: 0 2px 4px rgba(0,0,0,0.1);'>
                                <h2 style='color: #111827; margin-bottom: 20px;'>New Company Invitation</h2>
                                <p style='color: #374151; font-size: 16px; line-height: 1.5;'>Hi {fullName},</p>
                                <p style='color: #374151; font-size: 16px; line-height: 1.5;'>You've been invited to join a new company in the CRM system. You can now access this company using your existing credentials.</p>
                                
                                <div style='background-color: #f3f4f6; padding: 20px; border-radius: 8px; margin: 30px 0;'>
                                    <p style='color: #374151; font-size: 14px; margin: 8px 0;'><strong>Login URL:</strong></p>
                                    <p style='color: #4F46E5; font-size: 14px; margin: 8px 0;'><a href='{loginUrl}' style='color: #4F46E5; text-decoration: none;'>{loginUrl}</a></p>
                                    
                                    <p style='color: #374151; font-size: 14px; margin: 16px 0 8px 0;'><strong>Your Email:</strong></p>
                                    <p style='color: #111827; font-size: 14px; margin: 8px 0;'>{toEmail}</p>
                                </div>
                                
                                <p style='color: #059669; font-size: 14px; line-height: 1.5; margin: 20px 0;'><strong>Note:</strong> Use your existing password to log in. After logging in, you can switch between companies using the company switch button.</p>
                                
                                <p style='color: #6b7280; font-size: 14px; line-height: 1.5;'>If you have any questions or need assistance, please contact your administrator.</p>
                                
                                <hr style='border: none; border-top: 1px solid #e5e7eb; margin: 30px 0;'>
                                <p style='color: #9ca3af; font-size: 12px; text-align: center;'>© 2024 CRM System. All rights reserved.</p>
                            </div>
                        </body>
                        </html>
                    ",
                    IsBodyHtml = true
                };
                mailMessage.To.Add(toEmail);

                using var smtpClient = new SmtpClient(smtpHost, smtpPort)
                {
                    Credentials = new NetworkCredential(smtpUser, smtpPass),
                    EnableSsl = enableSsl
                };

                await smtpClient.SendMailAsync(mailMessage);
                _logger.LogInformation("Company invitation email sent successfully to {Email}", toEmail);
                await LogEmailAsync("CompanyInvitation", toEmail, fullName, subject, "Sent", null, userId, companyId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send company invitation email to {Email}", toEmail);
                await LogEmailAsync("CompanyInvitation", toEmail, fullName, subject, "Failed", ex.Message, userId, companyId);
                Console.WriteLine($"=== COMPANY INVITATION EMAIL FOR {toEmail} (Email Failed) ===");
                Console.WriteLine($"Login URL: {loginUrl}");
                Console.WriteLine($"Email: {toEmail}");
                Console.WriteLine($"Company ID: {companyId}");
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine($"=========================");
                throw;
            }
        }

        public async Task SendFileShareEmailAsync(string toEmail, string sharedByName, string fileName, string shareLink, DateTime expiresAt, Guid? userId = null, Guid? companyId = null)
        {
            const string subject = "A File has been shared with you";
            try
            {
                var smtpHost = _configuration["Email:SmtpHost"];
                var smtpPortStr = _configuration["Email:SmtpPort"];
                var smtpUser = _configuration["Email:SmtpUser"];
                var smtpPass = _configuration["Email:SmtpPassword"];
                var fromEmail = _configuration["Email:FromEmail"];
                var fromName = _configuration["Email:FromName"] ?? "CRM System";
                var enableSslStr = _configuration["Email:EnableSSL"];

                if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpUser) || string.IsNullOrEmpty(smtpPass))
                {
                    _logger.LogWarning("SMTP not configured. File share email for {Email} not sent.", toEmail);
                    Console.WriteLine($"=== FILE SHARE EMAIL FOR {toEmail} ===");
                    Console.WriteLine($"Shared By: {sharedByName}");
                    Console.WriteLine($"File: {fileName}");
                    Console.WriteLine($"Link: {shareLink}");
                    Console.WriteLine($"Expires: {expiresAt}");
                    Console.WriteLine($"=========================");
                    await LogEmailAsync("FileShare", toEmail, null, subject, "Skipped", "SMTP not configured", userId, companyId);
                    return;
                }

                var smtpPort = int.Parse(smtpPortStr ?? "587");
                var enableSsl = bool.Parse(enableSslStr ?? "true");

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(fromEmail ?? smtpUser, fromName),
                    Subject = subject,
                    Body = $@"
                        <html>
                        <body style='font-family: Arial, sans-serif; padding: 20px; background-color: #f9fafb;'>
                            <div style='max-width: 600px; margin: 0 auto; background-color: white; padding: 30px; border-radius: 8px; box-shadow: 0 2px 4px rgba(0,0,0,0.1);'>
                                <h2 style='color: #111827; margin-bottom: 20px;'>File Shared With You</h2>
                                <p style='color: #374151; font-size: 16px; line-height: 1.5;'>Hello,</p>
                                <p style='color: #374151; font-size: 16px; line-height: 1.5;'><strong>{sharedByName}</strong> has shared a file with you via the CRM System.</p>
                                
                                <div style='background-color: #f3f4f6; padding: 20px; border-radius: 8px; margin: 30px 0; text-align: center;'>
                                    <p style='color: #374151; font-size: 14px; margin-bottom: 12px;'><strong>File Name:</strong></p>
                                    <p style='color: #111827; font-size: 18px; font-weight: 600; margin-bottom: 24px;'>{fileName}</p>
                                    
                                    <a href='{shareLink}' style='display: inline-block; background-color: #111827; color: white; padding: 12px 24px; border-radius: 6px; text-decoration: none; font-weight: 600;'>View Document Online</a>
                                    
                                    <p style='color: #64748b; font-size: 12px; margin-top: 20px;'>
                                        This link is valid until: <strong>{expiresAt:f}</strong>
                                    </p>
                                </div>
                                
                                <p style='color: #6b7280; font-size: 14px; line-height: 1.5;'>You can view this document online directly from the link above without needing to download it.</p>
                                
                                <hr style='border: none; border-top: 1px solid #e5e7eb; margin: 30px 0;'>
                                <p style='color: #9ca3af; font-size: 12px; text-align: center;'>© 2024 CRM System. All rights reserved.</p>
                            </div>
                        </body>
                        </html>
                    ",
                    IsBodyHtml = true
                };
                mailMessage.To.Add(toEmail);

                using var smtpClient = new SmtpClient(smtpHost, smtpPort)
                {
                    Credentials = new NetworkCredential(smtpUser, smtpPass),
                    EnableSsl = enableSsl
                };

                await smtpClient.SendMailAsync(mailMessage);
                _logger.LogInformation("File share email sent successfully to {Email}", toEmail);
                await LogEmailAsync("FileShare", toEmail, null, subject, "Sent", null, userId, companyId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send file share email to {Email}", toEmail);
                await LogEmailAsync("FileShare", toEmail, null, subject, "Failed", ex.Message, userId, companyId);
                throw;
            }
        }
        
        public async Task<EmailSendResult> SendEmailAsync(string toEmail, string subject, string bodyHtml, string? ccEmails = null, Guid? userId = null, Guid? companyId = null)
        {
            // MailCraft API ONLY - No SMTP fallback for user emails
            _logger.LogInformation("=== SendEmailAsync called for {Email} ===", toEmail);
            _logger.LogInformation("MailCraft Service Null? {IsNull}", _mailCraftService == null);
            _logger.LogInformation("MailCraft Configured? {IsConfigured}", IsMailCraftConfigured());
            
            if (!IsMailCraftConfigured())
            {
                var errorMsg = "MailCraft is not configured. Please configure MailCraft:BaseUrl and MailCraft:ApiKey in appsettings.json";
                _logger.LogError("✗ {ErrorMsg}", errorMsg);
                Console.WriteLine($"=== MAILCRAFT NOT CONFIGURED ===");
                Console.WriteLine($"BaseUrl: {_configuration["MailCraft:BaseUrl"] ?? "NULL"}");
                Console.WriteLine($"ApiKey: {(_configuration["MailCraft:ApiKey"] != null ? "SET" : "NULL")}");
                Console.WriteLine($"Service: {(_mailCraftService != null ? "INJECTED" : "NULL")}");
                Console.WriteLine($"================================");
                await LogEmailAsync("GenericEmail", toEmail, null, subject, "Failed", "MailCraft not configured", userId, companyId);
                
                return new EmailSendResult
                {
                    Success = false,
                    UsedMailCraft = false,
                    ErrorMessage = errorMsg
                };
            }

            try
            {
                _logger.LogInformation("✓ Attempting to send email via MailCraft API to {Email}", toEmail);
                Console.WriteLine($"=== SENDING VIA MAILCRAFT API ===");
                Console.WriteLine($"To: {toEmail}");
                Console.WriteLine($"Subject: {subject}");
                Console.WriteLine($"API: {_configuration["MailCraft:BaseUrl"]}/api/Campaigns/personalized");
                Console.WriteLine($"=================================");
                
                var campaignId = await SendViaMailCraftAsync(toEmail, subject, bodyHtml, ccEmails);
                
                _logger.LogInformation("✓ Email sent successfully via MailCraft. Campaign ID: {CampaignId}", campaignId);
                Console.WriteLine($"=== MAILCRAFT SUCCESS ===");
                Console.WriteLine($"Campaign ID: {campaignId}");
                Console.WriteLine($"To: {toEmail}");
                Console.WriteLine($"=========================");
                
                await LogEmailAsync("GenericEmail", toEmail, null, subject, "Sent via MailCraft", null, userId, companyId);
                
                return new EmailSendResult
                {
                    Success = true,
                    MailCraftCampaignId = campaignId,
                    UsedMailCraft = true
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "✗ MailCraft send failed for {Email}. Error: {Error}", toEmail, ex.Message);
                Console.WriteLine($"=== MAILCRAFT API FAILED ===");
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine($"Stack: {ex.StackTrace}");
                Console.WriteLine($"============================");
                
                await LogEmailAsync("GenericEmail", toEmail, null, subject, "Failed", $"MailCraft error: {ex.Message}", userId, companyId);
                
                return new EmailSendResult
                {
                    Success = false,
                    UsedMailCraft = false,
                    ErrorMessage = $"MailCraft API failed: {ex.Message}"
                };
            }
        }

        /// <summary>
        /// Checks if MailCraft is configured and enabled
        /// </summary>
        private bool IsMailCraftConfigured()
        {
            var baseUrl = _configuration["MailCraft:BaseUrl"];
            var apiKey = _configuration["MailCraft:ApiKey"];
            var enabled = _configuration.GetValue<bool>("MailCraft:Enabled", true);

            return _mailCraftService != null 
                && !string.IsNullOrEmpty(baseUrl) 
                && !string.IsNullOrEmpty(apiKey)
                && enabled;
        }

        /// <summary>
        /// Sends email via MailCraft API
        /// </summary>
        private async Task<string> SendViaMailCraftAsync(string toEmail, string subject, string bodyHtml, string? ccEmails)
        {
            if (_mailCraftService == null)
                throw new InvalidOperationException("MailCraft service not available");

            // Extract first email if multiple recipients
            var firstRecipient = toEmail.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault()?.Trim() ?? toEmail;

            // Extract email address from "Name <email@domain.com>" format
            var primaryEmail = ExtractEmailAddress(firstRecipient);
            
            // Extract name from the recipient string
            var (firstName, lastName) = ExtractNameFromRecipient(firstRecipient);

            _logger.LogInformation("Sending email to: {Email}, FirstName: {FirstName}, LastName: {LastName}", 
                primaryEmail, firstName, lastName);

            // Strip HTML to create plain text version
            var bodyText = StripHtml(bodyHtml);

            // Send via MailCraft
            var campaignId = await _mailCraftService.SendPersonalizedCampaignAsync(
                subject,
                bodyHtml,
                bodyText,
                primaryEmail,
                firstName,
                lastName);

            return campaignId;
        }

        /// <summary>
        /// Extracts email address from formats like "Name <email@domain.com>" or "email@domain.com"
        /// </summary>
        private string ExtractEmailAddress(string recipient)
        {
            if (string.IsNullOrWhiteSpace(recipient))
                return "user@example.com";

            // Check if email is in "Name <email@domain.com>" format
            var match = System.Text.RegularExpressions.Regex.Match(recipient, @"<([^>]+)>");
            if (match.Success)
            {
                return match.Groups[1].Value.Trim();
            }

            // Otherwise, assume it's just the email address
            return recipient.Trim();
        }

        /// <summary>
        /// Extracts first and last name from recipient string
        /// </summary>
        private (string firstName, string lastName) ExtractNameFromRecipient(string recipient)
        {
            // Check if recipient is in "Name <email@domain.com>" format
            var match = System.Text.RegularExpressions.Regex.Match(recipient, @"^(.+?)\s*<");
            if (match.Success)
            {
                var fullName = match.Groups[1].Value.Trim();
                var nameParts = fullName.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                
                if (nameParts.Length >= 2)
                {
                    return (nameParts[0], string.Join(" ", nameParts.Skip(1)));
                }
                else if (nameParts.Length == 1)
                {
                    return (nameParts[0], "");
                }
            }

            // Fallback: extract from email address
            var email = ExtractEmailAddress(recipient);
            var emailParts = email.Split('@')[0].Split('.');
            var firstName = emailParts.Length > 0 ? emailParts[0] : "User";
            var lastName = emailParts.Length > 1 ? emailParts[1] : "";
            
            return (firstName, lastName);
        }

        /// <summary>
        /// Strips HTML tags from content to create plain text version
        /// </summary>
        private string StripHtml(string html)
        {
            if (string.IsNullOrEmpty(html))
                return string.Empty;

            // Simple HTML stripping - remove tags
            var text = System.Text.RegularExpressions.Regex.Replace(html, "<.*?>", string.Empty);
            return System.Net.WebUtility.HtmlDecode(text);
        }

        /// <summary>
        /// Sends notification emails via SMTP (for CRM notifications, reminders, summaries)
        /// </summary>
        public async Task SendNotificationEmailAsync(string toEmail, string subject, string bodyHtml, Guid? userId = null, Guid? companyId = null)
        {
            try
            {
                var smtpHost = _configuration["Email:SmtpHost"];
                var smtpPortStr = _configuration["Email:SmtpPort"];
                var smtpUser = _configuration["Email:SmtpUser"];
                var smtpPass = _configuration["Email:SmtpPassword"];
                var fromEmail = _configuration["Email:FromEmail"];
                var fromName = _configuration["Email:FromName"] ?? "CRM System";
                var enableSslStr = _configuration["Email:EnableSSL"];

                if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpUser) || string.IsNullOrEmpty(smtpPass))
                {
                    _logger.LogWarning("SMTP not configured. Notification email for {Email} not sent.", toEmail);
                    Console.WriteLine($"=== NOTIFICATION EMAIL FOR {toEmail} ===");
                    Console.WriteLine($"Subject: {subject}");
                    Console.WriteLine($"SMTP not configured - email skipped");
                    Console.WriteLine($"=========================");
                    await LogEmailAsync("NotificationEmail", toEmail, null, subject, "Skipped", "SMTP not configured", userId, companyId);
                    return;
                }

                var smtpPort = int.Parse(smtpPortStr ?? "587");
                var enableSsl = bool.Parse(enableSslStr ?? "true");

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(fromEmail ?? smtpUser, fromName),
                    Subject = subject,
                    Body = bodyHtml,
                    IsBodyHtml = true
                };
                mailMessage.To.Add(toEmail);

                using var smtpClient = new SmtpClient(smtpHost, smtpPort)
                {
                    Credentials = new NetworkCredential(smtpUser, smtpPass),
                    EnableSsl = enableSsl
                };

                await smtpClient.SendMailAsync(mailMessage);
                _logger.LogInformation("Notification email sent successfully via SMTP to {Email}", toEmail);
                await LogEmailAsync("NotificationEmail", toEmail, null, subject, "Sent via SMTP", null, userId, companyId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send notification email via SMTP to {Email}", toEmail);
                await LogEmailAsync("NotificationEmail", toEmail, null, subject, "Failed", ex.Message, userId, companyId);
                Console.WriteLine($"=== NOTIFICATION EMAIL FOR {toEmail} (SMTP Failed) ===");
                Console.WriteLine($"Subject: {subject}");
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine($"=========================");
                throw;
            }
        }
    }
}
