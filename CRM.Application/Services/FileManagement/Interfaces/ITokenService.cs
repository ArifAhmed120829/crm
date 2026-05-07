using System;
using CRM.Application.Services.FileManagement.Models;

namespace CRM.Application.Services.FileManagement.Interfaces
{
    /// <summary>
    /// Service for generating and validating signed, time-limited download tokens
    /// </summary>
    public interface ITokenService
    {
        /// <summary>
        /// Generates a cryptographically signed download token with 15-minute expiry
        /// </summary>
        /// <param name="fileId">File ID</param>
        /// <param name="userId">User ID</param>
        /// <param name="expiry">Token expiration time</param>
        /// <returns>Signed token string</returns>
        string GenerateDownloadToken(Guid fileId, Guid userId, DateTime expiry);

        /// <summary>
        /// Validates a download token and extracts the data
        /// </summary>
        /// <param name="token">Token to validate</param>
        /// <returns>Token data if valid, null if invalid</returns>
        DownloadTokenData? ValidateDownloadToken(string token);
    }
}
