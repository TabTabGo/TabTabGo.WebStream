using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.AMQP.Diagnostics;
using TabTabGo.WebStream.AMQP.Transport;
using TabTabGo.WebStream.AMQP.Wire;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.AMQP.Services;

/// <summary>
/// Receives the redirected pushes of the other instances and delivers them locally, through <see cref="ILocalPushEvent"/>
/// only, so a forwarded push is never stored or forwarded again. At least once: a message is accepted after local delivery;
/// a malformed, badly signed or (with a secret) stale one is rejected, whatever goes wrong while reading it; a failed delivery
/// is settled as modified with delivery-failed until <c>MaxDeliveryAttempts</c>, then rejected.
/// A message this instance published, and a repeat of an id seen in the last ten minutes, are accepted without delivery.
/// The loop never stops for a bad message, and a broker that is down never blocks host start.
/// </summary>
internal sealed class AmqpRedirectConsumer(
    IServiceScopeFactory scopeFactory,
    IAmqpTransport transport,
    IOptions<AmqpRedirectOptions> options,
    TimeProvider timeProvider,
    ILogger<AmqpRedirectConsumer>? logger = null) : BackgroundService
{
    private static readonly TimeSpan SeenWindow = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(5);
    private const int SeenCeiling = 50_000;

    private readonly Dictionary<Guid, DateTimeOffset> _seen = [];
    private readonly object _seenGate = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Consume)
        {
            return;
        }

        var backoff = new ReconnectBackoff(settings.ReconnectMaxDelay);
        while (!stoppingToken.IsCancellationRequested)
        {
            IAmqpReceiver? receiver = null;
            try
            {
                receiver = await transport.OpenReceiverAsync(stoppingToken).ConfigureAwait(false);
                backoff.Reset();
                await ReceiveLoop(receiver, settings, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger?.LogWarning(exception, "AMQP redirect consumer {InstanceId} lost the broker; it reconnects with backoff", settings.InstanceId);
            }
            finally
            {
                if (receiver is not null)
                {
                    await receiver.DisposeAsync().ConfigureAwait(false);
                }
            }

            try
            {
                await Task.Delay(backoff.NextDelay(), timeProvider, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task ReceiveLoop(IAmqpReceiver receiver, AmqpRedirectOptions settings, CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var message = await receiver.ReceiveAsync(stoppingToken).ConfigureAwait(false);
            if (message is null)
            {
                return; // the link was closed: reconnect
            }

            // the message in flight is finished even when the host is stopping
            await Handle(receiver, message, settings).ConfigureAwait(false);
        }
    }

    private async Task Handle(IAmqpReceiver receiver, IncomingMessage message, AmqpRedirectOptions settings)
    {
        using var activity = StartSpan(message);
        Outcome outcome;
        try
        {
            outcome = await Decide(message, settings).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // one bad message must never stop the loop or leave the message unsettled (the broker would redeliver it forever)
            logger?.LogWarning(exception, "AMQP redirect message rejected: unexpected {ErrorType} while handling it", exception.GetType().Name);
            outcome = Outcome.Rejected;
        }

        try
        {
            switch (outcome)
            {
                case Outcome.Accepted:
                    receiver.Accept(message);
                    break;
                case Outcome.Released:
                    receiver.Release(message);
                    break;
                default:
                    receiver.Reject(message);
                    break;
            }
        }
        catch (Exception exception)
        {
            logger?.LogWarning(exception, "AMQP redirect message could not be settled as {Outcome}", outcome);
        }

        AmqpTelemetry.Count(AmqpTelemetry.ConsumeCount, outcome.ToString().ToLowerInvariant());
        activity?.SetTag("webstream.amqp.outcome", outcome.ToString().ToLowerInvariant());
    }

    private async Task<Outcome> Decide(IncomingMessage message, AmqpRedirectOptions settings)
    {
        if (message.Body is null)
        {
            logger?.LogWarning("AMQP redirect message rejected: the body is not binary");
            return Outcome.Rejected;
        }

        DecodedPush push;
        try
        {
            if (!string.IsNullOrEmpty(settings.SharedSecret) && !HasValidSignature(message, settings.SharedSecret))
            {
                logger?.LogWarning("AMQP redirect message rejected: the signature is missing or wrong");
                return Outcome.Rejected;
            }

            push = WireCodec.Decode(message.Body);
        }
        catch (Exception exception)
        {
            logger?.LogWarning("AMQP redirect message rejected: {Reason}", exception is FormatException ? exception.Message : exception.GetType().Name);
            return Outcome.Rejected;
        }

        // a signature proves who sent it, not when: with a secret a message must be recent (a clock running ahead gets the same window, so a future time is no replay shelter), so a captured one cannot be replayed later
        if (!string.IsNullOrEmpty(settings.SharedSecret) && (push.SentAt is not { } sentAt || (timeProvider.GetUtcNow() - sentAt).Duration() > MaxAge))
        {
            logger?.LogWarning("AMQP redirect message rejected: it has no send time or its send time is more than {MaxAge} from now", MaxAge);
            return Outcome.Rejected;
        }

        if (string.Equals(push.Origin, settings.InstanceId, StringComparison.Ordinal) || AlreadySeen(push.Message.Id))
        {
            return Outcome.Accepted;
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var local = scope.ServiceProvider.GetRequiredService<ILocalPushEvent>();
            if (push.ConnectionIds is not null)
            {
                await local.PushAsync(push.ConnectionIds, push.Message, CancellationToken.None).ConfigureAwait(false);
            }

            if (push.Users is not null)
            {
                await local.PushToUserAsync(push.Users, push.Message, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            var attempts = message.DeliveryCount + 1;
            logger?.LogWarning(exception, "AMQP redirect delivery failed (attempt {Attempt} of {Max}) for message {MessageId}", attempts, settings.MaxDeliveryAttempts, push.Message.Id);
            return attempts >= settings.MaxDeliveryAttempts ? Outcome.Rejected : Outcome.Released;
        }

        Remember(push.Message.Id);
        AmqpTelemetry.RecordConsumeSuccess(timeProvider.GetUtcNow());
        return Outcome.Accepted;
    }

    private static bool HasValidSignature(IncomingMessage message, string secret)
    {
        if (!message.Properties.TryGetValue(AmqpPushRedirect.SignatureProperty, out var signature))
        {
            return false;
        }

        var expected = Encoding.ASCII.GetBytes(AmqpPushRedirect.Sign(secret, message.Body!));
        return CryptographicOperations.FixedTimeEquals(expected, Encoding.ASCII.GetBytes(signature.ToLowerInvariant()));
    }

    private static Activity? StartSpan(IncomingMessage message)
    {
        if (message.Properties.TryGetValue("traceparent", out var traceparent)
            && ActivityContext.TryParse(traceparent, message.Properties.GetValueOrDefault("tracestate"), true, out var parent))
        {
            return AmqpTelemetry.Source.StartActivity("webstream.amqp.consume", ActivityKind.Consumer, parent);
        }

        return AmqpTelemetry.Source.StartActivity("webstream.amqp.consume", ActivityKind.Consumer);
    }

    private bool AlreadySeen(Guid id)
    {
        lock (_seenGate)
        {
            return _seen.TryGetValue(id, out var at) && timeProvider.GetUtcNow() - at < SeenWindow;
        }
    }

    private void Remember(Guid id)
    {
        var now = timeProvider.GetUtcNow();
        lock (_seenGate)
        {
            _seen[id] = now;
            if (_seen.Count > SeenCeiling)
            {
                foreach (var expired in _seen.Where(p => now - p.Value >= SeenWindow).Select(p => p.Key).ToList())
                {
                    _seen.Remove(expired);
                }

                if (_seen.Count > SeenCeiling)
                {
                    foreach (var oldest in _seen.OrderBy(p => p.Value).Take(_seen.Count - SeenCeiling / 2).Select(p => p.Key).ToList())
                    {
                        _seen.Remove(oldest);
                    }
                }
            }
        }
    }

    private enum Outcome
    {
        Accepted,
        Released,
        Rejected,
    }
}
