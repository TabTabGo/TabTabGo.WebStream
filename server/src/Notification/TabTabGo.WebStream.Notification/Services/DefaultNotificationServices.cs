using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using TabTabGo.Core.Models;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Entities.Enums;
using TabTabGo.WebStream.Notification.Module;
using TabTabGo.WebStream.Notification.Repository;

namespace TabTabGo.WebStream.Notification.Services
{
    /// <summary>
    /// The notification inbox of one user: search with filters, paging and a fixed list of sort keys, mark one or all as read.
    /// A page never exceeds <see cref="NotificationOptions.MaxPageSize"/>; an unknown sort key is an
    /// <see cref="ArgumentException"/>.
    /// </summary>
    public class DefaultNotificationServices(
        INotificationUserRepository notificationUserRepository,
        IOptions<NotificationOptions> options,
        TimeProvider timeProvider)
        : INotificationServices<UserIdData>
    {
        // the client names a key, the server maps it to a property: nothing else can be sorted on
        private static readonly Dictionary<string, string> SortKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            ["NotifiedDateTime"] = nameof(NotificationUser.NotifiedDateTime),
            ["ReadDateTime"] = nameof(NotificationUser.ReadDateTime),
            ["Status"] = nameof(NotificationUser.Status),
            ["EventName"] = $"{nameof(NotificationUser.NotificationMessage)}.{nameof(NotificationMessage.EventName)}",
            // the DTO's createdDate is the notified time (WS-70), so it sorts on that
            ["CreatedDate"] = nameof(NotificationUser.NotifiedDateTime),
        };

        private static List<Expression<Func<NotificationUser, bool>>> GetNotificationUserCriteria(UserNotificationFilter? filters)
        {
            var criteria = new List<Expression<Func<NotificationUser, bool>>>();
            if (filters is null)
            {
                return criteria;
            }

            if (!string.IsNullOrEmpty(filters.Q))
            {
                var q = filters.Q.ToLowerInvariant();
                criteria.Add(s => s.NotificationMessage.EventName.ToLower().Contains(q));
            }

            if (!string.IsNullOrEmpty(filters.EventsNames))
            {
                var names = filters.EventsNames.ToLowerInvariant().Split('|').ToList();
                criteria.Add(s => names.Contains(s.NotificationMessage.EventName.ToLower()));
            }

            if (!string.IsNullOrEmpty(filters.Status))
            {
                var statuses = filters.Status.Split('|')
                    .Select(name => Enum.TryParse<NotificationUserStatus>(name, true, out var status) ? (NotificationUserStatus?)status : null)
                    .OfType<NotificationUserStatus>()
                    .ToList();
                criteria.Add(s => statuses.Contains(s.Status));
            }

            if (filters.NotifiedDateTimeRangeStart.HasValue)
            {
                var start = filters.NotifiedDateTimeRangeStart.Value;
                criteria.Add(s => s.NotifiedDateTime >= start);
            }

            if (filters.NotifiedDateTimeRangeEnd.HasValue)
            {
                var end = filters.NotifiedDateTimeRangeEnd.Value;
                criteria.Add(s => s.NotifiedDateTime <= end);
            }

            if (filters.ReadDateRangeStart.HasValue)
            {
                var start = filters.ReadDateRangeStart.Value;
                criteria.Add(s => s.ReadDateTime >= start);
            }

            if (filters.ReadDateRangeEnd.HasValue)
            {
                var end = filters.ReadDateRangeEnd.Value;
                criteria.Add(s => s.ReadDateTime <= end);
            }

            return criteria;
        }

        /// <inheritdoc/>
        public async Task<PageList<NotificationUser>> GetUserNotifications(UserIdData userId,
            UserNotificationFilter filters, TabTabGo.Core.ViewModels.PagingOptionRequest pagingParameters,
            CancellationToken cancellationToken = default)
        {
            var settings = options.Value;
            string sortKey;
            bool isDesc;
            if (string.IsNullOrWhiteSpace(pagingParameters.OrderBy))
            {
                // newest first unless the client asks for an order
                sortKey = SortKeys["NotifiedDateTime"];
                isDesc = true;
            }
            else
            {
                sortKey = SortKeys.TryGetValue(pagingParameters.OrderBy.Trim(), out var mapped)
                    ? mapped
                    : throw new NotificationRequestException(
                        $"orderBy must be one of {string.Join(", ", SortKeys.Keys)}.");
                isDesc = string.Equals(pagingParameters.OrderDirection, "desc", StringComparison.OrdinalIgnoreCase);
            }

            var pageSize = pagingParameters.PageSize < 1 ? settings.DefaultPageSize : Math.Min(pagingParameters.PageSize, settings.MaxPageSize);
            var pageNumber = Math.Max(pagingParameters.Page, 1);

            var criteria = GetNotificationUserCriteria(filters);
            criteria.Add(s => s.UserId == userId.UserId && s.TenantId == userId.TenantId);

            try
            {
                return await notificationUserRepository.GetPageListAsync(criteria, sortKey, isDesc, pageSize, pageNumber, cancellationToken);
            }
            catch (ArgumentOutOfRangeException)
            {
                // the pager refuses an offset that does not fit: the caller asked for a page that does not exist
                throw new NotificationRequestException("The requested page does not exist.");
            }
        }

        /// <inheritdoc/>
        public Task ReadAllNotifications(UserIdData userId, CancellationToken cancellationToken = default) =>
            notificationUserRepository.UpdateAllUnreadNotificationsAsync(
                userId, NotificationUserStatus.Read, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);

        /// <inheritdoc/>
        public Task ReadNotification(NotificationUser notificationUser, CancellationToken cancellationToken = default)
        {
            if (notificationUser.Status == NotificationUserStatus.Read)
            {
                return Task.CompletedTask; // the first read time is kept
            }

            notificationUser.ReadDateTime = timeProvider.GetUtcNow().UtcDateTime;
            notificationUser.Status = NotificationUserStatus.Read;
            return notificationUserRepository.UpdateAsync(notificationUser, cancellationToken);
        }
    }
}
