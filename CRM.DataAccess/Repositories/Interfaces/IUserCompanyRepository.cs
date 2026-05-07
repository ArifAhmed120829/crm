using CRM.Core.Models;

namespace CRM.DataAccess.Repositories.Interfaces
{
    public interface IUserCompanyRepository
    {
        Task<IEnumerable<UserCompany>> GetUserCompaniesAsync(Guid userId);
        Task<IEnumerable<UserCompany>> GetCompanyUsersAsync(Guid companyId);
        Task<UserCompany?> GetUserCompanyAsync(Guid userId, Guid companyId);
        Task<UserCompany?> GetDefaultCompanyAsync(Guid userId);
        Task<UserCompany> CreateAsync(UserCompany userCompany);
        Task<UserCompany> UpdateAsync(UserCompany userCompany);
        Task<bool> SetDefaultCompanyAsync(Guid userId, Guid companyId);
        Task<bool> DeleteAsync(Guid id);
        Task<bool> UserHasAccessToCompanyAsync(Guid userId, Guid companyId);
    }
}
