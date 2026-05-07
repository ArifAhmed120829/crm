using System;
using System.Security.Cryptography;
using System.Text;
using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Application.Services.FileManagement.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Services.FileManagement
{
    /// <summary>
    /// Service for generating and validating signed, time-limited download tokens
    /// </summary>
    public class TokenService : ITokenService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<TokenService> _logger;
        private readonly byte[] _secretKey;

        public TokenService(IConfiguration configuration, ILogger<TokenService> logger)
        {
            _configuration = configuration;
            _logger = logger;

            // Get secret key from configuration
            var secretKeyString = _configuration["FileManagement:TokenSecretKey"];
            if (string.IsNullOrEmpty(secretKeyString))
            {
                // Generate a default secret key for development (NOT for production!)
                _logger.LogWarning("TokenSecretKey not configured. Using generated key (NOT for production!)");
                var keyBytes = new byte[32]; // 256 bits
                using (var rng = RandomNumberGenerator.Create())
                {
                    rng.GetBytes(keyBytes);
                }
                secretKeyString = Convert.ToBase64String(keyBytes);
            }

            _secretKey = Convert.FromBase64String(secretKeyString);
        }

        /// <summary>
        /// Generates a cryptographically signed download token with 15-minute expiry
        /// Token format: {fileId}|{userId}|{expiryUnixTimestamp}|{hmacSignature}
        /// </summary>
        public string GenerateDownloadToken(Guid fileId, Guid userId, DateTime expiry)
        {
            try
            {
                // Convert expiry to Unix timestamp
                var expiryUnixTimestamp = new DateTimeOffset(expiry).ToUnixTimeSeconds();

                // Create payload: fileId|userId|expiryTimestamp
                var payload = $"{fileId}|{userId}|{expiryUnixTimestamp}";

                // Generate HMAC-SHA256 signature
                var signature = GenerateHmacSignature(payload);

                // Combine payload and signature
                var token = $"{payload}|{signature}";

                _logger.LogDebug("Generated download token for FileId: {FileId}, UserId: {UserId}, Expiry: {Expiry}",
                    fileId, userId, expiry);

                return token;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating download token for FileId: {FileId}, UserId: {UserId}",
                    fileId, userId);
                throw;
            }
        }

        /// <summary>
        /// Validates a download token and extracts the data
        /// </summary>
        public DownloadTokenData? ValidateDownloadToken(string token)
        {
            try
            {
                if (string.IsNullOrEmpty(token))
                {
                    _logger.LogWarning("Empty token provided for validation");
                    return null;
                }

                // Split token into parts
                var parts = token.Split('|');
                if (parts.Length != 4)
                {
                    _logger.LogWarning("Invalid token format: expected 4 parts, got {Count}", parts.Length);
                    return null;
                }

                var fileIdString = parts[0];
                var userIdString = parts[1];
                var expiryString = parts[2];
                var providedSignature = parts[3].Replace(' ', '+'); // Handle QueryString space-to-plus transformation base64 issue

                // Parse GUIDs
                if (!Guid.TryParse(fileIdString, out var fileId))
                {
                    _logger.LogWarning("Invalid FileId in token: {FileId}", fileIdString);
                    return null;
                }

                if (!Guid.TryParse(userIdString, out var userId))
                {
                    _logger.LogWarning("Invalid UserId in token: {UserId}", userIdString);
                    return null;
                }

                // Parse expiry timestamp
                if (!long.TryParse(expiryString, out var expiryUnixTimestamp))
                {
                    _logger.LogWarning("Invalid expiry timestamp in token: {Expiry}", expiryString);
                    return null;
                }

                var expiry = DateTimeOffset.FromUnixTimeSeconds(expiryUnixTimestamp).UtcDateTime;

                // Verify signature
                var payload = $"{fileIdString}|{userIdString}|{expiryString}";
                var expectedSignature = GenerateHmacSignature(payload);

                if (providedSignature != expectedSignature)
                {
                    _logger.LogWarning("Invalid token signature for FileId: {FileId}, UserId: {UserId}",
                        fileId, userId);
                    return null;
                }

                // Check if token is expired
                if (DateTime.UtcNow >= expiry)
                {
                    _logger.LogWarning("Expired token for FileId: {FileId}, UserId: {UserId}, Expiry: {Expiry}",
                        fileId, userId, expiry);
                    return null;
                }

                _logger.LogDebug("Successfully validated token for FileId: {FileId}, UserId: {UserId}",
                    fileId, userId);

                return new DownloadTokenData
                {
                    FileId = fileId,
                    UserId = userId,
                    Expiry = expiry
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating download token");
                return null;
            }
        }

        /// <summary>
        /// Generates HMAC-SHA256 signature for the payload
        /// </summary>
        private string GenerateHmacSignature(string payload)
        {
            using var hmac = new HMACSHA256(_secretKey);
            var payloadBytes = Encoding.UTF8.GetBytes(payload);
            var signatureBytes = hmac.ComputeHash(payloadBytes);
            return Convert.ToBase64String(signatureBytes);
        }
    }
}
