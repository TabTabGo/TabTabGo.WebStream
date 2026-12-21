using System.Runtime.ExceptionServices;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.Pipeline;

/// <summary>
/// The delivery targets of a host as one <see cref="IPushEvent"/>. Targets run one after the other in registration order
/// (never in parallel: they may share one <c>DbContext</c>). A target that fails does not stop the others: the failures are
/// collected, and after the last target one failure is rethrown as it was and several are thrown as an
/// <see cref="AggregateException"/>. A cancelled token stops the run at once.
/// </summary>
/// <param name="targets">The targets in registration order.</param>
internal sealed class DeliveryTargets(IEnumerable<IPushEvent> targets) : IPushEvent
{
    private readonly List<IPushEvent> _targets = targets.ToList();

    public Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Run(target => target.PushAsync(connectionIds, message, cancellationToken), cancellationToken);

    public Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Run(target => target.PushAsync(connectionId, message, cancellationToken), cancellationToken);

    public Task PushToUserAsync(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Run(target => target.PushToUserAsync(userIds, message, cancellationToken), cancellationToken);

    public Task PushToUserAsync(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Run(target => target.PushToUserAsync(userId, message, cancellationToken), cancellationToken);

    private async Task Run(Func<IPushEvent, Task> push, CancellationToken cancellationToken)
    {
        List<Exception>? failures = null;
        foreach (var target in _targets)
        {
            try
            {
                await push(target).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                (failures ??= []).Add(exception);
            }
        }

        if (failures is null)
        {
            return;
        }

        if (failures.Count == 1)
        {
            ExceptionDispatchInfo.Capture(failures[0]).Throw();
        }

        throw new AggregateException(failures);
    }
}
