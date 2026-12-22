namespace TabTabGo.WebStream.SignalR;

/// <summary>
/// Settings of the SignalR transport, bound from <c>WebStream:Hub</c> and then from code (code wins). The hub is secure by
/// default: it needs an authenticated user. Which event names a client may send is a core setting
/// (<c>WebStream:ClientEvents</c>), not a hub setting.
/// </summary>
public class WebStreamHubOptions
{
    /// <summary>The configuration section, under <c>WebStream</c>, the options are bound from.</summary>
    public const string SectionName = "Hub";

    /// <summary>
    /// Lets connections without a user connect. They are never stored or addressable by user, and every event they send is
    /// rejected. Off by default: the hub is not mapped for anonymous callers and aborts a connection that has no user.
    /// </summary>
    public bool AllowAnonymous { get; set; }

    /// <summary>The authorization policy of the mapped hub; <c>null</c> means the default policy.</summary>
    public string? AuthorizationPolicy { get; set; }

    /// <summary>The largest message a client may send to the hub, in bytes.</summary>
    public int MaxReceiveMessageBytes { get; set; } = 32_768;

    /// <summary>
    /// Stores <c>Host</c>, <c>UserAgent</c> and <c>RemoteIp</c> with the connection. Off by default: these values are personal
    /// data, so they are collected and stored only when the host opts in (<c>WebStream:Hub:CaptureConnectionMetadata</c>). A
    /// stored row is removed when the connection disconnects; a row left by a lost disconnect is removed by
    /// <c>IUserConnectionMaintenance.PurgeConnectionsAsync</c>. Forwarded-for headers sent by the client are never stored;
    /// <c>RemoteIp</c> honours the host's forwarded-headers middleware.
    /// </summary>
    public bool CaptureConnectionMetadata { get; set; }

    /// <summary>Sends a <c>HandShake</c> message to a client when it connects or reconnects. Off by default.</summary>
    public bool SendHandshake { get; set; }
}
