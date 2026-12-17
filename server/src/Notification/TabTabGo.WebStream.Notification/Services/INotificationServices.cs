using System.Threading;
using System.Threading.Tasks;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Module;

namespace TabTabGo.WebStream.Notification.Services
{
    public interface INotificationServices<in TUserKey>
    {
        Task ReadAllNotifications(TUserKey userKey, CancellationToken cancellationToken = default);
        /// <summary>Marks one notification as read. This changes the tracked entity only: the caller saves.</summary>
        /// <param name="notificationUser">The notification of the user.</param>
        /// <param name="cancellationToken">Cancellation.</param>
        Task ReadNotification(NotificationUser notificationUser, CancellationToken cancellationToken = default);
        Task<TabTabGo.Core.Models.PageList<NotificationUser>> GetUserNotifications(TUserKey userId, UserNotificationFilter filters, TabTabGo.Core.ViewModels.PagingOptionRequest pagingParameters, CancellationToken cancellationToken = default);
    }
}