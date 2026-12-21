using Microsoft.AspNetCore.SignalR;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.SignalR.Hub;

namespace TabTabGo.WebStream.SignalR.Services
{
    /// <summary>
    /// The SignalR delivery target. It sends to connection ids SignalR issued and silently skips ids of other transports
    /// (they carry a <c>scheme:</c> prefix, NFR-T1). User targets are resolved with async lookups.
    /// </summary>
    internal sealed class PushSignalREvent<TUserKey, TTenantKey>(IHubContext<WebStreamHub<TUserKey,TTenantKey>> hubContext, IUserConnections userConnections)
        : IPushEvent where TUserKey : struct where TTenantKey : struct
    {
        public Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
            Send(connectionIds, message, cancellationToken);

        public Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
            Send([connectionId], message, cancellationToken);

        public async Task PushToUserAsync(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken = default)
        {
            if (userIds is null)
            {
                return;
            }

            var users = userIds.ToList();
            if (users.Count == 0)
            {
                return;
            }

            await Send(await userConnections.GetUsersConnectionsAsync(users, cancellationToken), message, cancellationToken);
        }

        public async Task PushToUserAsync(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken = default)
        {
            if (userId is null)
            {
                return;
            }

            await Send(await userConnections.GetUserConnectionIdsAsync(userId, cancellationToken), message, cancellationToken);
        }

        private Task Send(IEnumerable<string>? connectionIds, WebStreamMessage message, CancellationToken cancellationToken)
        {
            var own = connectionIds?.Where(ConnectionIds.IsIssuedBySignalR).ToList();
            return own is null or { Count: 0 }
                ? Task.CompletedTask
                : hubContext.Clients.Clients(own).SendAsync(message.EventName, message.Data, cancellationToken);
        }
    }
}
