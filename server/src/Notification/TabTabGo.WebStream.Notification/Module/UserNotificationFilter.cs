using System;

namespace TabTabGo.WebStream.Notification.Module
{
    /// <summary>
    /// Filters of the notification search; every filter that is set must match.
    /// </summary>
    public class UserNotificationFilter
    {
        /// <summary>
        /// Free text matched against the event name.
        /// </summary>
        public string? Q { get; set; }
        /// <summary>
        /// Statuses to include (<c>Read</c>, <c>Unread</c>), separated by <c>|</c>.
        /// </summary>
        public string? Status { get; set; }
        /// <summary>
        /// Event names to include, separated by <c>|</c>.
        /// </summary>
        public string? EventsNames { get; set; }  
        /// <summary>
        /// Earliest notification time to include.
        /// </summary>
        public DateTime? NotifiedDateTimeRangeStart { get; set; }
        /// <summary>
        /// Latest notification time to include.
        /// </summary>
        public DateTime? NotifiedDateTimeRangeEnd { get; set; } 
        /// <summary>
        /// Earliest read time to include.
        /// </summary>
        public DateTime? ReadDateRangeStart { get; set; }
        /// <summary>
        /// Latest read time to include.
        /// </summary>
        public DateTime? ReadDateRangeEnd { get; set; }

    }
}
