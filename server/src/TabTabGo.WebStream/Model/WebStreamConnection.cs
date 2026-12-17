namespace TabTabGo.WebStream.Model;

/// <summary>One client connection as a transport sees it.</summary>
/// <param name="Transport">The transport name, for example <c>signalr</c>; required.</param>
/// <param name="ConnectionId">The connection id; required. Opaque and unique across transports: SignalR uses its native ids, every other transport uses <c>{scheme}:{nativeId}</c>.</param>
/// <param name="User">The authenticated user, or <c>null</c> for an anonymous connection.</param>
/// <param name="Metadata">Optional connection details (host, user agent, ...) stored with the connection; values are never logged.</param>
public sealed record WebStreamConnection(
    string Transport,
    string ConnectionId,
    UserIdData? User,
    IReadOnlyDictionary<string, object>? Metadata = null)
{
    private readonly string _transport = Required(Transport, nameof(Transport));
    private readonly string _connectionId = Required(ConnectionId, nameof(ConnectionId));

    /// <summary>The transport name; never null or empty, also through a <c>with</c> expression.</summary>
    public string Transport
    {
        get => _transport;
        init => _transport = Required(value, nameof(Transport));
    }

    /// <summary>The connection id; never null or empty, also through a <c>with</c> expression.</summary>
    public string ConnectionId
    {
        get => _connectionId;
        init => _connectionId = Required(value, nameof(ConnectionId));
    }

    private static string Required(string value, string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(value, name);
        return value;
    }
}
