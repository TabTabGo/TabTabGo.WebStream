using System;
using System.Collections.Generic;
using TabTabGo.Core.Entities;

namespace TabTabGo.WebStream.Notification.Entities
{
    public class NotificationMessage: IEntity
    {
        public Guid Id { get; set; }
        public object Message { get; set; } = null!; // justified: always set by the creator before the first save
        public string EventName { get; set; } = string.Empty;
        public string CreatedBy { get; set; } = null!; // justified: IEntity (Core 8.0.1) is non-null, the column is nullable (v10: string?)
        public DateTimeOffset CreatedDate { get; set; } = DateTime.UtcNow;
        public bool IsEnabled { get; set; } = true;
        public IDictionary<string, object> ExtraProperties { get; set; } = new Dictionary<string, object>();
        public string UpdatedBy { get; set; } = null!; // justified: see CreatedBy
        public DateTimeOffset UpdatedDate { get; set; } = DateTime.UtcNow;
    }
}
