using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.Services.Contract;

/// <summary>
/// The one entry point of every transport for what comes in from a client. A transport (SignalR, a service-specific
/// push channel, ...) calls this interface for every inbound action and never calls <see cref="IReceiveEvent"/> directly,
/// so the rules below hold for all transports alike.
/// <list type="bullet">
/// <item>An anonymous connection (<see cref="WebStreamConnection.User"/> is <c>null</c>) is never stored and its events are rejected.</item>
/// <item><see cref="ReceivedAsync"/> returns <c>false</c> when the gate rejected the event; the transport maps that to its own error.</item>
/// <item>Exceptions of the registered handlers propagate to the transport.</item>
/// <item>The event is always turned into a new server message: an id sent by the client is never used.</item>
/// </list>
/// </summary>
public interface IWebStreamInbound
{
    /// <summary>A client connected: store it (or re-register a known one) and count it.</summary>
    /// <param name="connection">The connection; its metadata values are stored, never logged.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    Task ConnectedAsync(WebStreamConnection connection, CancellationToken cancellationToken = default);

    /// <summary>A client disconnected: remove it and count it.</summary>
    /// <param name="connection">The connection.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    Task DisconnectedAsync(WebStreamConnection connection, CancellationToken cancellationToken = default);

    /// <summary>A client sent an event. The gate checks the user, the name and the allow-list, then dispatches it.</summary>
    /// <param name="connection">The connection the event arrived on.</param>
    /// <param name="eventName">The event name chosen by the client.</param>
    /// <param name="data">The payload; never logged.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns><c>true</c> when the event was dispatched; <c>false</c> when the gate rejected it.</returns>
    Task<bool> ReceivedAsync(WebStreamConnection connection, string? eventName, object? data, CancellationToken cancellationToken = default);
}
