using System.Diagnostics;
using TabTabGo.WebStream.Diagnostics;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.Services.PushEventsServices;

namespace TabTabGo.WebStream.Pipeline;

/// <summary>
/// The <see cref="IPushEvent"/> of a host: push logging (when enabled) and the origin steps, one after the other, where the
/// first exception stops the push before anything is delivered; then the delivery targets, which are isolated from each other
/// (<see cref="DeliveryTargets"/>). Every push is one activity and one count, tagged with its outcome: <c>failure</c> when
/// either part threw.
/// </summary>
/// <param name="originSteps">Push logging (when enabled) and the origin steps, in run order.</param>
/// <param name="deliveryTargets">The delivery targets in registration order.</param>
internal sealed class PushPipeline(IEnumerable<IPushEvent> originSteps, IEnumerable<IPushEvent> deliveryTargets) : IPushEvent
{
    private readonly CompositePushEvent _origin = new(originSteps);
    private readonly DeliveryTargets _targets = new(deliveryTargets);

    public Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default)
    {
        var ids = Materialize(connectionIds);
        return Run(message, async () =>
        {
            await _origin.PushAsync(ids, message, cancellationToken).ConfigureAwait(false);
            await _targets.PushAsync(ids, message, cancellationToken).ConfigureAwait(false);
        });
    }

    public Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Run(message, async () =>
        {
            await _origin.PushAsync(connectionId, message, cancellationToken).ConfigureAwait(false);
            await _targets.PushAsync(connectionId, message, cancellationToken).ConfigureAwait(false);
        });

    public Task PushToUserAsync(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken = default)
    {
        var users = Materialize(userIds);
        return Run(message, async () =>
        {
            await _origin.PushToUserAsync(users, message, cancellationToken).ConfigureAwait(false);
            await _targets.PushToUserAsync(users, message, cancellationToken).ConfigureAwait(false);
        });
    }

    public Task PushToUserAsync(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Run(message, async () =>
        {
            await _origin.PushToUserAsync(userId, message, cancellationToken).ConfigureAwait(false);
            await _targets.PushToUserAsync(userId, message, cancellationToken).ConfigureAwait(false);
        });

    // Lazy sequences are read once, here, so logging and every step see the same targets.
    private static List<T> Materialize<T>(IEnumerable<T> targets) => targets.ToList();

    private static async Task Run(WebStreamMessage message, Func<Task> push)
    {
        using var activity = WebStreamTelemetry.Source.StartActivity("webstream.push");
        activity?.SetTag("webstream.event_name", message.EventName);
        var outcome = WebStreamTelemetry.OutcomeSuccess;
        try
        {
            await push().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            outcome = WebStreamTelemetry.OutcomeFailure;
            activity?.SetStatus(ActivityStatusCode.Error, exception.GetType().Name);
            throw;
        }
        finally
        {
            WebStreamTelemetry.PushCount.Add(1, new KeyValuePair<string, object?>(WebStreamTelemetry.OutcomeTag, outcome));
        }
    }
}
