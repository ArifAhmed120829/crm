using System;

namespace CRM.Application.Services.FileManagement.Models
{
    /// <summary>
    /// Data extracted from a validated download token
    /// </summary>
    public class DownloadTokenData
    {
        /// <summary>
        /// File ID
        /// </summary>
        public Guid FileId { get; set; }

        /// <summary>
        /// User ID
        /// </summary>
        public Guid UserId { get; set; }

        /// <summary>
        /// Token expiration timestamp
        /// </summary>
        public DateTime Expiry { get; set; }

        /// <summary>
        /// Whether the token is valid (not expired)
        /// </summary>
        public bool IsValid => DateTime.UtcNow < Expiry;
    }
}
