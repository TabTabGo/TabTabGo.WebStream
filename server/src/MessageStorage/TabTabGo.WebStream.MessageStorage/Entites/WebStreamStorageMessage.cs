using System;
using System.Collections.Generic;
using TabTabGo.Core.Entities;
namespace TabTabGo.WebStream.MessageStorage.Entites
{
    /// <summary>
    /// A message stored by the message storage.
    /// </summary>
    public class WebStreamStorageMessage: IEntity
    {
        /// <summary>
        /// The id of the record.
        /// </summary>
        public Guid Id { get; set; }
        /// <summary>
        /// The message payload.
        /// </summary>
        public object? Message { get; set; }
        /// <summary>
        /// The name of the event the message was sent on.
        /// </summary>
        public string EventName { get; set; } = string.Empty;
        /// <summary>
        /// Who created the record.
        /// </summary>
        public string CreatedBy { get; set; } = null!; // justified: IEntity (Core 8.0.1) is non-null, the column is nullable (v10: string?) 
        /// <summary>
        /// Whether the message was received from a client or sent to one.
        /// </summary>
        public Direction MessageDirection { get; set; }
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
        public IDictionary<string, object> ExtraProperties { get; set; } = new Dictionary<string, object>();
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
