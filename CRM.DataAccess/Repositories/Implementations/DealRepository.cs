using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.DataAccess.Repositories
{
    public class DealRepository : IDealRepository
    {
        private readonly AppDbContext _context;

        public DealRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Deal>> GetAllAsync()
        {
            var deals = await _context.Deals
                .Include(d => d.Pipelines)
                .Include(d => d.Product)
                .Include(d => d.Lead)
                .Include(d => d.ClientCompany)
                .OrderByDescending(d => d.DateAdded)
                .ToListAsync();
            
            return deals;
        }

        public async Task<Deal?> GetByIdAsync(Guid id)
        {
            var deal = await _context.Deals
                .Include(d => d.Pipelines)
                .Include(d => d.Product)
                .Include(d => d.Lead)
                .Include(d => d.ClientCompany)
                .FirstOrDefaultAsync(d => d.Id == id);
            
            return deal;
        }

        public async Task<Deal> CreateAsync(Deal deal)
        {
            deal.Id = Guid.NewGuid();
            deal.DateAdded = DateTime.UtcNow;
            deal.DateUpdated = DateTime.UtcNow;

            _context.Deals.Add(deal);
            await _context.SaveChangesAsync();
            
            return deal;
        }

        public async Task<Deal> UpdateAsync(Deal deal)
        {
            deal.DateUpdated = DateTime.UtcNow;
            
            _context.Deals.Update(deal);
            await _context.SaveChangesAsync();
            
            return deal;
        }

        public async Task<bool> DeleteAsync(Guid id)
        {
            var deal = await _context.Deals.FindAsync(id);
            if (deal == null)
                return false;

            _context.Deals.Remove(deal);
            await _context.SaveChangesAsync();
            
            return true;
        }

        public async Task<bool> ExistsAsync(Guid id)
        {
            return await _context.Deals.AnyAsync(d => d.Id == id);
        }
    }
}
