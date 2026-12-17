using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace TabTabGo.WebStream.AMQP.Diagnostics;

/// <summary>
/// Traces and metrics of the redirect, under the same source and meter name as the rest of WebStream, so one
/// <c>AddSource</c> / <c>AddMeter</c> of <c>TabTabGo.WebStream</c> collects them all.
/// </summary>
internal static class AmqpTelemetry
{
    public const string Name = "TabTabGo.WebStream";

    public const string OutcomeTag = "outcome";

    public static readonly ActivitySource Source = new(Name);

    private static readonly Meter Meter = new(Name);

    private static long _lastSuccessUnixSeconds;

    public static readonly Counter<long> PublishCount = Meter.CreateCounter<long>(
        "webstream.amqp.publish.count", description: "Pushes forwarded to the broker, by outcome (success, failure).");

    public static readonly Counter<long> ConsumeCount = Meter.CreateCounter<long>(
        "webstream.amqp.consume.count", description: "Redirected messages settled, by outcome (accepted, released, rejected).");

    // observable so the gauge reads the value at collection time
    private static readonly ObservableGauge<double> LastSuccess = Meter.CreateObservableGauge(
        "webstream.amqp.consume.last_success",
        () => (double)Interlocked.Read(ref _lastSuccessUnixSeconds),
        unit: "s",
        description: "Unix time of the last redirected message delivered by this instance.");

    public static void RecordConsumeSuccess(DateTimeOffset now) =>
        Interlocked.Exchange(ref _lastSuccessUnixSeconds, now.ToUnixTimeSeconds());

    public static void Count(Counter<long> counter, string outcome) =>
        counter.Add(1, new KeyValuePair<string, object?>(OutcomeTag, outcome));
}
