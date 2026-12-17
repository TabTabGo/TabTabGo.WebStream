using Amqp;
using Microsoft.Extensions.Options;

namespace TabTabGo.WebStream.AMQP.Transport;

/// <summary>The transport over AMQPNetLite: one lazy connection and sender per process, reconnect with backoff.</summary>
internal sealed class AmqpNetLiteTransport(IOptions<AmqpRedirectOptions> options, TimeProvider timeProvider) : IAmqpTransport
{
    /// <summary>Builds the broker address from its parts: nothing is concatenated into a URI, so reserved characters are safe.</summary>
    public static Address CreateAddress(AmqpRedirectOptions settings) =>
        new(settings.Host, settings.Port, null, null);

    public Task SendAsync(OutgoingMessage message, CancellationToken cancellationToken)
    {
        _ = (options, timeProvider); // TODO: red stub
        throw new NotImplementedException();
    }

    public Task<IAmqpReceiver> OpenReceiverAsync(CancellationToken cancellationToken) => throw new NotImplementedException();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
