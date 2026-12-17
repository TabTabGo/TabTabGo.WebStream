using Microsoft.Extensions.Configuration;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.DependencyInjection;
using TabTabGo.WebStream.Inbound;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.Tests.Inbound;

[Collection(TelemetryCollection.Name)]
public class WebStreamInboundTests
{
    private static readonly UserIdData Alice = UserIdData.From("alice", "tenant-1");

    private readonly RecordingConnectionManager _connections = new();
    private readonly RecordingReceive _receive = new();
    private readonly FakeLoggerProvider _logs = new();
    private InMemoryUserConnections _known = new();
    private ClientEventOptions _clientEvents = new();

    private WebStreamInbound Inbound()
    {
        var factory = LoggerFactory.Create(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(_logs));
        var options = Options.Create(new WebStreamOptions { ClientEvents = _clientEvents });
        return new WebStreamInbound(_connections, _known, _receive, options, factory);
    }

    private static WebStreamConnection Connection(UserIdData? user = null, IReadOnlyDictionary<string, object>? metadata = null) =>
        new("signalr", "conn-1", user ?? Alice, metadata);

    [Fact]
    public async Task Inbound_Connected_Registers_LogsAndCounts()
    {
        using var capture = new Capture();
        var metadata = new Dictionary<string, object> { ["Host"] = "example.test", ["UserAgent"] = "secret-agent" };
        using var source = new CancellationTokenSource();

        await Inbound().ConnectedAsync(Connection(metadata: metadata), source.Token);

        var call = Assert.Single(_connections.Calls);
        Assert.Equal(nameof(RecordingConnectionManager.RegisterConnectionAsync), call.Method);
        Assert.Equal("conn-1", call.ConnectionId);
        Assert.Equal(Alice, call.UserId);
        Assert.Equal(source.Token, call.Token);
        Assert.NotSame(metadata, call.Parameters);
        Assert.Equal("example.test", call.Parameters!["Host"]);
        Assert.Equal(["webstream.connection.active:signalr:1"], capture.Measurements);
        var log = Assert.Single(_logs.Collector.GetSnapshot());
        Assert.Equal(LogLevel.Information, log.Level);
        Assert.Equal("TabTabGo.WebStream.Connections", log.Category);
        Assert.DoesNotContain("example.test", log.Message);
        Assert.DoesNotContain("secret-agent", log.Message);
    }

    [Fact]
    public async Task Inbound_Connected_KnownId_ReRegisters()
    {
        _known = new InMemoryUserConnections(("conn-1", Alice));
        using var capture = new Capture();

        await Inbound().ConnectedAsync(Connection());

        Assert.Equal(nameof(RecordingConnectionManager.ReRegisterConnectionAsync), Assert.Single(_connections.Calls).Method);
        Assert.Equal(["webstream.connection.active:signalr:1"], capture.Measurements);
    }

    [Fact]
    public async Task Inbound_Connected_NoMetadata_RegistersWithAnEmptyBag()
    {
        await Inbound().ConnectedAsync(Connection());

        Assert.Empty(Assert.Single(_connections.Calls).Parameters!);
    }

    [Fact]
    public async Task Inbound_Connected_Anonymous_NotStored()
    {
        using var capture = new Capture();

        await Inbound().ConnectedAsync(new WebStreamConnection("signalr", "conn-1", null));

        Assert.Empty(_connections.Calls);
        Assert.Empty(capture.Measurements);
        var log = Assert.Single(_logs.Collector.GetSnapshot());
        Assert.Equal(LogLevel.Information, log.Level);
        Assert.Contains("anonymous connection signalr/conn-1 not stored", log.Message);
    }

    [Fact]
    public async Task Inbound_Disconnected_Unregisters()
    {
        using var capture = new Capture();
        using var source = new CancellationTokenSource();

        await Inbound().DisconnectedAsync(Connection(), source.Token);

        var call = Assert.Single(_connections.Calls);
        Assert.Equal(nameof(RecordingConnectionManager.UnRegisterConnectionAsync), call.Method);
        Assert.Equal(source.Token, call.Token);
        Assert.Null(call.Parameters);
        Assert.Equal(["webstream.connection.active:signalr:-1"], capture.Measurements);
        Assert.Equal(LogLevel.Information, Assert.Single(_logs.Collector.GetSnapshot()).Level);
    }

    [Fact]
    public async Task Inbound_Disconnected_Anonymous_OnlyLogs()
    {
        using var capture = new Capture();

        await Inbound().DisconnectedAsync(new WebStreamConnection("signalr", "conn-1", null));

        Assert.Empty(_connections.Calls);
        Assert.Empty(capture.Measurements);
        Assert.Single(_logs.Collector.GetSnapshot());
    }

