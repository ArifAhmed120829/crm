using CRM.Core.Models;

namespace CRM.DataAccess.Repositories
{
    public interface IClientCompanyRepository
    {
        Task<IEnumerable<ClientCompany>> GetAllAsync();
        Task<ClientCompany?> GetByIdAsync(Guid id);
        Task<ClientCompany> CreateAsync(ClientCompany company);
        Task<ClientCompany> UpdateAsync(ClientCompany company);
        Task<bool> DeleteAsync(Guid id);
        Task<bool> ExistsAsync(Guid id);
    }
}
