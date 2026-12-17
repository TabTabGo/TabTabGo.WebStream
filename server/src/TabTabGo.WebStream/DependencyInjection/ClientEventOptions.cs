namespace TabTabGo.WebStream.DependencyInjection;

/// <summary>Rules for the events clients send to the server, bound from <c>WebStream:ClientEvents</c>.</summary>
public class ClientEventOptions
{
    /// <summary>The event names a client may send (ordinal comparison). <c>null</c> allows every name.</summary>
    public IReadOnlyList<string>? AllowedEvents { get; set; }

    /// <summary>The longest event name accepted; 1 to 1024.</summary>
    public int MaxEventNameLength { get; set; } = 128;
}
