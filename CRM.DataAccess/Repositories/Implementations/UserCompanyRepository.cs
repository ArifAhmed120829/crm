using CRM.Core.Models;
using CRM.DataAccess.Data;
using CRM.DataAccess.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CRM.DataAccess.Repositories.Implementations
{
    public class UserCompanyRepository : IUserCompanyRepository
    {
        private readonly AppDbContext _context;

        public UserCompanyRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<UserCompany>> GetUserCompaniesAsync(Guid userId)
        {
            return await _context.UserCompanies
                .Include(uc => uc.Company)
                .Where(uc => uc.UserId == userId && uc.IsActive)
                .OrderByDescending(uc => uc.IsDefault)
                .ThenBy(uc => uc.Company.CompanyName)
                .ToListAsync();
        }

        public async Task<IEnumerable<UserCompany>> GetCompanyUsersAsync(Guid companyId)
        {
            return await _context.UserCompanies
                .Include(uc => uc.User)
                .Where(uc => uc.CompanyId == companyId && uc.IsActive)
                .ToListAsync();
        }

        public async Task<UserCompany?> GetUserCompanyAsync(Guid userId, Guid companyId)
        {
            return await _context.UserCompanies
                .Include(uc => uc.Company)
                .FirstOrDefaultAsync(uc => uc.UserId == userId && uc.CompanyId == companyId && uc.IsActive);
        }

        public async Task<UserCompany?> GetDefaultCompanyAsync(Guid userId)
        {
            return await _context.UserCompanies
                .Include(uc => uc.Company)
                .FirstOrDefaultAsync(uc => uc.UserId == userId && uc.IsDefault && uc.IsActive);
        }

        public async Task<UserCompany> CreateAsync(UserCompany userCompany)
        {
            _context.UserCompanies.Add(userCompany);
            await _context.SaveChangesAsync();
            return userCompany;
        }

        public async Task<UserCompany> UpdateAsync(UserCompany userCompany)
        {
            userCompany.DateUpdated = DateTime.UtcNow;
            _context.UserCompanies.Update(userCompany);
            await _context.SaveChangesAsync();
            return userCompany;
        }

        public async Task<bool> SetDefaultCompanyAsync(Guid userId, Guid companyId)
        {
            // Remove default flag from all user's companies
            var userCompanies = await _context.UserCompanies
                .Where(uc => uc.UserId == userId)
                .ToListAsync();

            foreach (var uc in userCompanies)
            {
                uc.IsDefault = uc.CompanyId == companyId;
                uc.DateUpdated = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteAsync(Guid id)
        {
            var userCompany = await _context.UserCompanies.FindAsync(id);
            if (userCompany == null) return false;

            userCompany.IsActive = false;
            userCompany.DateUpdated = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UserHasAccessToCompanyAsync(Guid userId, Guid companyId)
        {
            return await _context.UserCompanies
                .AnyAsync(uc => uc.UserId == userId && uc.CompanyId == companyId && uc.IsActive);
        }
    }
}
