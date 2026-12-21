namespace TabTabGo.WebStream.DependencyInjection;

/// <summary>Rules for the events clients send to the server, bound from <c>WebStream:ClientEvents</c>.</summary>
public class ClientEventOptions
{
    /// <summary>
    /// The event names a client may send (ordinal comparison). <c>null</c> and an empty list both mean no restriction on the
    /// name, whatever the configuration binder produces for an empty array. To accept no client events, register no event
    /// handler (an event nobody handles is ignored) or list the names that are allowed.
    /// </summary>
    public IReadOnlyList<string>? AllowedEvents { get; set; }

    /// <summary>The longest event name accepted; 1 to 1024.</summary>
    public int MaxEventNameLength { get; set; } = 128;
}
