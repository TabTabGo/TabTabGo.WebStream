using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using TabTabGo.Core.Models;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.Notification.Repository
{
    /// <summary>
    /// Reads and writes notification messages.
    /// </summary>
    public interface INotificationRepository  :TabTabGo.Core.Data.IGenericRepository<Entities.NotificationMessage,Guid>
    { 
        /// <summary>
        /// Gets the rows of the user.
        /// </summary>
        List<Entities.NotificationMessage> GetByUserId(UserIdData userId);   
        /// <summary>
        /// Gets the rows of the user.
        /// </summary>
        Task<List<Entities.NotificationMessage>> GetByUserIdAsync(UserIdData userId, CancellationToken cancellationToken = default);  
        /// <summary>
        /// Gets one page of the rows that match every criterion, in the given order.
        /// </summary>
        Task<PageList<Entities.NotificationMessage>> GetPageListAsync(List<Expression<Func<Entities.NotificationMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber, CancellationToken cancellationToken = default);
        /// <summary>
        /// Gets one page of the rows that match every criterion, in the given order.
        /// </summary>
        PageList<Entities.NotificationMessage> GetPageList(List<Expression<Func<Entities.NotificationMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber); 
    }
}
