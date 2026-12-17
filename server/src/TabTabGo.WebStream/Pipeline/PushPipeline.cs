using System.Diagnostics;
using TabTabGo.WebStream.Diagnostics;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.Services.PushEventsServices;

namespace TabTabGo.WebStream.Pipeline;

/// <summary>
/// The <see cref="IPushEvent"/> of a host: push logging (when enabled), then the origin steps, then the delivery targets,
/// one after the other in registration order. The first exception stops the push and propagates. Every push is one
/// activity and one count, tagged with its outcome.
/// </summary>
/// <param name="originSteps">Push logging (when enabled) and the origin steps, in run order; the first exception stops the push.</param>
/// <param name="deliveryTargets">The delivery targets in registration order.</param>
internal sealed class PushPipeline(IEnumerable<IPushEvent> originSteps, IEnumerable<IPushEvent> deliveryTargets) : IPushEvent
{
    private readonly CompositePushEvent _steps = new(originSteps.Concat(deliveryTargets)); // TODO: red stub, targets are isolated in the fix commit

    public Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Run(message, () => _steps.PushAsync(Materialize(connectionIds), message, cancellationToken));

    public Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Run(message, () => _steps.PushAsync(connectionId, message, cancellationToken));

    public Task PushToUserAsync(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Run(message, () => _steps.PushToUserAsync(Materialize(userIds), message, cancellationToken));

    public Task PushToUserAsync(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Run(message, () => _steps.PushToUserAsync(userId, message, cancellationToken));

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
