using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.DTOs;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Repository;
using TabTabGo.WebStream.Notification.Services;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.NotificationStorage.Services
{
    /// <summary>
    ///   send messages to user and store in notification database
    /// </summary>
    public class SendNotificationService(
        IPushEvent pushEvent,
        INotificationUnitOfWork unitOfWork,
        INotificationRepository notifications,
        INotificationUserRepository users,
        TimeProvider timeProvider)
        : ISendNotification
    {
        /// <inheritdoc/>
        public async Task SendNotification(IEnumerable<UserIdData> userIds, object data,
            CancellationToken cancellationToken = default)
        {
            var recipients = userIds?.Distinct().ToList() ?? [];
            if (recipients.Count == 0)
            {
                return;
            }

            await Send(recipients, data, cancellationToken);
        }

        /// <inheritdoc/>
        public Task SendNotification(UserIdData userId, object data, CancellationToken cancellationToken = default) =>
            userId is null ? Task.CompletedTask : Send([userId], data, cancellationToken);

        // persist first (one save), then push: a client never receives an id that was not saved (WS-64)
        private async Task Send(List<UserIdData> recipients, object data, CancellationToken cancellationToken)
        {
            var currentDateTime = timeProvider.GetUtcNow().UtcDateTime;
            var notification = new NotificationMessage
            {
                Id = Guid.NewGuid(),
                Message = data,
                EventName = nameof(SendNotification),
            };

            await notifications.InsertAsync(notification, cancellationToken);
            foreach (var recipient in recipients)
            {
                await users.InsertAsync(
                    new NotificationUser
                    {
                        NotifiedDateTime = currentDateTime,
                        NotificationMessageId = notification.Id,
                        UserId = recipient.UserId,
                        TenantId = recipient.TenantId,
                    },
                    cancellationToken);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);

            var message = new WebStreamMessage(nameof(SendNotification), NotificationMessageDto.Map(notification, currentDateTime));
            if (recipients.Count == 1)
            {
                await pushEvent.PushToUserAsync(recipients[0], message, cancellationToken);
            }
            else
            {
                await pushEvent.PushToUserAsync(recipients, message, cancellationToken);
            }
        }
    }
}
