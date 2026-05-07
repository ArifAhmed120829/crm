using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.DataAccess.Repositories
{
    public class LeadRepository : ILeadRepository
    {
        private readonly AppDbContext _context;

        public LeadRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Lead>> GetAllAsync()
        {
            var leads = await _context.Leads
                .Include(l => l.LeadProducts)
                .Include(l => l.Campaign)
                .Include(l => l.Pipeline)
                .OrderByDescending(l => l.DateAdded)
                .ToListAsync();
            
            return leads;
        }

        public async Task<Lead?> GetByIdAsync(Guid id)
        {
            var lead = await _context.Leads
                .Include(l => l.LeadProducts)
                .Include(l => l.Campaign)
                .Include(l => l.Pipeline)
                .Include(l => l.MeddicQuestions)
                .Include(l => l.WhyQuestions)
                .Include(l => l.ProposalDocuments.Where(pd => !pd.IsDeleted))
                .FirstOrDefaultAsync(l => l.Id == id);
            
            return lead;
        }

        public async Task<Lead> CreateAsync(Lead lead)
        {
            lead.Id = Guid.NewGuid();
            lead.DateAdded = DateTime.UtcNow;
            lead.DateUpdated = DateTime.UtcNow;

            _context.Leads.Add(lead);
            await _context.SaveChangesAsync();
            
            return lead;
        }

        public async Task<Lead> UpdateAsync(Lead lead)
        {
            lead.DateUpdated = DateTime.UtcNow;
            
            _context.Leads.Update(lead);
            await _context.SaveChangesAsync();
            
            return lead;
        }

        public async Task<bool> DeleteAsync(Guid id)
        {
            var lead = await _context.Leads.FindAsync(id);
            if (lead == null)
                return false;

            _context.Leads.Remove(lead);
            await _context.SaveChangesAsync();
            
            return true;
        }

        public async Task<bool> ExistsAsync(Guid id)
        {
            return await _context.Leads.AnyAsync(l => l.Id == id);
        }
    }
}
