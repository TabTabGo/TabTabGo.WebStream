using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.DependencyInjection;
using TabTabGo.WebStream.Diagnostics;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.Inbound;

/// <summary>
/// The inbound port every transport calls: it stores and counts connections, gates the events clients send, and hands the
/// accepted ones to the registered handlers as a new server message. Logs name the transport, the connection, the user and
/// the tenant, never the metadata values or the payload.
/// </summary>
internal sealed class WebStreamInbound(
    IConnectionManager connectionManager,
    IUserConnections userConnections,
    IReceiveEvent receiveEvent,
    IOptions<WebStreamOptions> options,
    ILoggerFactory? loggerFactory = null) : IWebStreamInbound
{
    private readonly ILogger _logger = loggerFactory?.CreateLogger("TabTabGo.WebStream.Connections") ?? NullLogger.Instance;

    public async Task ConnectedAsync(WebStreamConnection connection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (connection.User is null)
        {
            _logger.LogInformation("anonymous connection {Transport}/{ConnectionId} not stored", connection.Transport, connection.ConnectionId);
            return;
        }

        var known = await userConnections.GetUserIdByConnectionIdAsync(connection.ConnectionId, cancellationToken).ConfigureAwait(false);
        if (known is not null)
        {
            await connectionManager.ReRegisterConnectionAsync(connection.ConnectionId, connection.User, null, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            var metadata = connection.Metadata is null
                ? new Dictionary<string, object>()
                : new Dictionary<string, object>(connection.Metadata);
            await connectionManager.RegisterConnectionAsync(connection.ConnectionId, connection.User, metadata, cancellationToken).ConfigureAwait(false);
        }

        WebStreamTelemetry.ConnectionActive.Add(1, Transport(connection));
        _logger.LogInformation(
            "connection {Transport}/{ConnectionId} of user {UserId} (tenant {TenantId}) connected",
            connection.Transport, connection.ConnectionId, connection.User.UserId, connection.User.TenantId);
    }

    public async Task DisconnectedAsync(WebStreamConnection connection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (connection.User is null)
        {
            _logger.LogInformation("anonymous connection {Transport}/{ConnectionId} closed", connection.Transport, connection.ConnectionId);
            return;
        }

        await connectionManager.UnRegisterConnectionAsync(connection.ConnectionId, connection.User, null, cancellationToken).ConfigureAwait(false);
        WebStreamTelemetry.ConnectionActive.Add(-1, Transport(connection));
        _logger.LogInformation(
            "connection {Transport}/{ConnectionId} of user {UserId} (tenant {TenantId}) disconnected",
            connection.Transport, connection.ConnectionId, connection.User.UserId, connection.User.TenantId);
    }

    public async Task<bool> ReceivedAsync(WebStreamConnection connection, string? eventName, object? data, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        var rejection = Reject(connection, eventName);
        if (rejection is not null)
        {
            WebStreamTelemetry.ClientEventCount.Add(
                1,
                new KeyValuePair<string, object?>(WebStreamTelemetry.OutcomeTag, WebStreamTelemetry.OutcomeRejected),
                new KeyValuePair<string, object?>(WebStreamTelemetry.TransportTag, connection.Transport));
            _logger.LogInformation(
                "client event rejected on {Transport}/{ConnectionId} for user {UserId} (tenant {TenantId}): {Reason}",
                connection.Transport, connection.ConnectionId, connection.User?.UserId ?? "(anonymous)", connection.User?.TenantId ?? "-", rejection);
            return false;
        }

        // always a new server message: an id the client sent is never used (WS-104)
        // justified: Reject returned null, so the user and the name are present
        await receiveEvent.OnEventReceived(connection.User!, new WebStreamMessage(eventName!, data), cancellationToken).ConfigureAwait(false);
        return true;
    }

    private string? Reject(WebStreamConnection connection, string? eventName)
    {
        var rules = options.Value.ClientEvents;
        if (connection.User is null)
        {
            return "anonymous connection";
        }

        if (string.IsNullOrWhiteSpace(eventName))
        {
            return "event name is empty";
        }

        if (eventName.Length > rules.MaxEventNameLength)
        {
            return $"event name is longer than {rules.MaxEventNameLength} characters";
        }

        if (rules.AllowedEvents is not null && !rules.AllowedEvents.Contains(eventName, StringComparer.Ordinal))
        {
            return "event name is not allowed";
        }

        return null;
    }

    private static KeyValuePair<string, object?> Transport(WebStreamConnection connection) =>
        new(WebStreamTelemetry.TransportTag, connection.Transport);
}
