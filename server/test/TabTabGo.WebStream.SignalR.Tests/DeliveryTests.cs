using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using Moq;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.SignalR.Hub;
using TabTabGo.WebStream.SignalR.Services;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.SignalR.Tests;

public class DeliveryTests
{
    private static readonly UserIdData Alice = UserIdData.From("alice", "t1");
    private static readonly UserIdData Bob = UserIdData.From("bob", "t1");

    private readonly Mock<IHubContext<WebStreamHub<int, int>>> _hub = new();
    private readonly Mock<IHubClients> _clients = new();
    private readonly Mock<ISingleClientProxy> _proxy = new();
    private readonly Mock<IUserConnections> _connections = new();
    private readonly List<IReadOnlyList<string>> _targets = [];

    public DeliveryTests()
    {
        _hub.SetupGet(h => h.Clients).Returns(_clients.Object);
        _clients.Setup(c => c.Clients(It.IsAny<IReadOnlyList<string>>()))
            .Callback<IReadOnlyList<string>>(ids => _targets.Add(ids))
            .Returns(_proxy.Object);
        _clients.Setup(c => c.Client(It.IsAny<string>()))
            .Callback<string>(id => _targets.Add([id]))
            .Returns(_proxy.Object);
    }

    private PushSignalREvent<int, int> Push() => new(_hub.Object, _connections.Object);

    private void VerifySent(Times times) =>
        _proxy.Verify(p => p.SendCoreAsync("evt", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()), times);

    [Fact]
    public async Task PushAsync_ConnectionIds_SendsToThem()
    {
        using var source = new CancellationTokenSource();

        await Push().PushAsync(["a", "b"], new WebStreamMessage("evt", "x"), source.Token);

        Assert.Equal(["a", "b"], Assert.Single(_targets));
        _proxy.Verify(p => p.SendCoreAsync("evt", It.Is<object?[]>(args => args.Length == 1 && (string?)args[0] == "x"), source.Token), Times.Once);
    }

    [Fact]
    public async Task PushAsync_SingleConnection_SendsToIt()
    {
        await Push().PushAsync("a", new WebStreamMessage("evt", 1));

        Assert.Equal(["a"], Assert.Single(_targets));
        VerifySent(Times.Once());
    }

    [Fact]
    public async Task PushSignalREvent_ForeignPrefixedId_NoError()
    {
        await Push().PushAsync(["abc", "push:device-1", "sns:xyz"], new WebStreamMessage("evt", 1));
        await Push().PushAsync("push:device-1", new WebStreamMessage("evt", 1));

        // only the id SignalR issued is addressed; ids of other transports are skipped silently (NFR-T1)
        Assert.Equal(["abc"], Assert.Single(_targets));
        VerifySent(Times.Once());
    }

    [Fact]
    public async Task PushToUser_UsesAsyncLookup()
    {
        using var source = new CancellationTokenSource();
        _connections.Setup(c => c.GetUserConnectionIdsAsync(Alice, source.Token)).ReturnsAsync(["a1", "a2"]);
        _connections.Setup(c => c.GetUsersConnectionsAsync(It.IsAny<IEnumerable<UserIdData>>(), source.Token)).ReturnsAsync(["a1", "b1"]);

        await Push().PushToUserAsync(Alice, new WebStreamMessage("evt", 1), source.Token);
        await Push().PushToUserAsync([Alice, Bob], new WebStreamMessage("evt", 1), source.Token);

        Assert.Equal(["a1", "a2"], _targets[0]);
        Assert.Equal(["a1", "b1"], _targets[1]);
        _connections.Verify(c => c.GetUserConnectionIds(It.IsAny<UserIdData>()), Times.Never);
        _connections.Verify(c => c.GetUsersConnections(It.IsAny<IEnumerable<UserIdData>>()), Times.Never);
    }

    [Fact]
    public async Task PushToUsers_Empty_NoSend()
    {
        _connections.Setup(c => c.GetUserConnectionIdsAsync(It.IsAny<UserIdData>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _connections.Setup(c => c.GetUsersConnectionsAsync(It.IsAny<IEnumerable<UserIdData>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);

        await Push().PushToUserAsync(Alice, new WebStreamMessage("evt", 1));
        await Push().PushToUserAsync([Alice], new WebStreamMessage("evt", 1));
        await Push().PushToUserAsync(Array.Empty<UserIdData>(), new WebStreamMessage("evt", 1));
        await Push().PushAsync(Array.Empty<string>(), new WebStreamMessage("evt", 1));

        VerifySent(Times.Never());
        Assert.Empty(_targets);
    }

    [Fact]
    public async Task PushToUsers_NullTargets_NoSend()
    {
        await Push().PushToUserAsync((UserIdData)null!, new WebStreamMessage("evt", 1));
        await Push().PushToUserAsync((IEnumerable<UserIdData>)null!, new WebStreamMessage("evt", 1));
        await Push().PushAsync((IEnumerable<string>)null!, new WebStreamMessage("evt", 1));

        VerifySent(Times.Never());
    }

    private SignalRConnectionManager<int, int> Manager(bool handshake)
    {
        var options = Options.Create(new WebStreamHubOptions { SendHandshake = handshake });
        return new SignalRConnectionManager<int, int>(_hub.Object, options);
    }

    private void VerifyHandshake(Times times, string? containing = null) =>
        _proxy.Verify(
            p => p.SendCoreAsync(Constants.HandShakeMessage, It.Is<object?[]>(a => containing == null || ((string)a[0]!).Contains(containing)), It.IsAny<CancellationToken>()),
            times);

    [Fact]
    public async Task ConnectionManager_Register_SendsHandshakeWithToken()
    {
        using var source = new CancellationTokenSource();

        await Manager(true).RegisterConnectionAsync("a", Alice, null, source.Token);
        await Manager(true).ReRegisterConnectionAsync("a", Alice, null, source.Token);

        _proxy.Verify(p => p.SendCoreAsync(Constants.HandShakeMessage, It.IsAny<object?[]>(), source.Token), Times.Exactly(2));
        VerifyHandshake(Times.Once(), "reconnected");
    }

    [Fact]
    public async Task ConnectionManager_HandshakeOff_SendsNothing()
    {
        await Manager(false).RegisterConnectionAsync("a", Alice);
        await Manager(false).ReRegisterConnectionAsync("a", Alice);
        Manager(false).RegisterConnection("a", Alice);
        Manager(false).ReRegisterConnection("a", Alice);

        VerifyHandshake(Times.Never());
        Assert.Empty(_targets);
    }

    [Fact]
    public async Task Unregister_NoSend()
    {
        await Manager(true).UnRegisterConnectionAsync("a", Alice);
        Manager(true).UnRegisterConnection("a", Alice);

        VerifyHandshake(Times.Never());
        Assert.Empty(_targets);
    }

    [Fact]
    public void ConnectionManager_SyncMembers_WaitForTheSend()
    {
        var sent = 0;
        _proxy.Setup(p => p.SendCoreAsync(Constants.HandShakeMessage, It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                await Task.Delay(30);
                Interlocked.Increment(ref sent);
            });

        Manager(true).RegisterConnection("a", Alice);
        Manager(true).ReRegisterConnection("a", Alice);

        Assert.Equal(2, sent); // the sync members do not drop the task
    }

    [Fact]
    public async Task ConnectionManager_ForeignPrefixedId_NoHandshake()
    {
        await Manager(true).RegisterConnectionAsync("push:device-1", Alice);
        await Manager(true).ReRegisterConnectionAsync("push:device-1", Alice);

        VerifyHandshake(Times.Never());
    }
}
