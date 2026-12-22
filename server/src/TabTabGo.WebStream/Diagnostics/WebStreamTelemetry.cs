using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace TabTabGo.WebStream.Diagnostics;

/// <summary>
/// The traces and metrics of WebStream. The meter and the activity source both carry the name <see cref="Name"/>; the host
/// subscribes to them with <c>AddSource</c> / <c>AddMeter</c>.
/// </summary>
internal static class WebStreamTelemetry
{
    public const string Name = "TabTabGo.WebStream";

    public const string OutcomeTag = "outcome";

    public const string OutcomeSuccess = "success";

    public const string OutcomeFailure = "failure";

    public const string OutcomeHandled = "handled";

    public const string OutcomeIgnored = "ignored";

    public const string OutcomeRejected = "rejected";

    public const string TransportTag = "webstream.transport";

    public static readonly ActivitySource Source = new(Name);

    private static readonly Meter Meter = new(Name);

    public static readonly Counter<long> PushCount = Meter.CreateCounter<long>(
        "webstream.push.count", description: "Pushes made through IPushEvent, by outcome.");

    /// <summary>
    /// Connections open, by transport: +1 for every connect of a user connection (a register, a re-register or a move) and -1
    /// for every disconnect. Approximate: it is per process and starts at zero on a restart, so it is exact only while every
    /// connect is matched by one disconnect. Alert on its rate of change, not on the absolute value.
    /// </summary>
    public static readonly UpDownCounter<long> ConnectionActive = Meter.CreateUpDownCounter<long>(
        "webstream.connection.active", description: "Approximate connections open per process, by transport.");

    public static readonly Counter<long> ClientEventCount = Meter.CreateCounter<long>(
        "webstream.client_event.count", description: "Events received from clients, by outcome.");
}
