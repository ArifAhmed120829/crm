using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.DataAccess.Repositories
{
    public class PreScanLeadRepository : IPreScanLeadRepository
    {
        private readonly AppDbContext _context;

        public PreScanLeadRepository(AppDbContext context)
        {
            _context = context;
        }

       // Change 'Task' to 'Task<bool>'
        public async Task<bool> AddAsync(PreScanLead lead)
        {
            _context.PreScanLeads.Add(lead);
            return await _context.SaveChangesAsync() > 0;
        }
        public async Task<PreScanLead?> GetByIdAsync(Guid id)
        {
            return await _context.PreScanLeads
                .FirstOrDefaultAsync(l => l.Id == id && !l.IsDeleted);
        }

        public async Task<IEnumerable<PreScanLead>> GetByCampaignIdAsync(Guid campaignId)
        {
            return await _context.PreScanLeads
                .Where(l => l.CampaignId == campaignId && !l.IsDeleted)
                .ToListAsync();
        }

        public async Task<bool> UpdateAsync(PreScanLead lead)
        {
            lead.DateUpdated = DateTime.UtcNow;
            _context.PreScanLeads.Update(lead);
            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> DeleteAsync(Guid id)
        {
            var lead = await _context.PreScanLeads.FindAsync(id);
            if (lead == null) return false;

            lead.IsDeleted = true;
            lead.DateUpdated = DateTime.UtcNow;
            
            _context.PreScanLeads.Update(lead); // Explicitly track the change
            return await _context.SaveChangesAsync() > 0;
        }
    }
}