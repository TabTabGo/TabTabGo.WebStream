using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.Services.PushEventsServices;

namespace TabTabGo.WebStream.Pipeline;

/// <summary>The <see cref="ILocalPushEvent"/> of a host: the delivery targets only, no origin step.</summary>
/// <param name="deliveryTargets">The delivery targets in registration order.</param>
internal sealed class LocalPushPipeline(IEnumerable<IPushEvent> deliveryTargets) : ILocalPushEvent
{
    private readonly CompositePushEvent _targets = new(deliveryTargets);

    public Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        _targets.PushAsync(connectionIds, message, cancellationToken);

    public Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        _targets.PushAsync(connectionId, message, cancellationToken);

    public Task PushToUserAsync(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        _targets.PushToUserAsync(userIds, message, cancellationToken);

    public Task PushToUserAsync(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        _targets.PushToUserAsync(userId, message, cancellationToken);
}
