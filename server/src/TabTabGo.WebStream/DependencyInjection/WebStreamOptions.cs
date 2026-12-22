namespace TabTabGo.WebStream.DependencyInjection;

/// <summary>
/// Settings of the WebStream core, bound from the <c>WebStream</c> configuration section and then from code (code wins).
/// </summary>
public class WebStreamOptions
{
    /// <summary>The configuration section the core options are bound from.</summary>
    public const string SectionName = "WebStream";

    /// <summary>Logs every push at Debug level: the event name and the number of targets, never the payload.</summary>
    public bool LogPushes { get; set; }

    /// <summary>Logs every event received from a client at Debug level: the event name and the sender, never the payload.</summary>
    public bool LogReceivedEvents { get; set; }

    /// <summary>
    /// Adds the message payload to the push and receive log lines. Off by default because payloads can hold personal data.
    /// Has no effect unless <see cref="LogPushes"/> or <see cref="LogReceivedEvents"/> is set.
    /// </summary>
    public bool LogPayloads { get; set; }

    /// <summary>Rules for the events clients send (bound from <c>WebStream:ClientEvents</c>).</summary>
    public ClientEventOptions ClientEvents { get; set; } = new();
}
