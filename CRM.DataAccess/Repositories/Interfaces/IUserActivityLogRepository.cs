using CRM.Core.Models;

namespace CRM.DataAccess.Repositories.Interfaces
{
    public interface IUserActivityLogRepository
    {
        Task AddAsync(UserActivityLog log);
        Task<IEnumerable<UserActivityLog>> GetByActorUserIdAsync(Guid actorUserId, Guid companyId);
        Task<IEnumerable<UserActivityLog>> GetByCompanyIdAsync(Guid companyId, int take = 200);
    }
}
