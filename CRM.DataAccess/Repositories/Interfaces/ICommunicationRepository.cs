using CRM.Core.Models;

namespace CRM.DataAccess.Repositories
{
    public interface ICommunicationRepository
    {
        Task<IEnumerable<Communication>> GetAllAsync();
        Task<IEnumerable<Communication>> GetByCompanyIdAsync(Guid companyId);
        Task<Communication?> GetByIdAsync(Guid id);
        Task<Communication> CreateAsync(Communication communication);
        Task<Communication> UpdateAsync(Communication communication);
        Task<bool> DeleteAsync(Guid id);
    }
}
