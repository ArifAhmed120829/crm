using System;
using System.Threading.Tasks;

namespace CRM.Application.Services
{
    public interface INotificationProcessor
    {
        Task ProcessAsync(Guid logId, string type, string payloadJson);
    }
}