    [Fact]
    public async Task Inbound_Received_Anonymous_Rejected()
    {
        var accepted = await Inbound().ReceivedAsync(new WebStreamConnection("signalr", "conn-1", null), "chat", "x");

        Assert.False(accepted);
        Assert.Empty(_receive.Received);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Inbound_Received_NullOrEmptyName_Rejected(string? name)
    {
        var accepted = await Inbound().ReceivedAsync(Connection(), name, "x");

        Assert.False(accepted);
        Assert.Empty(_receive.Received);
    }

    [Fact]
    public async Task Inbound_Received_LongName_Rejected_AtTheLimitAccepted()
    {
        var inbound = Inbound();

        Assert.False(await inbound.ReceivedAsync(Connection(), new string('a', 129), "x"));
        Assert.True(await inbound.ReceivedAsync(Connection(), new string('a', 128), "x"));
        Assert.Single(_receive.Received);
    }

    [Fact]
    public async Task Inbound_Received_NotInAllowList_Rejected()
    {
        _clientEvents = new ClientEventOptions { AllowedEvents = ["chat.message"] };
        var inbound = Inbound();

        Assert.False(await inbound.ReceivedAsync(Connection(), "admin.delete", "x"));
        Assert.False(await inbound.ReceivedAsync(Connection(), "Chat.Message", "x"));
        Assert.True(await inbound.ReceivedAsync(Connection(), "chat.message", "x"));
        Assert.Equal("chat.message", Assert.Single(_receive.Received).Message.EventName);
    }

    [Fact]
    public async Task Inbound_Received_Valid_DispatchesNewServerMessage()
    {
        using var source = new CancellationTokenSource();
        var payload = new { Text = "hi" };

        var accepted = await Inbound().ReceivedAsync(Connection(), "chat", payload, source.Token);

        Assert.True(accepted);
        var received = Assert.Single(_receive.Received);
        Assert.Equal(Alice, received.User);
        Assert.Equal("chat", received.Message.EventName);
        Assert.Same(payload, received.Message.Data);
        Assert.NotEqual(Guid.Empty, received.Message.Id);
        Assert.Equal(source.Token, received.Token);
    }

    [Fact]
    public async Task Inbound_ClientSuppliedId_NeverUsed()
    {
        var clientId = Guid.NewGuid();
        var clientMessage = new WebStreamMessage(clientId, "chat", "x");
        var inbound = Inbound();

        await inbound.ReceivedAsync(Connection(), clientMessage.EventName, clientMessage);
        await inbound.ReceivedAsync(Connection(), clientMessage.EventName, clientMessage);

        Assert.All(_receive.Received, r => Assert.NotEqual(clientId, r.Message.Id));
        Assert.NotEqual(_receive.Received[0].Message.Id, _receive.Received[1].Message.Id);
    }

    [Fact]
    public async Task Inbound_HandlerThrows_Propagates()
    {
        _receive.Failure = new InvalidOperationException("handler failed");

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => Inbound().ReceivedAsync(Connection(), "chat", "x"));

        Assert.Equal("handler failed", failure.Message);
    }

    [Fact]
    public async Task Inbound_LogLine_HasTransportConnectionUserTenant_NoPayload()
    {
        _clientEvents = new ClientEventOptions { AllowedEvents = ["chat"] };

        await Inbound().ReceivedAsync(Connection(), "other", "payload-with-personal-data");

        var log = Assert.Single(_logs.Collector.GetSnapshot());
        Assert.Equal(LogLevel.Information, log.Level);
        Assert.Contains("signalr", log.Message);
        Assert.Contains("conn-1", log.Message);
        Assert.Contains("alice", log.Message);
        Assert.Contains("tenant-1", log.Message);
        Assert.DoesNotContain("payload-with-personal-data", log.Message);
    }

    [Fact]
    public async Task Inbound_RejectedCountsOutcomeRejected()
    {
        using var capture = new Capture();

        await Inbound().ReceivedAsync(Connection(), " ", "x");
        await Inbound().ReceivedAsync(new WebStreamConnection("signalr", "c", null), "chat", "x");

        Assert.Equal(
            ["webstream.client_event.count:signalr:rejected:1", "webstream.client_event.count:signalr:rejected:1"],
            capture.Rejections);
    }

    [Fact]
    public async Task Inbound_Disconnected_UnregisterThrows_StillDecrements()
    {
        _connections.Failure = new InvalidOperationException("store down");
        using var capture = new Capture();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Inbound().DisconnectedAsync(Connection()));

