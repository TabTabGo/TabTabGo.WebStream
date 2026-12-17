 
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using TabTabGo.Core.Entities;
using TabTabGo.WebStream.Notification.Entities.Enums;

namespace TabTabGo.WebStream.Notification.Entities
{

    public class NotificationUser : IEntity
    {
        public Guid Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string TenantId { get; set; } = string.Empty;
        [JsonConverter(typeof(JsonStringEnumConverter))]
        [Newtonsoft.Json.JsonConverter(typeof(Newtonsoft.Json.Converters.StringEnumConverter))]
        public NotificationUserStatus Status { get; set; } = NotificationUserStatus.Unread;
        public DateTime NotifiedDateTime { get; set; } = DateTime.UtcNow;
        public DateTime? ReadDateTime { get; set; }
        public Guid NotificationMessageId { get; set; }
        public NotificationMessage NotificationMessage { get; set; } = null!; // justified: navigation property populated by EF Core
        public string CreatedBy { get; set; } = null!; // justified: IEntity (Core 8.0.1) is non-null, the column is nullable (v10: string?)
        public DateTimeOffset CreatedDate { get; set; } = DateTime.UtcNow;
        public bool IsEnabled { get; set; } = true;
        public IDictionary<string, object> ExtraProperties { get; set; } = null!; // justified: IEntity (Core 8.0.1) is non-null, unset rows stay null as before
        public string UpdatedBy { get; set; } = null!; // justified: see CreatedBy
        public DateTimeOffset UpdatedDate { get; set; } = DateTime.UtcNow;
    }
}
