using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.DataAccess.Repositories.Implementations
{
    public class AccountRepository : IAccountRepository
    {
        private readonly AppDbContext _context;

        public AccountRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Account>> GetAllAsync()
        {
            return await _context.Accounts
                .Include(a => a.Product)
                .Include(a => a.ClientCompany)
                .Where(a => !a.IsDeleted)
                .ToListAsync();
        }

        public async Task<Account?> GetByIdAsync(Guid id)
        {
            return await _context.Accounts
                .Include(a => a.Product)
                .Include(a => a.ClientCompany)
                .FirstOrDefaultAsync(a => a.Id == id && !a.IsDeleted);
        }

        public async Task<Account> CreateAsync(Account account)
        {
            account.DateAdded = DateTime.UtcNow;
            account.DateUpdated = DateTime.UtcNow;
            account.IsActive = true;
            account.IsDeleted = false;

            _context.Accounts.Add(account);
            await _context.SaveChangesAsync();
            return account;
        }

        public async Task UpdateAsync(Account account)
        {
            account.DateUpdated = DateTime.UtcNow;
            _context.Accounts.Update(account);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var account = await GetByIdAsync(id);
            if (account != null)
            {
                account.IsDeleted = true;
                account.DateDeleted = DateTime.UtcNow;
                await UpdateAsync(account);
            }
        }
    }
}
