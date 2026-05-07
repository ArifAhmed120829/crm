using CRM.Core.Models;

namespace CRM.DataAccess.Repositories
{
    public interface IPreScanLeadRepository
    {
        Task<PreScanLead?> GetByIdAsync(Guid id);
        Task<IEnumerable<PreScanLead>> GetByCampaignIdAsync(Guid campaignId);
        Task<bool> UpdateAsync(PreScanLead lead);
        Task<bool> DeleteAsync(Guid id);
        Task<bool> AddAsync(PreScanLead lead);
    }
}