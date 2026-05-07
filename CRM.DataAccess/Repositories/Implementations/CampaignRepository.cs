using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;



namespace CRM.DataAccess.Repositories
{
    public class CampaignRepository : ICampaignRepository
    {
        private readonly AppDbContext _context;

        public CampaignRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Campaign>> GetAllAsync()
        {
            return await _context.Campaigns
                .Include(c => c.Product)
                .Where(c => !c.IsDeleted)
                .OrderByDescending(c => c.DateAdded)
                .ToListAsync();
        }

        public async Task<Campaign?> GetByIdAsync(Guid id)
        {
            return await _context.Campaigns
                .Include(c => c.Product)
                .Include(c => c.PreScanLeads.Where(psl => !psl.IsDeleted))
                .Include(c => c.Leads.Where(l => !l.IsDeleted))
                .FirstOrDefaultAsync(c => c.Id == id);
        }

        public async Task<Campaign> CreateAsync(Campaign campaign)
        {
            campaign.Id = Guid.NewGuid();
            campaign.DateAdded = DateTime.UtcNow;
            campaign.DateUpdated = DateTime.UtcNow;
            campaign.IsDeleted = false;
            _context.Campaigns.Add(campaign);
            await _context.SaveChangesAsync();
            
            return campaign;
        }

        public async Task<Campaign> UpdateAsync(Campaign campaign)
        {
            campaign.DateUpdated = DateTime.UtcNow;
            
            _context.Campaigns.Update(campaign);
            await _context.SaveChangesAsync();
            
            return campaign;
        }

        public async Task<bool> DeleteAsync(Guid id)
        {
            var campaign = await _context.Campaigns.FindAsync(id);
            if (campaign == null)
                return false;

            // Soft delete: mark as deleted instead of removing from database
            campaign.IsDeleted = true;
            campaign.DateUpdated = DateTime.UtcNow;

            _context.Campaigns.Update(campaign);
            await _context.SaveChangesAsync();
            
            return true;
        }

        public async Task<bool> ExistsAsync(Guid id)
        {
            return await _context.Campaigns
                .Where(c => !c.IsDeleted)
                .AnyAsync(c => c.Id == id);
        }
    }
}
