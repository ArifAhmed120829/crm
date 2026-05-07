using System;
using System.Threading.Tasks;

namespace CRM.Application.Services
{
    /// <summary>
    /// Abstracts the Redis publish step for testability and future transport substitution.
    /// </summary>
    public interface INotificationPublisher
    {
        /// <summary>
        /// Publishes a lightweight {LogId, Type} token to the Redis notification channel.
        /// </summary>
        Task PublishAsync(Guid logId, string type);
    }
}
