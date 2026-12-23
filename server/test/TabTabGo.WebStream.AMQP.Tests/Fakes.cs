using System.Threading.Channels;
using TabTabGo.WebStream.AMQP.Transport;

namespace TabTabGo.WebStream.AMQP.Tests;

/// <summary>An in-memory fan-out broker: a publish reaches every open receiver, as one queue per instance would.</summary>
internal sealed class FakeBroker
{
    private readonly object _gate = new();

    public List<OutgoingMessage> Published { get; } = [];

    public List<FakeReceiver> Receivers { get; } = [];

    /// <summary>Registers a receiver under the same lock <see cref="Publish"/> iterates under; a publish reaches only receivers present when it runs.</summary>
    public void Attach(FakeReceiver receiver)
    {
        lock (_gate)
        {
            Receivers.Add(receiver);
        }
    }

    public void Publish(OutgoingMessage message)
    {
        lock (_gate)
        {
            Published.Add(message);
            foreach (var receiver in Receivers)
            {
                receiver.Enqueue(message.Body, message.Properties, 0);
            }
        }
    }
}

internal sealed class FakeTransport(FakeBroker broker) : IAmqpTransport
{
    public Exception? SendFailure { get; set; }

    public int OpenFailures { get; set; }

    public int OpenAttempts { get; private set; }

    public int Sends { get; private set; }

    public bool Disposed { get; private set; }

    public CancellationToken LastToken { get; private set; }

    public FakeReceiver? Receiver { get; private set; }

    public Task SendAsync(OutgoingMessage message, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastToken = cancellationToken;
        Sends++;
        if (SendFailure is not null)
        {
            return Task.FromException(SendFailure);
        }

        broker.Publish(message);
        return Task.CompletedTask;
    }

    public Task<IAmqpReceiver> OpenReceiverAsync(CancellationToken cancellationToken)
    {
        OpenAttempts++;
        if (OpenFailures > 0)
        {
            OpenFailures--;
            return Task.FromException<IAmqpReceiver>(new InvalidOperationException("broker down"));
        }

        // attached first, published as Receiver last: a test that waits for Receiver then knows the broker already fans out to it
        var receiver = new FakeReceiver();
        broker.Attach(receiver);
        Receiver = receiver;

        return Task.FromResult<IAmqpReceiver>(receiver);
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}

internal sealed class FakeReceiver : IAmqpReceiver
{
    private readonly Channel<IncomingMessage> _queue = Channel.CreateUnbounded<IncomingMessage>();

    public List<string> Settlements { get; } = [];

    public bool Closed { get; private set; }

    public void Enqueue(byte[]? body, IReadOnlyDictionary<string, string> properties, int deliveryCount) =>
        _queue.Writer.TryWrite(new IncomingMessage(body, properties, deliveryCount, new object()));

    public async Task<IncomingMessage?> ReceiveAsync(CancellationToken cancellationToken) =>
        await _queue.Reader.ReadAsync(cancellationToken);

    public void Accept(IncomingMessage message) => Settlements.Add("accept");

    public void Release(IncomingMessage message)
    {
        Settlements.Add("release");
        // the broker offers a released message again, one delivery later
        _queue.Writer.TryWrite(message with { DeliveryCount = message.DeliveryCount + 1 });
    }

    public void Reject(IncomingMessage message) => Settlements.Add("reject");

    public ValueTask DisposeAsync()
    {
        Closed = true;
        return ValueTask.CompletedTask;
    }
}

/// <summary>The environment the consumer and redirect tests run in: Development, where no shared secret is required.</summary>
internal static class TestEnvironment
{
    public static Microsoft.Extensions.Hosting.IHostEnvironment Development()
    {
        var environment = new Moq.Mock<Microsoft.Extensions.Hosting.IHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns("Development");
        return environment.Object;
    }
}
