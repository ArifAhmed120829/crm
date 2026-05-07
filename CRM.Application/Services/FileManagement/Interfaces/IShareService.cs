using CRM.Application.Services.FileManagement.DTOs;

namespace CRM.Application.Services.FileManagement.Interfaces;

public interface IShareService
{
    Task<bool> ShareFileAsync(ShareFileRequest request, string sharedByUserId);
    Task<List<FileShareDto>> GetSharedWithMeAsync(string userId, Guid companyId);
    Task<List<FileShareDto>> GetFileSharesAsync(Guid fileId, string userId);
    Task<bool> RevokeShareAsync(Guid shareId, string userId);
    Task<List<ExternalShareDto>> ShareExternalAsync(ExternalShareRequest request, string sharedByUserId);
    Task<ExternalShareDto> GenerateLinkShareAsync(Guid fileId, int expirationDays, string sharedByUserId);
    Task<LinkAccessResult> ValidateLinkAccessAsync(string token);
    Task<int> GetUnviewedSharedCountAsync(string userId);
    Task MarkShareViewedAsync(Guid shareId, string userId);
    Task MarkAllSharesViewedAsync(string userId);
}
