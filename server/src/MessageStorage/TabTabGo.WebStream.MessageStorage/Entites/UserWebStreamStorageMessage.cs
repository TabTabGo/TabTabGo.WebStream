using System;
using System.Collections.Generic;
using TabTabGo.Core.Entities; 

namespace TabTabGo.WebStream.MessageStorage.Entites
{

    /// <summary>
    /// The link between a stored message and one of its recipients.
    /// </summary>
    public class UserWebStreamStorageMessage : IEntity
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
        /// When the message was sent to the user.
        /// </summary>
        public DateTime SentDate { get; set; } = DateTime.UtcNow; 
        /// <summary>
        /// The id of the stored message.
        /// </summary>
        public Guid MessageId { get; set; }
        /// <summary>
        /// The message payload.
        /// </summary>
        public WebStreamStorageMessage Message { get; set; } = null!; // justified: navigation property populated by EF Core 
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
