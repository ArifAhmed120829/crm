using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.DataAccess.Repositories.Implementations
{
    public class UserRepository : IUserRepository
    {
        private readonly AppDbContext _context;

        public UserRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<User>> GetAllAsync()
        {
            return await _context.Users
                .Include(u => u.Company)
                .Where(u => !u.IsDeleted)
                .OrderByDescending(u => u.DateAdded)
                .ToListAsync();
        }

        public async Task<IEnumerable<User>> GetByCompanyIdAsync(Guid companyId)
        {
            // Get users via multi-company UserCompany join table
            var usersFromUserCompany = await _context.UserCompanies
                .Include(uc => uc.User)
                .ThenInclude(u => u.Company)
                .Where(uc => uc.CompanyId == companyId && uc.IsActive && !uc.User.IsDeleted)
                .Select(uc => uc.User)
                .ToListAsync();

            // Get users via legacy direct CompanyId on User
            var usersFromDirect = await _context.Users
                .Include(u => u.Company)
                .Where(u => !u.IsDeleted && u.CompanyId == companyId)
                .ToListAsync();

            // Merge both, deduplicate by Id, order by DateAdded descending
            return usersFromUserCompany
                .Union(usersFromDirect, new UserIdComparer())
                .OrderByDescending(u => u.DateAdded)
                .ToList();
        }

        public async Task<User?> GetByIdAsync(Guid id)
        {
            return await _context.Users
                .Include(u => u.Company)
                .FirstOrDefaultAsync(u => u.Id == id && !u.IsDeleted);
        }

        public async Task<User> CreateAsync(User user)
        {
            user.Id = Guid.NewGuid();
            user.DateAdded = DateTime.UtcNow;
            user.DateUpdated = DateTime.UtcNow;
            user.IsDeleted = false;
            user.IsActive = true;
            
            // Normalize email to lowercase for consistency
            if (!string.IsNullOrEmpty(user.ContactEmail))
            {
                user.ContactEmail = user.ContactEmail.ToLower();
            }

            _context.Users.Add(user);
            await _context.SaveChangesAsync();
            return user;
        }

        public async Task<User> UpdateAsync(User user)
        {
            user.DateUpdated = DateTime.UtcNow;
            
            // Normalize email to lowercase for consistency
            if (!string.IsNullOrEmpty(user.ContactEmail))
            {
                user.ContactEmail = user.ContactEmail.ToLower();
            }
            
            _context.Users.Update(user);
            await _context.SaveChangesAsync();
            return user;
        }

        public async Task<bool> DeleteAsync(Guid id)
        {
            var user = await GetByIdAsync(id);
            if (user == null)
                return false;

            user.IsDeleted = true;
            user.DateUpdated = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> IsEmailUniqueAsync(string email, Guid companyId, Guid? excludeId = null)
        {
            // Email must be globally unique, not just within a company
            var query = _context.Users.Where(u => !u.IsDeleted && u.ContactEmail.ToLower() == email.ToLower());
            
            if (excludeId.HasValue)
            {
                query = query.Where(u => u.Id != excludeId.Value);
            }

            return !await query.AnyAsync();
        }

        public async Task<User?> GetByEmailAsync(string email, Guid companyId)
        {
            return await _context.Users
                .Include(u => u.Company)
                .FirstOrDefaultAsync(u => !u.IsDeleted && u.ContactEmail.ToLower() == email.ToLower() && u.CompanyId == companyId);
        }

        public async Task<User?> GetByEmailGlobalAsync(string email)
        {
            return await _context.Users
                .Include(u => u.Company)
                .FirstOrDefaultAsync(u => !u.IsDeleted && u.ContactEmail.ToLower() == email.ToLower());
        }

        public async Task<User?> ValidateUserAsync(string email, string passwordHash, Guid companyId)
        {
            return await _context.Users
                .Include(u => u.Company)
                .FirstOrDefaultAsync(u => !u.IsDeleted && 
                                         u.ContactEmail.ToLower() == email.ToLower() && 
                                         u.CompanyId == companyId &&
                                         u.IsActive);
        }

        public async Task<bool> EmailExistsAsync(string email)
        {
            return await _context.Users
                .AnyAsync(u => !u.IsDeleted && u.ContactEmail.ToLower() == email.ToLower());
        }
    }

    internal class UserIdComparer : IEqualityComparer<User>
    {
        public bool Equals(User? x, User? y) => x?.Id == y?.Id;
        public int GetHashCode(User obj) => obj.Id.GetHashCode();
    }
}
