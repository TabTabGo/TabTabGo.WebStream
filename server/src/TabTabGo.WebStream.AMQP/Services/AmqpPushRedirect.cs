using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.AMQP.Diagnostics;
using TabTabGo.WebStream.AMQP.Transport;
using TabTabGo.WebStream.AMQP.Wire;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.AMQP.Services;

/// <summary>
/// Origin step: forwards every push to the other instances through the broker, before local delivery. One publish per push.
/// The message carries this instance's id (so it is not delivered again here), the W3C trace context and, when a shared
/// secret is set, an HMAC-SHA256 signature of the body.
/// </summary>
internal sealed class AmqpPushRedirect(
    IAmqpTransport transport,
    IOptions<AmqpRedirectOptions> options,
    TimeProvider? timeProvider = null,
    ILogger<AmqpPushRedirect>? logger = null) : IPushEvent
{
    private readonly object _red = (timeProvider, logger); // TODO: red stub for R-31 / R-33

    public const string SignatureProperty = "ws-sig";

    public Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Publish(connectionIds.ToList(), null, message, cancellationToken);

    public Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Publish([connectionId], null, message, cancellationToken);

    public Task PushToUserAsync(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Publish(null, userIds.ToList(), message, cancellationToken);

    public Task PushToUserAsync(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Publish(null, [userId], message, cancellationToken);

    private async Task Publish(List<string>? connectionIds, List<UserIdData>? users, WebStreamMessage message, CancellationToken cancellationToken)
    {
        if ((connectionIds?.Count ?? users?.Count ?? 0) == 0)
        {
            return;
        }

        var settings = options.Value;
        using var activity = AmqpTelemetry.Source.StartActivity("webstream.amqp.publish", ActivityKind.Producer);
        activity?.SetTag("webstream.event_name", message.EventName);
        var body = WireCodec.Encode(settings.InstanceId, connectionIds, users, message);
        var properties = new Dictionary<string, string>();
        var trace = activity ?? Activity.Current;
        if (trace?.Id is { } traceparent)
        {
            properties["traceparent"] = traceparent;
            if (!string.IsNullOrEmpty(trace.TraceStateString))
            {
                properties["tracestate"] = trace.TraceStateString;
            }
        }

        if (!string.IsNullOrEmpty(settings.SharedSecret))
        {
            properties[SignatureProperty] = Sign(settings.SharedSecret, body);
        }

        try
        {
            await transport.SendAsync(new OutgoingMessage(body, properties), cancellationToken).ConfigureAwait(false);
            AmqpTelemetry.Count(AmqpTelemetry.PublishCount, "success");
        }
        catch (Exception exception)
        {
            AmqpTelemetry.Count(AmqpTelemetry.PublishCount, "failure");
            activity?.SetStatus(ActivityStatusCode.Error, exception.GetType().Name);
            throw;
        }
    }

    internal static string Sign(string secret, byte[] body) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body)).ToLowerInvariant();
}
