using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.DataAccess.Repositories
{
    public class ClientCompanyRepository : IClientCompanyRepository
    {
        private readonly AppDbContext _context;

        public ClientCompanyRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<ClientCompany>> GetAllAsync()
        {
            return await _context.ClientCompanies
                .AsNoTracking() // Disable change tracking for read-only operation
                .Where(c => !c.IsDeleted)
                .OrderByDescending(c => c.DateAdded)
                .ToListAsync();
        }

        public async Task<ClientCompany?> GetByIdAsync(Guid id)
        {
            return await _context.ClientCompanies
                .FirstOrDefaultAsync(c => c.Id == id);
        }

        public async Task<ClientCompany> CreateAsync(ClientCompany company)
        {
            company.Id = Guid.NewGuid();
            company.DateAdded = DateTime.UtcNow;
            company.DateUpdated = DateTime.UtcNow;
            company.IsActive = true;
            company.IsDeleted = false;
            
            // WORKAROUND: If CompanyId is not provided, use the first available company
            // or create a default one
            if (company.CompanyId == Guid.Empty)
            {
                var firstCompany = await _context.Companies.FirstOrDefaultAsync();
                if (firstCompany != null)
                {
                    company.CompanyId = firstCompany.Id;
                }
                else
                {
                    // Create a default company if none exists
                    var defaultCompany = new Company
                    {
                        Id = Guid.NewGuid(),
                        CompanyName = "Default Company",
                        IsActive = true,
                        IsDeleted = false,
                        DateAdded = DateTime.UtcNow,
                        DateUpdated = DateTime.UtcNow
                    };
                    _context.Companies.Add(defaultCompany);
                    await _context.SaveChangesAsync();
                    company.CompanyId = defaultCompany.Id;
                }
            }
            
            _context.ClientCompanies.Add(company);
            await _context.SaveChangesAsync();
            return company;
        }

        public async Task<ClientCompany> UpdateAsync(ClientCompany company)
        {
            company.DateUpdated = DateTime.UtcNow;
            _context.ClientCompanies.Update(company);
            await _context.SaveChangesAsync();
            return company;
        }

        public async Task<bool> DeleteAsync(Guid id)
        {
            var company = await GetByIdAsync(id);
            if (company == null) return false;

            _context.ClientCompanies.Remove(company);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> ExistsAsync(Guid id)
        {
            return await _context.ClientCompanies.AnyAsync(c => c.Id == id);
        }
    }
}
