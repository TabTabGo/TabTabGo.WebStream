using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using TabTabGo.WebStream.DependencyInjection;
using TabTabGo.WebStream.Diagnostics;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.Pipeline;

/// <summary>
/// Routes an event received from a client to every registered handler whose rule matches. Handlers run one after the other
/// in registration order and are awaited, so their work finishes inside the inbound invocation (and its scope); the first
/// exception propagates. With no matching handler the event is ignored. An event without a name matches nothing.
/// </summary>
internal sealed class EventDispatcher(
    IServiceProvider serviceProvider,
    IReadOnlyList<HandlerRegistration> handlers,
    IReceiveEvent? receiveLogging = null) : IReceiveEvent
{
    public Task OnEventReceived(UserIdData userId, WebStreamMessage message) =>
        OnEventReceived(userId, message, CancellationToken.None);

    public async Task OnEventReceived(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken)
    {
        using var activity = WebStreamTelemetry.Source.StartActivity("webstream.client_event");
        activity?.SetTag("webstream.event_name", message.EventName);
        var outcome = WebStreamTelemetry.OutcomeIgnored;
        try
        {
            if (receiveLogging is not null)
            {
                await receiveLogging.OnEventReceived(userId, message, cancellationToken).ConfigureAwait(false);
            }

            // a client can send JSON without an event name; it deserialises to null despite the annotation (WS-07)
            if (message.EventName is null)
            {
                return;
            }

            foreach (var registration in handlers)
            {
                if (!Matches(registration, message))
                {
                    continue;
                }

                var handler = (IReceiveEvent)serviceProvider.GetRequiredService(registration.HandlerType);
                await handler.OnEventReceived(userId, message, cancellationToken).ConfigureAwait(false);
                outcome = WebStreamTelemetry.OutcomeHandled;
            }
        }
        catch (Exception exception)
        {
            outcome = WebStreamTelemetry.OutcomeFailure;
            activity?.SetStatus(ActivityStatusCode.Error, exception.GetType().Name);
            throw;
        }
        finally
        {
            WebStreamTelemetry.ClientEventCount.Add(1, new KeyValuePair<string, object?>(WebStreamTelemetry.OutcomeTag, outcome));
        }
    }

    private static bool Matches(HandlerRegistration registration, WebStreamMessage message)
    {
        if (registration.EventName is not null)
        {
            return string.Equals(message.EventName, registration.EventName, StringComparison.Ordinal);
        }

        return registration.Predicate?.Invoke(message) ?? true;
    }
}
