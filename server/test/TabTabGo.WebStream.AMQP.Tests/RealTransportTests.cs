using System.Text;
using Amqp;
using Amqp.Framing;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using TabTabGo.WebStream.AMQP.Services;
using TabTabGo.WebStream.AMQP.Transport;
using TabTabGo.WebStream.AMQP.Wire;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.AMQP.Tests;

/// <summary>The AMQPNetLite transport over a socket, against an in-process AMQP 1.0 listener.</summary>
public sealed class RealTransportTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 17, 9, 0, 0, TimeSpan.Zero));

    private AmqpRedirectOptions Settings(int port, string user = "svc", string password = "pw") => new()
    {
        Host = "localhost",
        Port = port,
        UseTls = false,
        UserName = user,
        Password = password,
        PublishAddress = "/publish",
        ConsumeAddress = "/consume",
        InstanceId = "node-a",
        SendTimeout = TimeSpan.FromSeconds(3),
        ReconnectMaxDelay = TimeSpan.FromSeconds(30),
    };

    private AmqpNetLiteTransport Transport(AmqpRedirectOptions options) =>
        new(Microsoft.Extensions.Options.Options.Create(options), _clock);

    private static OutgoingMessage Message(string text = "x", IReadOnlyDictionary<string, string>? properties = null) =>
        new(Encoding.UTF8.GetBytes(text), properties ?? new Dictionary<string, string>());

    private static async Task Eventually(Func<bool> condition)
    {
        for (var i = 0; i < 300 && !condition(); i++)
        {
            await Task.Delay(10);
        }

        Assert.True(condition(), "the expected state did not arrive");
    }

    [Fact]
    public async Task Redirect_ManyPushes_OneConnection()
    {
        using var broker = new InProcessBroker();
        await using var transport = Transport(Settings(broker.Port));
        var redirect = new AmqpPushRedirect(transport, Microsoft.Extensions.Options.Options.Create(Settings(broker.Port)));

        for (var i = 0; i < 5; i++)
        {
            await redirect.PushAsync($"c{i}", new WebStreamMessage("evt", i));
        }

        await Eventually(() => broker.Received.Count == 5);
        Assert.Equal(1, broker.ConnectionCount);
        Assert.Equal(["c0"], WireCodec.Decode((byte[])broker.Received[0].Body).ConnectionIds);
    }

    [Fact]
    public async Task Options_PasswordWithReservedChars_Connects()
    {
        const string user = "web stream";
        const string password = "p@ss/w%rd?#=";
        using var broker = new InProcessBroker(user, password);
        await using var transport = Transport(Settings(broker.Port, user, password));

        await transport.SendAsync(Message(), CancellationToken.None);

        await Eventually(() => broker.Received.Count == 1);
    }

    [Fact]
    public async Task Transport_WrongPassword_Fails()
    {
        using var broker = new InProcessBroker("svc", "right");
        await using var transport = Transport(Settings(broker.Port, "svc", "wrong"));

        await Assert.ThrowsAnyAsync<Exception>(() => transport.SendAsync(Message(), CancellationToken.None));
        Assert.Empty(broker.Received);
    }

    [Fact]
    public async Task Transport_SendsTheBodyAndTheApplicationProperties()
    {
        using var broker = new InProcessBroker();
        await using var transport = Transport(Settings(broker.Port));

        await transport.SendAsync(
            Message("hello", new Dictionary<string, string> { ["traceparent"] = "00-aa-bb-01", ["ws-sig"] = "cafe" }),
            CancellationToken.None);

        await Eventually(() => broker.Received.Count == 1);
        var received = broker.Received[0];
        Assert.Equal("hello", Encoding.UTF8.GetString((byte[])received.Body));
        Assert.Equal("00-aa-bb-01", received.ApplicationProperties["traceparent"]);
        Assert.Equal("cafe", received.ApplicationProperties["ws-sig"]);
    }

    [Fact]
    public async Task Redirect_BrokerDown_ThrowsAfterTimeout_ThenRecovers()
    {
        var port = InProcessBroker.FreePort();
        var options = Settings(port);
        options.SendTimeout = TimeSpan.FromSeconds(2);
        await using var transport = Transport(options);

        await Assert.ThrowsAnyAsync<Exception>(() => transport.SendAsync(Message(), CancellationToken.None));
        var early = await Assert.ThrowsAsync<InvalidOperationException>(() => transport.SendAsync(Message(), CancellationToken.None)); // inside the backoff
        using var broker = new InProcessBroker(port: port);
        _clock.Advance(TimeSpan.FromSeconds(5)); // past the backoff
        await transport.SendAsync(Message("again"), CancellationToken.None);

        Assert.Contains("retry", early.Message, StringComparison.OrdinalIgnoreCase);
        await Eventually(() => broker.Received.Count == 1);
    }

    [Fact]
    public async Task Redirect_Cancelled_Throws()
    {
        using var broker = new InProcessBroker();
        await using var transport = Transport(Settings(broker.Port));
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => transport.SendAsync(Message(), source.Token));
    }

    [Fact]
    public async Task Transport_ConnectionLost_ReconnectsOnTheNextSend()
    {
        var port = InProcessBroker.FreePort();
        var first = new InProcessBroker(port: port);
        await using var transport = Transport(Settings(port));
        await transport.SendAsync(Message("one"), CancellationToken.None);
        first.Dispose();

        await Record.ExceptionAsync(() => transport.SendAsync(Message("lost"), CancellationToken.None));
        using var second = new InProcessBroker(port: port);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await transport.SendAsync(Message("two"), CancellationToken.None);

        await Eventually(() => second.Received.Count == 1);
    }

    [Fact]
    public async Task Receiver_ReceivesAndSettles()
    {
        using var broker = new InProcessBroker();
        await using var transport = Transport(Settings(broker.Port));
        await using var receiver = await transport.OpenReceiverAsync(CancellationToken.None);
        foreach (var text in new[] { "a", "b", "c" })
        {
            broker.Outbox.Writer.TryWrite(new Message(Encoding.UTF8.GetBytes(text))
            {
                ApplicationProperties = new ApplicationProperties { ["traceparent"] = "00-x-y-01" },
            });
        }

        var a = await receiver.ReceiveAsync(CancellationToken.None);
        var b = await receiver.ReceiveAsync(CancellationToken.None);
        var c = await receiver.ReceiveAsync(CancellationToken.None);
        receiver.Accept(a!);
        receiver.Reject(b!);
        receiver.Release(c!);

        Assert.Equal("a", Encoding.UTF8.GetString(a!.Body!));
        Assert.Equal("00-x-y-01", a.Properties["traceparent"]);
        Assert.Equal(0, a.DeliveryCount);
        await Eventually(() => broker.Settlements.Count == 3);
        Assert.Equal(["Accepted", "Rejected", "Modified"], broker.Settlements);
    }

    [Fact]
    public async Task Receiver_FailedDelivery_IsModifiedWithDeliveryFailed()
    {
        // `released` does not count as a delivery attempt; `modified` with delivery-failed does, so MaxDeliveryAttempts is reached
        using var broker = new InProcessBroker();
        await using var transport = Transport(Settings(broker.Port));
        await using var receiver = await transport.OpenReceiverAsync(CancellationToken.None);
        broker.Outbox.Writer.TryWrite(new Message(Encoding.UTF8.GetBytes("a")));

        var message = await receiver.ReceiveAsync(CancellationToken.None);
        receiver.Release(message!);

        await Eventually(() => broker.Settlements.Count == 1);
        Assert.Equal(["Modified"], broker.Settlements);
        Assert.Equal([true], broker.ModifiedDeliveryFailed);
    }

    [Fact]
    public void Factory_SetsTheIdleTimeoutSoADeadPeerIsNoticed()
    {
        var factory = AmqpNetLiteTransport.CreateFactory(Settings(5671));

        Assert.Equal(60_000, factory.AMQP.IdleTimeout);
    }

    [Fact]
    public async Task Receiver_NonBinaryBody_IsReportedWithoutABody()
    {
        using var broker = new InProcessBroker();
        await using var transport = Transport(Settings(broker.Port));
        await using var receiver = await transport.OpenReceiverAsync(CancellationToken.None);
        broker.Outbox.Writer.TryWrite(new Message("a text body"));

        var received = await receiver.ReceiveAsync(CancellationToken.None);

        Assert.Null(received!.Body);
    }

    [Fact]
    public async Task Receiver_Cancelled_Throws()
    {
        using var broker = new InProcessBroker();
        await using var transport = Transport(Settings(broker.Port));
        await using var receiver = await transport.OpenReceiverAsync(CancellationToken.None);
        using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => receiver.ReceiveAsync(source.Token));
    }

    [Fact]
    public async Task Transport_Dispose_ClosesAndRefusesFurtherSends()
    {
        using var broker = new InProcessBroker();
        var transport = Transport(Settings(broker.Port));
        await transport.SendAsync(Message(), CancellationToken.None);

        await transport.DisposeAsync();

        await Assert.ThrowsAnyAsync<ObjectDisposedException>(() => transport.SendAsync(Message(), CancellationToken.None));
        await transport.DisposeAsync(); // idempotent
    }
}
