using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using TabTabGo.Core.Models;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Entities.Enums;

namespace TabTabGo.WebStream.Notification.Repository
{
    /// <summary>
    /// Reads and writes the notifications of users.
    /// </summary>
    public interface INotificationUserRepository: TabTabGo.Core.Data.IGenericRepository<NotificationUser, Guid>
    { 
        /// <summary>
        /// Gets the rows of the user.
        /// </summary>
        Task<List<NotificationUser>> GetByUserIdAsync(UserIdData userId, CancellationToken cancellationToken = default);
        /// <summary>
        /// Gets the rows of the user.
        /// </summary>
        List<NotificationUser> GetByUserId(UserIdData userId);
        /// <summary>
        /// Gets the row of the user for the notification message, or <c>null</c> when the user has none.
        /// </summary>
        Task<NotificationUser?> GetByUserIdAndNotificationIdAsync(UserIdData userId, Guid notificationId,
            CancellationToken cancellationToken = default);
        /// <summary>
        /// Gets the row of the user for the notification message, or <c>null</c> when the user has none.
        /// </summary>
        NotificationUser? GetByUserIdAndNotificationId(UserIdData userId, Guid notificationId);

        /// <summary>
        /// Gets the row of the user with the given row id, or <c>null</c>.
        /// </summary>
        NotificationUser? GetByUserIdAndUserNotificationId(UserIdData userId, Guid userNotificationId);
        /// <summary>
        /// Gets the row of the user with the given row id, or <c>null</c>.
        /// </summary>
        Task<NotificationUser?> GetByUserIdAndUserNotificationId(UserIdData userId, Guid userNotificationId, CancellationToken cancellationToken);
        
        /// <summary>
        /// Gets one page of the rows that match every criterion, in the given order.
        /// </summary>
        Task<PageList<NotificationUser>> GetPageListAsync(List<Expression<Func<NotificationUser, bool>>> criteria, string? orderBy, bool isDesc, int pageSize,int pageNumber, CancellationToken cancellationToken = default);
        /// <summary>
        /// Gets one page of the rows that match every criterion, in the given order.
        /// </summary>
        PageList<NotificationUser> GetPageList(List<Expression<Func<NotificationUser, bool>>> criteria, string? orderBy, bool isDesc, int pageSize, int pageNumber);
        /// <summary>
        /// Marks every unread notification of the user as read at the given time.
        /// </summary>
        void UpdateAllUnreadNotifications(UserIdData userId, NotificationUserStatus read, DateTime utcNow);
        /// <summary>
        /// Marks every unread notification of the user as read at the given time.
        /// </summary>
        Task UpdateAllUnreadNotificationsAsync(UserIdData userId, NotificationUserStatus read, DateTime utcNow);

        /// <summary>
        /// Marks every unread notification of the user as read. The default implementation delegates to the overload without
        /// a token, so a repository written before this member keeps working; override it to observe the token.
        /// </summary>
        Task UpdateAllUnreadNotificationsAsync(UserIdData userId, NotificationUserStatus read, DateTime utcNow, CancellationToken cancellationToken) =>
            UpdateAllUnreadNotificationsAsync(userId, read, utcNow);
    }
}
