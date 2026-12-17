using System;
using System.Collections.Generic;
using TabTabGo.Core.Entities;
namespace TabTabGo.WebStream.MessageStorage.Entites
{
    public class WebStreamStorageMessage: IEntity
    {
        public Guid Id { get; set; }
        public object? Message { get; set; }
        public string EventName { get; set; } = string.Empty;
        public string CreatedBy { get; set; } = null!; // justified: IEntity (Core 8.0.1) is non-null, the column is nullable (v10: string?) 
        public Direction MessageDirection { get; set; }
        public DateTimeOffset CreatedDate { get; set; } = DateTime.UtcNow;
        public bool IsEnabled { get; set; } = true;
        public IDictionary<string, object> ExtraProperties { get; set; } = null!; // justified: IEntity (Core 8.0.1) is non-null, unset rows stay null as before
        public string UpdatedBy { get; set; } = null!; // justified: see CreatedBy
        public DateTimeOffset UpdatedDate { get; set; } = DateTime.UtcNow;
    }
}
