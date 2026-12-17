using Microsoft.Extensions.Options;
using TabTabGo.WebStream.AMQP.Transport;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.AMQP.Services;

/// <summary>Origin step: forwards every push to the other instances through the broker, before local delivery.</summary>
internal sealed class AmqpPushRedirect(IAmqpTransport transport, IOptions<AmqpRedirectOptions> options) : IPushEvent
{
    public Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default)
    {
        _ = (transport, options); // TODO: red stub
        return Task.CompletedTask;
    }

    public Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task PushToUserAsync(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task PushToUserAsync(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
