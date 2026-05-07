using CRM.Core.Models;
using CRM.DataAccess.Data;
using CRM.DataAccess.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CRM.DataAccess.Repositories.Implementations
{
    public class UserActivityLogRepository : IUserActivityLogRepository
    {
        private readonly AppDbContext _context;

        public UserActivityLogRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task AddAsync(UserActivityLog log)
        {
            _context.UserActivityLogs.Add(log);
            await _context.SaveChangesAsync();
        }

        public async Task<IEnumerable<UserActivityLog>> GetByActorUserIdAsync(Guid actorUserId, Guid companyId)
        {
            return await _context.UserActivityLogs
                .Where(l => l.ActorUserId == actorUserId && l.CompanyId == companyId)
                .OrderByDescending(l => l.CreatedAt)
                .Take(200)
                .ToListAsync();
        }

        public async Task<IEnumerable<UserActivityLog>> GetByCompanyIdAsync(Guid companyId, int take = 200)
        {
            return await _context.UserActivityLogs
                .Where(l => l.CompanyId == companyId)
                .OrderByDescending(l => l.CreatedAt)
                .Take(take)
                .ToListAsync();
        }
    }
}
