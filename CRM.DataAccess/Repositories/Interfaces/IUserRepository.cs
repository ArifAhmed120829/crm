using CRM.Core.Models;

namespace CRM.DataAccess.Repositories
{
    public interface IUserRepository
    {
        Task<IEnumerable<User>> GetAllAsync();
        Task<IEnumerable<User>> GetByCompanyIdAsync(Guid companyId);
        Task<User?> GetByIdAsync(Guid id);
        Task<User> CreateAsync(User user);
        Task<User> UpdateAsync(User user);
        Task<bool> DeleteAsync(Guid id);
        Task<bool> IsEmailUniqueAsync(string email, Guid companyId, Guid? excludeId = null);
        
        // Authentication methods
        Task<User?> GetByEmailAsync(string email, Guid companyId);
        Task<User?> GetByEmailGlobalAsync(string email);
        Task<User?> ValidateUserAsync(string email, string passwordHash, Guid companyId);
        Task<bool> EmailExistsAsync(string email);
    }
}
