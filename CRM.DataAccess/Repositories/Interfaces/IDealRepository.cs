using CRM.Core.Models;

namespace CRM.DataAccess.Repositories
{
    public interface IDealRepository
    {
        Task<IEnumerable<Deal>> GetAllAsync();
        Task<Deal?> GetByIdAsync(Guid id);
        Task<Deal> CreateAsync(Deal deal);
        Task<Deal> UpdateAsync(Deal deal);
        Task<bool> DeleteAsync(Guid id);
        Task<bool> ExistsAsync(Guid id);
    }
}
