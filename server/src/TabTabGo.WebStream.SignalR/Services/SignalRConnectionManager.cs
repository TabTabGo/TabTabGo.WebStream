using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.SignalR.Hub;

namespace TabTabGo.WebStream.SignalR.Services
{
    /// <summary>
    /// Greets a SignalR client with a <c>HandShake</c> message when it connects or reconnects, if
    /// <see cref="WebStreamHubOptions.SendHandshake"/> is set. It sends nothing on unregister: the connection is closed.
    /// </summary>
    internal sealed class SignalRConnectionManager<TUserKey, TTenantKey>(
        IHubContext<WebStreamHub<TUserKey,TTenantKey>> hubContext,
        IOptions<WebStreamHubOptions> options) : IConnectionManager where TUserKey : struct where TTenantKey : struct
    {
        public void RegisterConnection(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null) =>
            Greet(connectionId, "connected", CancellationToken.None)?.GetAwaiter().GetResult();

        public Task RegisterConnectionAsync(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null, CancellationToken cancellationToken = default) =>
            Greet(connectionId, "connected", cancellationToken) ?? Task.CompletedTask;

        public void ReRegisterConnection(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null) =>
            Greet(connectionId, "reconnected", CancellationToken.None)?.GetAwaiter().GetResult();

        public Task ReRegisterConnectionAsync(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null, CancellationToken cancellationToken = default) =>
            Greet(connectionId, "reconnected", cancellationToken) ?? Task.CompletedTask;

        public void UnRegisterConnection(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null)
        {
        }

        public Task UnRegisterConnectionAsync(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        private Task? Greet(string connectionId, string what, CancellationToken cancellationToken) =>
            options.Value.SendHandshake && ConnectionIds.IsIssuedBySignalR(connectionId)
                ? hubContext.Clients.Client(connectionId).SendAsync(Constants.HandShakeMessage, $"You {what} with connection ID: {connectionId}", cancellationToken)
                : null;
    }
}
