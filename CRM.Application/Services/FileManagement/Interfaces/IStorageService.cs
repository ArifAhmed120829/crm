using System.Threading.Tasks;

namespace CRM.Application.Services.FileManagement.Interfaces
{
    /// <summary>
    /// Service for managing physical file storage with GUID-based naming
    /// </summary>
    public interface IStorageService
    {
        /// <summary>
        /// Saves encrypted file content to storage with GUID-based filename
        /// </summary>
        /// <param name="encryptedContent">Encrypted file bytes</param>
        /// <param name="originalFileName">Original filename (for extension extraction)</param>
        /// <returns>Stored filename (GUID-based)</returns>
        Task<string> SaveFileAsync(byte[] encryptedContent, string originalFileName);

        /// <summary>
        /// Retrieves encrypted file content from storage
        /// </summary>
        /// <param name="storedFileName">GUID-based stored filename</param>
        /// <returns>Encrypted file bytes</returns>
        Task<byte[]> RetrieveFileAsync(string storedFileName);

        /// <summary>
        /// Permanently deletes a file from storage
        /// </summary>
        /// <param name="storedFileName">GUID-based stored filename</param>
        /// <returns>True if deleted successfully</returns>
        Task<bool> DeleteFileAsync(string storedFileName);

        /// <summary>
        /// Generates a GUID-based filename with extension from original file
        /// </summary>
        /// <param name="originalFileName">Original filename</param>
        /// <returns>GUID-based filename with extension</returns>
        string GenerateStoredFileName(string originalFileName);
    }
}
