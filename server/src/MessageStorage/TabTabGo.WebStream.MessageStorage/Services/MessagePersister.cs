using Microsoft.Extensions.Options;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.MessageStorage.Services;

/// <summary>
/// Origin step that stores a pushed message and its recipients before the delivery targets run. Does nothing unless
/// <see cref="MessageStorageOptions.PersistMessages"/> is set.
/// </summary>
internal sealed class MessagePersister(
    IOptions<MessageStorageOptions> options,
    IServiceProvider serviceProvider,
    TimeProvider timeProvider) : IPushEvent
{
    public Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default)
    {
        _ = (options, serviceProvider, timeProvider);
        return Task.CompletedTask; // TODO: stub for the WS-40 / WS-50 tests; implemented in the fix commit
    }

    public Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task PushToUserAsync(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task PushToUserAsync(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
