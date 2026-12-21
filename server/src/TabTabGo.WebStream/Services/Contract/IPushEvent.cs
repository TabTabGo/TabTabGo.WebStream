using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.Services.Contract
{
    /// <summary>
    /// Sends a message to connections or users. Connection ids are opaque and unique across transports: SignalR uses its
    /// native ids, every other transport uses <c>"{scheme}:{nativeId}"</c>. A delivery target sends only to the ids it issued
    /// and silently skips the rest, so one push can name connections of several transports.
    /// </summary>
    public interface IPushEvent
    {
        /// <summary>
        /// Pushes the message to the given connections.
        /// </summary>
        Task PushAsync(IEnumerable<string> connectionIds, Model.WebStreamMessage message, CancellationToken cancellationToken = default);
        /// <summary>
        /// Pushes the message to one connection.
        /// </summary>
        Task PushAsync(string connectionId, Model.WebStreamMessage message, CancellationToken cancellationToken = default); 
        /// <summary>
        /// Pushes the message to every connection of each of the users.
        /// </summary>
        Task PushToUserAsync(IEnumerable<UserIdData> userIds, Model.WebStreamMessage message, CancellationToken cancellationToken = default);
        /// <summary>
        /// Pushes the message to every connection of the user.
        /// </summary>
        Task PushToUserAsync(UserIdData userId, Model.WebStreamMessage message, CancellationToken cancellationToken = default); 
    }
}
