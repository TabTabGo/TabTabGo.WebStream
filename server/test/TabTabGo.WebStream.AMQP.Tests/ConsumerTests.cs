using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using TabTabGo.WebStream.AMQP.Services;
using TabTabGo.WebStream.AMQP.Transport;
using TabTabGo.WebStream.AMQP.Wire;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.AMQP.Tests;

[Collection("amqp-telemetry")]
public sealed class ConsumerTests : IAsyncDisposable
{
    private static readonly UserIdData Alice = UserIdData.From("alice", "t1");

    private readonly FakeBroker _broker = new();
    private readonly FakeTransport _transport;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 17, 9, 0, 0, TimeSpan.Zero));
    private readonly AmqpRedirectOptions _settings = new() { Host = "h", PublishAddress = "/p", ConsumeAddress = "/c/{InstanceId}", InstanceId = "node-b", MaxDeliveryAttempts = 3 };
    private readonly ServiceProvider _provider;
    private readonly AmqpRedirectConsumer _consumer;

    public ConsumerTests()
    {
        _transport = new FakeTransport(_broker);
        var services = new ServiceCollection();
        services.AddSingleton<IAmqpTransport>(_transport);
        services.AddSingleton(TestEnvironment.Development());
        services.AddSingleton<TimeProvider>(_clock);
        services.AddSingleton<DeliveryLog>();
        services.AddWebStream().AddPushEvent<Target>().AddAmqpRedirect(o =>
        {
            o.Host = _settings.Host;
            o.PublishAddress = _settings.PublishAddress;
            o.ConsumeAddress = _settings.ConsumeAddress;
            o.InstanceId = _settings.InstanceId;
            o.MaxDeliveryAttempts = _settings.MaxDeliveryAttempts;
            o.SharedSecret = _settings.SharedSecret;
            o.Consume = _settings.Consume;
        });
        _provider = services.BuildServiceProvider();
        _consumer = _provider.GetServices<IHostedService>().OfType<AmqpRedirectConsumer>().Single();
    }

    private static async Task Eventually(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(10);
        }

        Assert.True(condition(), "the expected state did not arrive");
    }

    private OutgoingMessage Wire(string origin, WebStreamMessage message, IReadOnlyList<string>? ids = null, IReadOnlyList<UserIdData>? users = null,
        IReadOnlyDictionary<string, string>? properties = null, TimeSpan? age = null) =>
        new(WireCodec.Encode(origin, ids, users, message, _clock.GetUtcNow() - (age ?? TimeSpan.Zero)), properties ?? new Dictionary<string, string>());

    private static string Sign(string secret, byte[] body) => Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body)).ToLowerInvariant();

    private async Task<FakeReceiver> StartedAsync()
    {
        await _consumer.StartAsync(CancellationToken.None);
        await Eventually(() => _transport.Receiver is not null);
        return _transport.Receiver!;
    }

    private List<string> Delivered => _provider.GetRequiredService<DeliveryLog>().Calls;

    [Fact]
    public async Task Consumer_StartAsync_ReturnsPromptly()
    {
        var started = _consumer.StartAsync(CancellationToken.None);

        await started.WaitAsync(TimeSpan.FromSeconds(5));
        await _consumer.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Consumer_DeliversViaLocalPipeline_NeverRepublishes()
    {
        var receiver = await StartedAsync();
        var message = new WebStreamMessage("evt", "x");

        receiver.Enqueue(Wire("node-a", message, ids: ["c1"]).Body, new Dictionary<string, string>(), 0);
        await Eventually(() => receiver.Settlements.Count == 1);

        Assert.Equal(["accept"], receiver.Settlements);
        Assert.Empty(_broker.Published); // delivery went through ILocalPushEvent: no origin step, so nothing was forwarded again
        Assert.Contains("evt", Delivered.Single());
    }

    [Fact]
    public async Task Consumer_UserTargets_AreDeliveredToUsers()
    {
        var receiver = await StartedAsync();

        receiver.Enqueue(Wire("node-a", new WebStreamMessage("evt", 1), users: [Alice]).Body, new Dictionary<string, string>(), 0);
        await Eventually(() => receiver.Settlements.Count == 1);

        Assert.Contains("PushToUserAsync", Delivered.Single());
    }

    [Fact]
    public async Task Consumer_OwnOriginMessage_AcceptedNotDelivered()
    {
        var receiver = await StartedAsync();

        receiver.Enqueue(Wire("node-b", new WebStreamMessage("evt", 1), ids: ["c1"]).Body, new Dictionary<string, string>(), 0);
        await Eventually(() => receiver.Settlements.Count == 1);

        Assert.Equal(["accept"], receiver.Settlements);
        Assert.Empty(Delivered);
    }

    [Fact]
    public async Task Consumer_MalformedBody_Rejected_LoopContinues()
    {
        var receiver = await StartedAsync();

        receiver.Enqueue(Encoding.UTF8.GetBytes("not json"), new Dictionary<string, string>(), 0);
        receiver.Enqueue(null, new Dictionary<string, string>(), 0);
        receiver.Enqueue(Wire("node-a", new WebStreamMessage("evt", 1), ids: ["c1"]).Body, new Dictionary<string, string>(), 0);
        await Eventually(() => receiver.Settlements.Count == 3);

        Assert.Equal(["reject", "reject", "accept"], receiver.Settlements);
        Assert.Single(Delivered);
    }

    [Theory]
    [InlineData("{\"v\":2,\"origin\":\"x\",\"users\":[null],\"message\":{\"eventName\":\"e\"}}")]
    [InlineData("{\"WebStreamMessage\":{\"EventName\":\"e\"},\"UserIdData\":[null]}")]
    public async Task Consumer_PoisonBody_Rejected_LoopContinues(string poison)
    {
        var receiver = await StartedAsync();

        receiver.Enqueue(Encoding.UTF8.GetBytes(poison), new Dictionary<string, string>(), 0);
        receiver.Enqueue(Wire("node-a", new WebStreamMessage("evt", 1), ids: ["c1"]).Body, new Dictionary<string, string>(), 0);
        await Eventually(() => receiver.Settlements.Count == 2);

        Assert.Equal(["reject", "accept"], receiver.Settlements);
        Assert.False(receiver.Closed);
        Assert.Equal(1, _transport.OpenAttempts);
        Assert.Single(Delivered);
    }

    [Fact]
    public async Task Consumer_PushFails_ReleasedThenRejectedAfterMax()
    {
        _provider.GetRequiredService<DeliveryLog>().Failure = new InvalidOperationException("target down");

        var receiver = await StartedAsync();

        receiver.Enqueue(Wire("node-a", new WebStreamMessage("evt", 1), ids: ["c1"]).Body, new Dictionary<string, string>(), 0);
        await Eventually(() => receiver.Settlements.Count == 3);

        Assert.Equal(["release", "release", "reject"], receiver.Settlements);
    }

    [Fact]
    public async Task Consumer_RedeliveredSameId_DeliveredOnce()
    {
        var receiver = await StartedAsync();
        var body = Wire("node-a", new WebStreamMessage("evt", 1), ids: ["c1"]).Body;

        receiver.Enqueue(body, new Dictionary<string, string>(), 0);
        await Eventually(() => receiver.Settlements.Count == 1);
        receiver.Enqueue(body, new Dictionary<string, string>(), 1);
        await Eventually(() => receiver.Settlements.Count == 2);

        Assert.Equal(["accept", "accept"], receiver.Settlements);
        Assert.Single(Delivered);
    }

    [Fact]
    public async Task Consumer_SeenWindow_ExpiresAfterTenMinutes()
    {
        var receiver = await StartedAsync();
        var body = Wire("node-a", new WebStreamMessage("evt", 1), ids: ["c1"]).Body;

        receiver.Enqueue(body, new Dictionary<string, string>(), 0);
        await Eventually(() => receiver.Settlements.Count == 1);
        _clock.Advance(TimeSpan.FromMinutes(11));
        receiver.Enqueue(body, new Dictionary<string, string>(), 0);
        await Eventually(() => receiver.Settlements.Count == 2);

        Assert.Equal(2, Delivered.Count);
    }

    [Fact]
    public async Task Consumer_V1Message_StillDelivered_ThroughTheConsumer()
    {
        var receiver = await StartedAsync();
        var v1 = "{\"ConnectionsId\":[\"c1\"],\"WebStreamMessage\":{\"Id\":\"" + Guid.NewGuid() + "\",\"EventName\":\"chat\",\"Data\":{\"Text\":\"hi\"}}}";

        receiver.Enqueue(Encoding.UTF8.GetBytes(v1), new Dictionary<string, string>(), 0);
        await Eventually(() => receiver.Settlements.Count == 1);

        Assert.Equal(["accept"], receiver.Settlements);
        Assert.Contains("chat", Delivered.Single());
    }

    [Fact]
    public async Task Consumer_NoTargets_Rejected()
    {
        var receiver = await StartedAsync();

        receiver.Enqueue(Encoding.UTF8.GetBytes("{\"v\":2,\"origin\":\"node-a\",\"message\":{\"id\":\"" + Guid.NewGuid() + "\",\"eventName\":\"e\"}}"), new Dictionary<string, string>(), 0);
        await Eventually(() => receiver.Settlements.Count == 1);

        Assert.Equal(["reject"], receiver.Settlements);
    }

    [Fact]
    public async Task Consumer_BrokerDownAtStart_HostStarts_Retries()
    {
        _transport.OpenFailures = 1;
        var started = _consumer.StartAsync(CancellationToken.None);
        await started.WaitAsync(TimeSpan.FromSeconds(5)); // start does not wait for the broker
        await Eventually(() => _transport.OpenAttempts == 1);

        await Eventually(() =>
        {
            _clock.Advance(TimeSpan.FromSeconds(2)); // past the backoff, whenever its timer was started
            return _transport.Receiver is not null;
        });

        Assert.True(_transport.OpenAttempts >= 2);
    }

    [Fact]
    public async Task Consumer_Stop_CompletesInFlightThenCloses()
    {
        var receiver = await StartedAsync();
        receiver.Enqueue(Wire("node-a", new WebStreamMessage("evt", 1), ids: ["c1"]).Body, new Dictionary<string, string>(), 0);
        await Eventually(() => receiver.Settlements.Count == 1);

        await _consumer.StopAsync(CancellationToken.None);

        Assert.True(receiver.Closed);
        Assert.Equal(["accept"], receiver.Settlements);
    }

    [Fact]
    public async Task Consumer_ConsumeOff_StaysIdle()
    {
        await using var publishOnly = new Instance(_broker, "node-c", consume: false);

        await publishOnly.StartAsync();
        await Task.Delay(100);

        Assert.Equal(0, publishOnly.Transport.OpenAttempts);
        Assert.Empty(_broker.Receivers);
    }

    [Fact]
    public async Task Consumer_SignatureRequired_UnsignedRejected()
    {
        await using var signed = new Signed("signing-key", _clock);
        var receiver = await signed.StartedAsync();
        var unsigned = Wire("node-a", new WebStreamMessage("evt", 1), ids: ["c1"]);

        receiver.Enqueue(unsigned.Body, new Dictionary<string, string>(), 0);
        receiver.Enqueue(unsigned.Body, new Dictionary<string, string> { ["ws-sig"] = "deadbeef" }, 0);
        await Eventually(() => receiver.Settlements.Count == 2);

        Assert.Equal(["reject", "reject"], receiver.Settlements);
        Assert.Empty(signed.Delivered);
    }

    [Fact]
    public async Task Consumer_SignedMessageOlderThanMaxAge_Rejected()
    {
        await using var signed = new Signed("signing-key", _clock);
        var receiver = await signed.StartedAsync();
        var stale = Wire("node-a", new WebStreamMessage("evt", 1), ids: ["c1"], age: TimeSpan.FromMinutes(6));
        var fresh = Wire("node-a", new WebStreamMessage("evt", 2), ids: ["c1"], age: TimeSpan.FromMinutes(4));

        receiver.Enqueue(stale.Body, new Dictionary<string, string> { ["ws-sig"] = Sign("signing-key", stale.Body) }, 0);
        receiver.Enqueue(fresh.Body, new Dictionary<string, string> { ["ws-sig"] = Sign("signing-key", fresh.Body) }, 0);
        await Eventually(() => receiver.Settlements.Count == 2);

        Assert.Equal(["reject", "accept"], receiver.Settlements);
        Assert.Single(signed.Delivered);
    }

    [Fact]
    public async Task Consumer_SignedMessageFromTheFuture_Rejected()
    {
        // an instance whose clock runs ahead must not make a captured message replayable until that time plus the max age
        await using var signed = new Signed("signing-key", _clock);
        var receiver = await signed.StartedAsync();
        var ahead = Wire("node-a", new WebStreamMessage("evt", 1), ids: ["c1"], age: TimeSpan.FromMinutes(-6));
        var slightlyAhead = Wire("node-a", new WebStreamMessage("evt", 2), ids: ["c1"], age: TimeSpan.FromMinutes(-4));

        receiver.Enqueue(ahead.Body, new Dictionary<string, string> { ["ws-sig"] = Sign("signing-key", ahead.Body) }, 0);
        receiver.Enqueue(slightlyAhead.Body, new Dictionary<string, string> { ["ws-sig"] = Sign("signing-key", slightlyAhead.Body) }, 0);
        await Eventually(() => receiver.Settlements.Count == 2);

        Assert.Equal(["reject", "accept"], receiver.Settlements);
    }

    [Fact]
    public async Task Consumer_SignedMessageWithoutSentAt_Rejected()
    {
        await using var signed = new Signed("signing-key", _clock);
        var receiver = await signed.StartedAsync();
        var body = WireCodec.Encode("node-a", ["c1"], null, new WebStreamMessage("evt", 1));

        receiver.Enqueue(body, new Dictionary<string, string> { ["ws-sig"] = Sign("signing-key", body) }, 0);
        await Eventually(() => receiver.Settlements.Count == 1);

        Assert.Equal(["reject"], receiver.Settlements);
        Assert.Empty(signed.Delivered);
    }

    [Fact]
    public async Task Consumer_ValidSignature_Delivered()
    {
        await using var signed = new Signed("signing-key", _clock);
        var receiver = await signed.StartedAsync();
        var message = Wire("node-a", new WebStreamMessage("evt", 1), ids: ["c1"]);
        var signature = Sign("signing-key", message.Body);

        receiver.Enqueue(message.Body, new Dictionary<string, string> { ["ws-sig"] = signature }, 0);
        await Eventually(() => receiver.Settlements.Count == 1);

        Assert.Equal(["accept"], receiver.Settlements);
        Assert.Single(signed.Delivered);
    }

    [Fact]
    public async Task Consumer_SpanIsParentedFromTheTraceparent()
    {
        var stopped = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "TabTabGo.WebStream",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = stopped.Add,
        };
        ActivitySource.AddActivityListener(listener);
        var receiver = await StartedAsync();
        const string traceId = "0af7651916cd43dd8448eb211c80319c";

        receiver.Enqueue(
            Wire("node-a", new WebStreamMessage("evt", 1), ids: ["c1"]).Body,
            new Dictionary<string, string> { ["traceparent"] = $"00-{traceId}-b7ad6b7169203331-01" },
            0);
        await Eventually(() => receiver.Settlements.Count == 1);

        var consume = Assert.Single(stopped, a => a.OperationName == "webstream.amqp.consume");
        Assert.Equal(traceId, consume.TraceId.ToString());
        Assert.Equal(ActivityKind.Consumer, consume.Kind);
    }

    [Fact]
    public async Task Consumer_CountsSettlementsByOutcome()
    {
        var counted = new List<string>();
        using var meters = new System.Diagnostics.Metrics.MeterListener();
        meters.InstrumentPublished = (instrument, l) =>
        {
            if (instrument.Name == "webstream.amqp.consume.count")
            {
                l.EnableMeasurementEvents(instrument);
            }
        };
        meters.SetMeasurementEventCallback<long>((_, value, tags, _) => counted.Add($"{tags.ToArray().Single().Value}:{value}"));
        meters.Start();
        var receiver = await StartedAsync();

        receiver.Enqueue(Encoding.UTF8.GetBytes("junk"), new Dictionary<string, string>(), 0);
        receiver.Enqueue(Wire("node-a", new WebStreamMessage("evt", 1), ids: ["c1"]).Body, new Dictionary<string, string>(), 0);
        await Eventually(() => receiver.Settlements.Count == 2);

        Assert.Equal(["rejected:1", "accepted:1"], counted);
    }

    [Fact]
    public async Task TwoInstances_PushOnA_ConnectionOnB_Delivered()
    {
        await using var a = new Instance(_broker, "node-a");
        await using var b = new Instance(_broker, "node-b");
        await a.StartAsync();
        await b.StartAsync();
        // .NET 10 runs ExecuteAsync on a background thread, so the receivers open after StartAsync returns; a publish before that reaches nobody
        await Eventually(() => a.Transport.Receiver is not null && b.Transport.Receiver is not null);

        using (var scope = a.Provider.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IPushEvent>().PushAsync("conn-on-b", new WebStreamMessage("evt", "x"));
        }

        await Eventually(() => b.Delivered.Count == 1);
        await Eventually(() => a.Delivered.Count == 1); // A delivers locally as the origin of the push
        Assert.Contains("PushAsync", b.Delivered.Single());
        Assert.Single(_broker.Published); // B did not republish what it received
    }

    public async ValueTask DisposeAsync()
    {
        await _consumer.StopAsync(CancellationToken.None);
        await _provider.DisposeAsync();
    }

    /// <summary>The recording delivery target shared through DI so tests read what was delivered.</summary>
    public sealed class DeliveryLog
    {
        public List<string> Calls { get; } = [];

        public Exception? Failure { get; set; }
    }

    /// <summary>A second, independent host instance on the same broker.</summary>
    private sealed class Instance : IAsyncDisposable
    {
        private readonly AmqpRedirectConsumer _consumer;

        public Instance(FakeBroker broker, string id, string? secret = null, bool consume = true, TimeProvider? clock = null)
        {
            Transport = new FakeTransport(broker);
            var services = new ServiceCollection();
            services.AddSingleton<IAmqpTransport>(Transport);
            services.AddSingleton(TestEnvironment.Development());
            if (clock is not null)
            {
                services.AddSingleton(clock);
            }

            services.AddSingleton<DeliveryLog>();
            services.AddWebStream().AddPushEvent<Target>().AddAmqpRedirect(o =>
            {
                o.Host = "h";
                o.PublishAddress = "/p";
                o.ConsumeAddress = "/c/{InstanceId}";
                o.InstanceId = id;
                o.SharedSecret = secret;
                o.Consume = consume;
            });
            Provider = services.BuildServiceProvider();
            _consumer = Provider.GetServices<IHostedService>().OfType<AmqpRedirectConsumer>().Single();
        }

        public ServiceProvider Provider { get; }

        public FakeTransport Transport { get; }

        public List<string> Delivered => Provider.GetRequiredService<DeliveryLog>().Calls;

        public Task StartAsync() => _consumer.StartAsync(CancellationToken.None);

        public async ValueTask DisposeAsync()
        {
            await _consumer.StopAsync(CancellationToken.None);
            await Provider.DisposeAsync();
        }
    }

    private sealed class Signed : IAsyncDisposable
    {
        private readonly FakeBroker _broker = new();
        private readonly Instance _instance;

        public Signed(string secret, TimeProvider clock) => _instance = new Instance(_broker, "node-b", secret, clock: clock);

        public List<string> Delivered => _instance.Delivered;

        public async Task<FakeReceiver> StartedAsync()
        {
            await _instance.StartAsync();
            await Eventually(() => _broker.Receivers.Count == 1);
            return _broker.Receivers[0];
        }

        public ValueTask DisposeAsync() => _instance.DisposeAsync();
    }

    /// <summary>The delivery target: records into <see cref="DeliveryLog"/>, or fails when the log says so.</summary>
    public sealed class Target(DeliveryLog log) : IPushEvent
    {
        public Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default) => Record("PushAsync", message);

        public Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default) => Record("PushAsync", message);

        public Task PushToUserAsync(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken = default) => Record("PushToUserAsync", message);

        public Task PushToUserAsync(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken = default) => Record("PushToUserAsync", message);

        private Task Record(string method, WebStreamMessage message)
        {
            if (log.Failure is not null)
            {
                return Task.FromException(log.Failure);
            }

            log.Calls.Add($"{method}:{message.EventName}");
            return Task.CompletedTask;
        }
    }
}