        Assert.Equal(["webstream.connection.active:signalr:-1"], capture.Measurements);
    }

    [Fact]
    public async Task Inbound_Disconnected_Cancelled_StillDecrements()
    {
        _connections.Failure = new OperationCanceledException();
        using var capture = new Capture();

        await Assert.ThrowsAsync<OperationCanceledException>(() => Inbound().DisconnectedAsync(Connection()));

        Assert.Equal(["webstream.connection.active:signalr:-1"], capture.Measurements);
    }

    [Fact]
    public async Task Inbound_Received_EmptyAllowList_AllowsEveryName()
    {
        _clientEvents = new ClientEventOptions { AllowedEvents = [] };

        Assert.True(await Inbound().ReceivedAsync(Connection(), "anything", "x"));
    }

    [Fact]
    public async Task ClientEventOptions_EmptyJsonArray_AllowsEveryName()
    {
        using var json = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(@"{ ""ClientEvents"": { ""AllowedEvents"": [] } }"));
        var section = new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddJsonStream(json).Build();
        var services = new ServiceCollection();
        services.AddSingleton<Journal>();
        services.AddWebStream(section).AddPushEvent<DeliveryA>();
        using var provider = services.BuildServiceProvider();
        _clientEvents = provider.GetRequiredService<IOptions<WebStreamOptions>>().Value.ClientEvents;

        Assert.True(await Inbound().ReceivedAsync(Connection(), "anything", "x"));
    }

    [Fact]
    public async Task ClientEventOptions_EmptyListInCode_AllowsEveryName()
    {
        _clientEvents = new ClientEventOptions { AllowedEvents = new List<string>() };

        Assert.True(await Inbound().ReceivedAsync(Connection(), "anything", "x"));
    }

    [Fact]
    public async Task Inbound_Connected_KnownIdSameUser_StaysAReRegister()
    {
        _known = new InMemoryUserConnections(("conn-1", Alice));

        await Inbound().ConnectedAsync(Connection());

        Assert.Equal([nameof(RecordingConnectionManager.ReRegisterConnectionAsync)], _connections.Calls.Select(c => c.Method));
    }

    [Fact]
    public async Task Inbound_Connected_KnownIdOtherUser_UnregistersTheOldUserThenRegistersTheNew()
    {
        var bob = UserIdData.From("bob", "tenant-1");
        _known = new InMemoryUserConnections(("conn-1", bob));
        using var capture = new Capture();

        await Inbound().ConnectedAsync(Connection());

        Assert.Equal(
            [nameof(RecordingConnectionManager.UnRegisterConnectionAsync), nameof(RecordingConnectionManager.RegisterConnectionAsync)],
            _connections.Calls.Select(c => c.Method));
        Assert.Equal(bob, _connections.Calls[0].UserId);
        Assert.Equal(Alice, _connections.Calls[1].UserId);
        Assert.Equal(["webstream.connection.active:signalr:1"], capture.Measurements);
        var move = Assert.Single(_logs.Collector.GetSnapshot(), l => l.Message.Contains("moves", StringComparison.Ordinal));
        Assert.Equal(LogLevel.Information, move.Level);
        Assert.Contains("bob", move.Message);
        Assert.Contains("alice", move.Message);
    }

    private sealed class RecordingReceive : IReceiveEvent
    {
        public sealed record Call(UserIdData User, WebStreamMessage Message, CancellationToken Token);

        public List<Call> Received { get; } = [];

        public Exception? Failure { get; set; }

        public Task OnEventReceived(UserIdData userId, WebStreamMessage message) =>
            OnEventReceived(userId, message, CancellationToken.None);

        public Task OnEventReceived(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken)
        {
            Received.Add(new Call(userId, message, cancellationToken));
            return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
        }
    }

    private sealed class Capture : IDisposable
    {
        private readonly MeterListener _listener = new();

        public Capture()
        {
            _listener.InstrumentPublished = (instrument, l) =>
            {
                if (instrument.Meter.Name == "TabTabGo.WebStream")
                {
                    l.EnableMeasurementEvents(instrument);
                }
            };
            _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            {
                var dictionary = tags.ToArray().ToDictionary(t => t.Key, t => t.Value?.ToString());
                var transport = dictionary.GetValueOrDefault("webstream.transport");
                if (instrument.Name == "webstream.connection.active")
                {
                    Measurements.Add($"{instrument.Name}:{transport}:{value}");
                }
                else if (instrument.Name == "webstream.client_event.count" && dictionary.GetValueOrDefault("outcome") == "rejected")
                {
                    Rejections.Add($"{instrument.Name}:{transport}:rejected:{value}");
                }
            });
            _listener.Start();
        }

        public List<string> Measurements { get; } = [];

        public List<string> Rejections { get; } = [];

        public void Dispose() => _listener.Dispose();
    }
}
