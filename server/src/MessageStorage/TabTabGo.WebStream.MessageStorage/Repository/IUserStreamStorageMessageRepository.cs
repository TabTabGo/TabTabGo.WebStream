using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using TabTabGo.Core.Models;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.MessageStorage.Repository
{
    /// <summary>
    /// Reads and writes the recipients of stored messages.
    /// </summary>
    public interface IUserStreamStorageMessageRepository: TabTabGo.Core.Data.IGenericRepository<UserWebStreamStorageMessage, Guid>
    { 
        /// <summary>
        /// The recipient rows that already exist for this message among these users. Implementations should answer with one
        /// query; the default implementation asks one user after the other.
        /// </summary>
        async Task<List<UserWebStreamStorageMessage>> GetByMessageAndUsersAsync(Guid messageId, IEnumerable<UserIdData> users, CancellationToken cancellationToken = default)
        {
            var found = new List<UserWebStreamStorageMessage>();
            foreach (var user in users)
            {
                var row = await GetByUserIdAndNotificationIdAsync(user, messageId, cancellationToken);
                if (row is not null)
                {
                    found.Add(row);
                }
            }

            return found;
        }

        /// <summary>
        /// Gets the rows of the user.
        /// </summary>
        Task<List<UserWebStreamStorageMessage>> GetByUserIdAsync(UserIdData userId, CancellationToken cancellationToken = default);
        /// <summary>
        /// Gets the rows of the user.
        /// </summary>
        List<UserWebStreamStorageMessage> GetByUserId(UserIdData userId);
        /// <summary>
        /// Gets the row of the user for the notification message, or <c>null</c> when the user has none.
        /// </summary>
        Task<UserWebStreamStorageMessage?> GetByUserIdAndNotificationIdAsync(UserIdData userId, Guid notificationId, CancellationToken cancellationToken = default);
        /// <summary>
        /// Gets the row of the user for the notification message, or <c>null</c> when the user has none.
        /// </summary>
        UserWebStreamStorageMessage? GetByUserIdAndNotificationId(UserIdData userId, Guid notificationId);  
        /// <summary>
        /// Gets one page of the rows that match every criterion, in the given order.
        /// </summary>
        Task<PageList<UserWebStreamStorageMessage>> GetPageListAsync(List<Expression<Func<UserWebStreamStorageMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize,int pageNumber, CancellationToken cancellationToken = default);
        /// <summary>
        /// Gets one page of the rows that match every criterion, in the given order.
        /// </summary>
        PageList<UserWebStreamStorageMessage> GetPageList(List<Expression<Func<UserWebStreamStorageMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber); 
    }
}
