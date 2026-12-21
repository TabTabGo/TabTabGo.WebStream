using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.SignalR.ReceivedEvent;

namespace TabTabGo.WebStream.SignalR.Hub
{
    /// <summary>
    /// The SignalR entry of WebStream. It authenticates the caller, collects the connection details and hands every
    /// connect, disconnect and client event to <see cref="IWebStreamInbound"/>; it holds no rules of its own. The hub is
    /// secure by default: without an authenticated user the connection is aborted, unless
    /// <see cref="WebStreamHubOptions.AllowAnonymous"/> is set.
    /// </summary>
    public class WebStreamHub<TUserKey, TTenantKey>(
        IWebStreamInbound inbound,
        TabTabGo.Core.Services.ISecurityService<TUserKey, TTenantKey> securityService,
        IOptions<WebStreamHubOptions> options,
        ILogger<WebStreamHub<TUserKey, TTenantKey>>? logger = null)
        : Microsoft.AspNetCore.SignalR.Hub where TUserKey : struct where TTenantKey : struct
    {
        private const string UserItemKey = "TabTabGo.WebStream.User";

        private static readonly object Anonymous = new();

        /// <inheritdoc/>
        public override async Task OnConnectedAsync()
        {
            await base.OnConnectedAsync();
            var connection = Connection(withMetadata: true);
            if (connection.User is null && !options.Value.AllowAnonymous)
            {
                logger?.LogInformation("connection {Transport}/{ConnectionId} aborted: no authenticated user", connection.Transport, connection.ConnectionId);
                Context.Abort();
                return;
            }

            await inbound.ConnectedAsync(connection, Context.ConnectionAborted);
        }

        /// <inheritdoc/>
        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (exception is not null)
            {
                logger?.LogInformation(exception, "connection {Transport}/{ConnectionId} closed with an error", Constants.TransportName, Context.ConnectionId);
            }

            try
            {
                // the connection token is already cancelled when a client disconnects, so it is not passed on
                await inbound.DisconnectedAsync(Connection(withMetadata: false), CancellationToken.None);
            }
            finally
            {
                await base.OnDisconnectedAsync(exception);
            }
        }

        /// <summary>Receives an event from a client. The inbound port decides whether it is accepted.</summary>
        /// <exception cref="HubException">The event was rejected.</exception>
        public async Task ClientEvent(SignalReceiveEvent webStreamMessage)
        {
            var accepted = await inbound.ReceivedAsync(
                Connection(withMetadata: false), webStreamMessage.EventName, webStreamMessage.Data, Context.ConnectionAborted);
            if (!accepted)
            {
                throw new HubException("The event was rejected.");
            }
        }

        private WebStreamConnection Connection(bool withMetadata) =>
            new(Constants.TransportName, Context.ConnectionId, ConnectionUser(), withMetadata ? Metadata() : null);

        // The identity is resolved once, at connect, and kept for the life of the connection: later invocations and the
        // disconnect see the connect-time user whatever the transport (a disconnect must release the row it stored).
        private UserIdData? ConnectionUser()
        {
            if (Context.Items.TryGetValue(UserItemKey, out var stored))
            {
                return stored as UserIdData;
            }

            var user = ResolveUser();
            Context.Items[UserItemKey] = (object?)user ?? Anonymous;
            return user;
        }

        private UserIdData? ResolveUser()
        {
            var userId = securityService.GetUserId();
            return userId is null
                ? null
                : UserIdData.From(userId.Value.ToString() ?? string.Empty, securityService.GetTenantId()?.ToString());
        }

        // Host, user agent and the remote address as the host's forwarded-headers middleware resolved it; the
        // forwarded-for headers a client sends are never stored
        private Dictionary<string, object>? Metadata()
        {
            if (!options.Value.CaptureConnectionMetadata || Context.GetHttpContext() is not { } http)
            {
                return null;
            }

            var metadata = new Dictionary<string, object>
            {
                ["Host"] = http.Request.Headers.Host.ToString(),
                ["UserAgent"] = http.Request.Headers.UserAgent.ToString(),
            };
            if (http.Connection.RemoteIpAddress is { } address)
            {
                metadata["RemoteIp"] = address.ToString();
            }

            return metadata;
        }
    }
}
