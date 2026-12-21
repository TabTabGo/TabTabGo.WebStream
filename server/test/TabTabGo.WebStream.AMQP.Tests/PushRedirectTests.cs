using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.AMQP.Services;
using TabTabGo.WebStream.AMQP.Wire;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.AMQP.Tests;

[Collection("amqp-telemetry")]
public class PushRedirectTests
{
    private static readonly UserIdData Alice = UserIdData.From("alice", "t1");

    private readonly FakeBroker _broker = new();
    private readonly FakeTransport _transport;
    private readonly AmqpRedirectOptions _options = new() { Host = "h", PublishAddress = "/p", ConsumeAddress = "/c", InstanceId = "node-a" };
    private readonly Microsoft.Extensions.Time.Testing.FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero));
    private readonly Microsoft.Extensions.Logging.Testing.FakeLogger<AmqpPushRedirect> _logger = new();

    public PushRedirectTests() => _transport = new FakeTransport(_broker);

    private AmqpPushRedirect Redirect() => new(_transport, Microsoft.Extensions.Options.Options.Create(_options), _clock, _logger);

    private DecodedPush Last() => WireCodec.Decode(_broker.Published[^1].Body);

    [Fact]
    public async Task Redirect_Connections_PublishesTheConnectionIdsWithTheOrigin()
    {
        var message = new WebStreamMessage("evt", "x");

        await Redirect().PushAsync(["c1", "c2"], message);
        var many = Last();
        await Redirect().PushAsync("c3", message);
        var one = Last();

        Assert.Equal(["c1", "c2"], many.ConnectionIds);
        Assert.Equal(["c3"], one.ConnectionIds);
        Assert.Equal("node-a", one.Origin);
        Assert.Equal(message.Id, one.Message.Id);
        Assert.Null(one.Users);
    }

    [Fact]
    public async Task Redirect_Users_PublishesTheUsers()
    {
        var message = new WebStreamMessage("evt", new { A = 1 });

        await Redirect().PushToUserAsync([Alice, UserIdData.From("bob", "t1")], message);
        var many = Last();
        await Redirect().PushToUserAsync(Alice, message);
        var one = Last();

        Assert.Equal(2, many.Users!.Count);
        Assert.Equal([Alice], one.Users);
        Assert.Null(one.ConnectionIds);
    }

    [Fact]
    public async Task Redirect_EmptyTargets_PublishNothing()
    {
        await Redirect().PushAsync(Array.Empty<string>(), new WebStreamMessage("evt", 1));
        await Redirect().PushToUserAsync(Array.Empty<UserIdData>(), new WebStreamMessage("evt", 1));

        Assert.Empty(_broker.Published);
    }

    [Fact]
    public async Task Redirect_LazyTargets_AreReadOnce()
    {
        var reads = 0;

        IEnumerable<string> Ids()
        {
            reads++;
            yield return "c1";
        }

        await Redirect().PushAsync(Ids(), new WebStreamMessage("evt", 1));

        Assert.Equal(1, reads);
    }

    [Fact]
    public async Task Redirect_PassesTheTokenAndHonoursCancellation()
    {
        using var source = new CancellationTokenSource();
        await Redirect().PushAsync("c1", new WebStreamMessage("evt", 1), source.Token);
        Assert.Equal(source.Token, _transport.LastToken);

        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Redirect().PushAsync("c1", new WebStreamMessage("evt", 1), source.Token));
    }

    [Fact]
    public async Task Redirect_BrokerDown_ReturnsAndCountsFailure()
    {
        _transport.SendFailure = new TimeoutException("broker down");
        var message = new WebStreamMessage("evt", "private-payload");
        var counted = new List<string>();
        using var meters = new System.Diagnostics.Metrics.MeterListener();
        meters.InstrumentPublished = (instrument, l) =>
        {
            if (instrument.Name == "webstream.amqp.publish.count")
            {
                l.EnableMeasurementEvents(instrument);
            }
        };
        meters.SetMeasurementEventCallback<long>((_, value, tags, _) => counted.Add($"{tags.ToArray().Single().Value}:{value}"));
        meters.Start();

        await Redirect().PushAsync("c1", message);
        await Redirect().PushToUserAsync(Alice, message);

        Assert.Equal(["failure:1", "failure:1"], counted);
        var warnings = _logger.Collector.GetSnapshot().Where(r => r.Level == Microsoft.Extensions.Logging.LogLevel.Warning).ToList();
        Assert.Equal(2, warnings.Count);
        Assert.All(warnings, w =>
        {
            Assert.Contains("evt", w.Message);
            Assert.Contains(message.Id.ToString(), w.Message);
            Assert.DoesNotContain("private-payload", w.Message);
        });
    }

    [Fact]
    public async Task Redirect_Cancelled_StillThrows()
    {
        _transport.SendFailure = new TimeoutException("broker down");
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Redirect().PushAsync("c1", new WebStreamMessage("evt", 1), source.Token));
    }

    [Fact]
    public async Task Redirect_StampsSentAtFromTheClock_UnderTheSignature()
    {
        _options.SharedSecret = "signing-key";

        await Redirect().PushAsync("c1", new WebStreamMessage("evt", 1));

        var sent = _broker.Published.Single();
        Assert.Equal(_clock.GetUtcNow(), WireCodec.Decode(sent.Body).SentAt);
        var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes("signing-key"), sent.Body)).ToLowerInvariant();
        Assert.Equal(expected, sent.Properties["ws-sig"]);
    }

    [Fact]
    public async Task PushPipeline_WithAmqp_BrokerDown_LocalTargetsStillDeliver()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        _transport.SendFailure = new TimeoutException("broker down");
        services.AddSingleton<Transport.IAmqpTransport>(_transport);
        services.AddSingleton(TestEnvironment.Development());
        services.AddSingleton<LocalTarget>();
        services.AddWebStream().AddPushEvent<LocalTarget>().AddAmqpRedirect(o =>
        {
            o.Host = "h";
            o.PublishAddress = "/p";
            o.ConsumeAddress = "/c";
            o.InstanceId = "node-a";
            o.Consume = false;
        });
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<TabTabGo.WebStream.Services.Contract.IPushEvent>().PushToUserAsync(Alice, new WebStreamMessage("evt", 1));

        Assert.Equal(1, _transport.Sends);
        Assert.Equal(["PushToUserAsync:evt"], provider.GetRequiredService<LocalTarget>().Calls);
    }

    private sealed class LocalTarget : TabTabGo.WebStream.Services.Contract.IPushEvent
    {
        public List<string> Calls { get; } = [];

        public Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default) => Record(nameof(PushAsync), message);

        public Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default) => Record(nameof(PushAsync), message);

        public Task PushToUserAsync(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken = default) => Record(nameof(PushToUserAsync), message);

        public Task PushToUserAsync(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken = default) => Record(nameof(PushToUserAsync), message);

        private Task Record(string method, WebStreamMessage message)
        {
            Calls.Add($"{method}:{message.EventName}");
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Redirect_WithSharedSecret_SignsTheBody()
    {
        _options.SharedSecret = "signing-key";

        await Redirect().PushAsync("c1", new WebStreamMessage("evt", 1));

        var sent = _broker.Published.Single();
        var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes("signing-key"), sent.Body)).ToLowerInvariant();
        Assert.Equal(expected, sent.Properties["ws-sig"]);
    }

    [Fact]
    public async Task Redirect_WithoutSharedSecret_DoesNotSign()
    {
        await Redirect().PushAsync("c1", new WebStreamMessage("evt", 1));

        Assert.DoesNotContain("ws-sig", _broker.Published.Single().Properties.Keys);
    }

    [Fact]
    public async Task Redirect_WritesTheTraceContextAsApplicationProperties()
    {
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "TabTabGo.WebStream" || source.Name == "test",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);
        using var testSource = new ActivitySource("test");
        using var parent = testSource.StartActivity("request")!;

        await Redirect().PushAsync("c1", new WebStreamMessage("evt", 1));

        var traceparent = _broker.Published.Single().Properties["traceparent"];
        Assert.Matches("^00-[0-9a-f]{32}-[0-9a-f]{16}-0[01]$", traceparent);
        Assert.Equal(parent.TraceId.ToString(), traceparent.Split('-')[1]);
    }

    [Fact]
    public async Task Redirect_CountsPublishesByOutcome()
    {
        var counted = new List<string>();
        using var meters = new System.Diagnostics.Metrics.MeterListener();
        meters.InstrumentPublished = (instrument, l) =>
        {
            if (instrument.Name == "webstream.amqp.publish.count")
            {
                l.EnableMeasurementEvents(instrument);
            }
        };
        meters.SetMeasurementEventCallback<long>((_, value, tags, _) => counted.Add($"{tags.ToArray().Single().Value}:{value}"));
        meters.Start();

        await Redirect().PushAsync("c1", new WebStreamMessage("evt", 1));
        _transport.SendFailure = new InvalidOperationException("x");
        await Redirect().PushAsync("c1", new WebStreamMessage("evt", 1));

        Assert.Equal(["success:1", "failure:1"], counted);
    }
}
