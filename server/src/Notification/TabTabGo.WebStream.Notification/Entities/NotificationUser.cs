 
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using TabTabGo.Core.Entities;
using TabTabGo.WebStream.Notification.Entities.Enums;

namespace TabTabGo.WebStream.Notification.Entities
{

    /// <summary>
    /// A notification of one user: the read state of one message for one recipient.
    /// </summary>
    public class NotificationUser : IEntity
    {
        /// <summary>
        /// The id of the record.
        /// </summary>
        public Guid Id { get; set; }
        /// <summary>
        /// The id of the user.
        /// </summary>
        public string UserId { get; set; } = string.Empty;
        /// <summary>
        /// The id of the tenant of the user; empty when the user has none.
        /// </summary>
        public string TenantId { get; set; } = string.Empty;
        /// <summary>
        /// The read state.
        /// </summary>
        [JsonConverter(typeof(JsonStringEnumConverter))]
        [Newtonsoft.Json.JsonConverter(typeof(Newtonsoft.Json.Converters.StringEnumConverter))]
        public NotificationUserStatus Status { get; set; } = NotificationUserStatus.Unread;
        /// <summary>
        /// When the user was notified (UTC).
        /// </summary>
        public DateTime NotifiedDateTime { get; set; } = DateTime.UtcNow;
        /// <summary>
        /// When the user read the notification (UTC); <c>null</c> while unread.
        /// </summary>
        public DateTime? ReadDateTime { get; set; }
        /// <summary>
        /// The id of the notification message.
        /// </summary>
        public Guid NotificationMessageId { get; set; }
        /// <summary>
        /// The notification message.
        /// </summary>
        public NotificationMessage NotificationMessage { get; set; } = null!; // justified: navigation property populated by EF Core
        /// <summary>
        /// Who created the record.
        /// </summary>
        public string CreatedBy { get; set; } = null!; // justified: IEntity (Core 8.0.1) is non-null, the column is nullable (v10: string?)
        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTimeOffset CreatedDate { get; set; } = DateTime.UtcNow;
        /// <summary>
        /// Whether the record is active.
        /// </summary>
        public bool IsEnabled { get; set; } = true;
        /// <summary>
        /// Free-form extra data stored with the record as JSON.
        /// </summary>
        public IDictionary<string, object> ExtraProperties { get; set; } = new Dictionary<string, object>(); // the mapped column is NOT NULL
        /// <summary>
        /// Who last changed the record.
        /// </summary>
        public string UpdatedBy { get; set; } = null!; // justified: see CreatedBy
        /// <summary>
        /// When the record was last changed.
        /// </summary>
        public DateTimeOffset UpdatedDate { get; set; } = DateTime.UtcNow;
    }
}
