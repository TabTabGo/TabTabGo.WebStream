using Amqp;
using Amqp.Framing;
using Microsoft.Extensions.Options;

namespace TabTabGo.WebStream.AMQP.Transport;

/// <summary>
/// The transport over AMQPNetLite. Publishing uses one lazily opened connection, session and sender per process; a broken
/// link is closed and reopened by the next send, with exponential backoff (1 s up to <c>ReconnectMaxDelay</c>) between failed
/// attempts so a broker that is down is not hammered. Every wait honours the send timeout and the caller's token.
/// </summary>
internal sealed class AmqpNetLiteTransport(IOptions<AmqpRedirectOptions> options, TimeProvider timeProvider) : IAmqpTransport
{
    private const int IdleTimeoutMilliseconds = 60_000;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ReconnectBackoff _backoff = new(options.Value.ReconnectMaxDelay);
    private Connection? _connection;
    private Session? _session;
    private SenderLink? _sender;
    private DateTimeOffset _retryAfter;
    private bool _disposed;

    /// <summary>Builds the broker address from its parts: nothing is concatenated into a URI, so reserved characters are safe.</summary>
    public static Address CreateAddress(AmqpRedirectOptions settings)
    {
        var anonymous = string.IsNullOrEmpty(settings.UserName);
        return new Address(
            settings.Host,
            settings.Port,
            anonymous ? null : settings.UserName,
            anonymous ? null : settings.Password,
            "/",
            settings.UseTls ? "AMQPS" : "AMQP");
    }

    public async Task SendAsync(OutgoingMessage message, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        var settings = options.Value;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var sender = await EnsureSenderAsync(settings, cancellationToken).ConfigureAwait(false);
            var amqp = new Message(message.Body) { Header = new Header { Durable = true }, ApplicationProperties = new ApplicationProperties() };
            foreach (var (key, value) in message.Properties)
            {
                amqp.ApplicationProperties[key] = value;
            }

            try
            {
                await sender.SendAsync(amqp, settings.SendTimeout).WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                await ResetAsync().ConfigureAwait(false); // the next send opens a fresh link
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IAmqpReceiver> OpenReceiverAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var settings = options.Value;
        var connection = await ConnectAsync(settings, cancellationToken).ConfigureAwait(false);
        try
        {
            var session = new Session(connection);
            var address = settings.ConsumeAddress.Replace("{InstanceId}", settings.InstanceId, StringComparison.Ordinal);
            var link = new ReceiverLink(session, $"webstream-consume-{settings.InstanceId}", address);
            link.SetCredit(settings.PrefetchCount, true);
            return new NetLiteReceiver(connection, session, link);
        }
        catch
        {
            await CloseQuietly(connection).ConfigureAwait(false);
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            await ResetAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<SenderLink> EnsureSenderAsync(AmqpRedirectOptions settings, CancellationToken cancellationToken)
    {
        if (_sender is { IsClosed: false } sender && _connection is { IsClosed: false })
        {
            return sender;
        }

        await ResetAsync().ConfigureAwait(false);
        var now = timeProvider.GetUtcNow();
        if (now < _retryAfter)
        {
            throw new InvalidOperationException($"The AMQP broker is unavailable; retry after {_retryAfter:O}.");
        }

        try
        {
            _connection = await ConnectAsync(settings, cancellationToken).ConfigureAwait(false);
            _session = new Session(_connection);
            _sender = new SenderLink(_session, $"webstream-publish-{settings.InstanceId}", settings.PublishAddress);
            _backoff.Reset();
            return _sender;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            _retryAfter = now + _backoff.NextDelay();
            await ResetAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>The connection factory of both links: the virtual host and, so a dead peer is noticed, the idle time-out.</summary>
    internal static ConnectionFactory CreateFactory(AmqpRedirectOptions settings)
    {
        var factory = new ConnectionFactory();
        if (!string.IsNullOrEmpty(settings.VirtualHost))
        {
            factory.AMQP.HostName = $"vhost:{settings.VirtualHost}";
        }

        // a dead or half-open peer closes the connection after this long, so the loops reconnect instead of waiting forever
        factory.AMQP.IdleTimeout = IdleTimeoutMilliseconds;
        return factory;
    }

    private static async Task<Connection> ConnectAsync(AmqpRedirectOptions settings, CancellationToken cancellationToken)
    {
        var factory = CreateFactory(settings);
        return await factory.CreateAsync(CreateAddress(settings)).WaitAsync(settings.SendTimeout, cancellationToken).ConfigureAwait(false);
    }

    private async Task ResetAsync()
    {
        var connection = _connection;
        _sender = null;
        _session = null;
        _connection = null;
        if (connection is not null)
        {
            await CloseQuietly(connection).ConfigureAwait(false);
        }
    }

    private static async Task CloseQuietly(Connection connection)
    {
        try
        {
            await connection.CloseAsync().WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // closing a broken connection fails; there is nothing left to release
        }
    }

    private sealed class NetLiteReceiver(Connection connection, Session session, ReceiverLink link) : IAmqpReceiver
    {
        public async Task<IncomingMessage?> ReceiveAsync(CancellationToken cancellationToken)
        {
            var message = await link.ReceiveAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
            if (message is null)
            {
                return null;
            }

            var properties = new Dictionary<string, string>();
            if (message.ApplicationProperties is not null)
            {
                foreach (var pair in message.ApplicationProperties.Map)
                {
                    if (pair.Key?.ToString() is { } key && pair.Value?.ToString() is { } value)
                    {
                        properties[key] = value;
                    }
                }
            }

            return new IncomingMessage(message.Body as byte[], properties, (int)(message.Header?.DeliveryCount ?? 0), message);
        }

        public void Accept(IncomingMessage message) => link.Accept((Message)message.Handle);

        public void Release(IncomingMessage message) => link.Modify((Message)message.Handle, deliveryFailed: true);

        public void Reject(IncomingMessage message) => link.Reject((Message)message.Handle);

        public async ValueTask DisposeAsync()
        {
            _ = session;
            await CloseQuietly(connection).ConfigureAwait(false);
        }
    }
}
