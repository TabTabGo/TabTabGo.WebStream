using System;
using System.Collections.Generic;
using TabTabGo.Core.Entities;

namespace TabTabGo.WebStream.MessageStorage.Entites
{
    /// <summary>
    /// A connection of a user, stored while it is open so every instance can find it.
    /// </summary>
    public class UserConnection : IEntity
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
        /// The id of the connection: the SignalR connection id, or <c>scheme:nativeId</c> for another transport.
        /// </summary>
        public string ConnectionId { get; set; } = string.Empty;
        /// <summary>
        /// When the connection was last registered again after a reconnect; <c>null</c> when it was not.
        /// </summary>
        public DateTimeOffset? ReConnectedDate { get; set; }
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
