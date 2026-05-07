using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.DataAccess.Repositories.Implementations
{
    public class CommunicationRepository : ICommunicationRepository
    {
        private readonly AppDbContext _context;

        public CommunicationRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Communication>> GetAllAsync()
        {
            return await _context.Communications
                .Where(c => !c.IsDeleted)
                .OrderByDescending(c => c.DateAdded)
                .ToListAsync();
        }

        public async Task<IEnumerable<Communication>> GetByCompanyIdAsync(Guid companyId)
        {
            return await _context.Communications
                .Where(c => !c.IsDeleted && c.CompanyId == companyId)
                .OrderByDescending(c => c.DateAdded)
                .ToListAsync();
        }

        public async Task<Communication?> GetByIdAsync(Guid id)
        {
            return await _context.Communications
                .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
        }

        public async Task<Communication> CreateAsync(Communication communication)
        {
            communication.Id = Guid.NewGuid();
            communication.DateAdded = DateTime.UtcNow;
            communication.DateUpdated = DateTime.UtcNow;
            communication.IsDeleted = false;

            _context.Communications.Add(communication);
            await _context.SaveChangesAsync();
            return communication;
        }

        public async Task<Communication> UpdateAsync(Communication communication)
        {
            // Ensure all DateTime properties are UTC
            if (communication.DateAdded.HasValue && communication.DateAdded.Value.Kind == DateTimeKind.Unspecified)
            {
                communication.DateAdded = DateTime.SpecifyKind(communication.DateAdded.Value, DateTimeKind.Utc);
            }
            
            if (communication.DateDeleted.HasValue && communication.DateDeleted.Value.Kind == DateTimeKind.Unspecified)
            {
                communication.DateDeleted = DateTime.SpecifyKind(communication.DateDeleted.Value, DateTimeKind.Utc);
            }
            
            communication.DateUpdated = DateTime.UtcNow;
            
            _context.Communications.Update(communication);
            await _context.SaveChangesAsync();
            return communication;
        }

        public async Task<bool> DeleteAsync(Guid id)
        {
            var communication = await GetByIdAsync(id);
            if (communication == null)
                return false;

            // Ensure all DateTime properties are UTC
            if (communication.DateAdded.HasValue && communication.DateAdded.Value.Kind == DateTimeKind.Unspecified)
            {
                communication.DateAdded = DateTime.SpecifyKind(communication.DateAdded.Value, DateTimeKind.Utc);
            }

            communication.IsDeleted = true;
            communication.DateDeleted = DateTime.UtcNow;
            communication.DateUpdated = DateTime.UtcNow;
            
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
