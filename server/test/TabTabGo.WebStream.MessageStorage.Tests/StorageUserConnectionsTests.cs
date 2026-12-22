using Moq;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.MessageStorage.Services;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.MessageStorage.Tests;

public class StorageUserConnectionsTests
{
    private static readonly UserIdData Alice = UserIdData.From("alice", "t1");
    private static readonly UserIdData Bob = UserIdData.From("bob", "t1");

    private static UserConnection Row(string connectionId, UserIdData user) =>
        new() { ConnectionId = connectionId, UserId = user.UserId, TenantId = user.TenantId };

    [Fact]
    public async Task GetUserConnectionIds_ReturnsTheConnectionsOfTheUser()
    {
        var repository = new Mock<IUserConnectionRepository>();
        repository.Setup(r => r.GetByUserId(Alice)).Returns([Row("a1", Alice), Row("a2", Alice)]);
        repository.Setup(r => r.GetByUserIdAsync(Alice, It.IsAny<CancellationToken>())).ReturnsAsync([Row("a1", Alice)]);
        var connections = new StorageUserConnections(repository.Object);

        Assert.Equal(["a1", "a2"], connections.GetUserConnectionIds(Alice));
        Assert.Equal(["a1"], await connections.GetUserConnectionIdsAsync(Alice));
    }

    [Fact]
    public async Task GetUserIdByConnectionId_KnownAndUnknown()
    {
        var repository = new Mock<IUserConnectionRepository>();
        repository.Setup(r => r.GetByConnectionId("a1")).Returns(Row("a1", Alice));
        repository.Setup(r => r.GetByConnectionIdAsync("a1", It.IsAny<CancellationToken>())).ReturnsAsync(Row("a1", Alice));
        var connections = new StorageUserConnections(repository.Object);

        Assert.Equal(Alice, connections.GetUserIdByConnectionId("a1"));
        Assert.Equal(Alice, await connections.GetUserIdByConnectionIdAsync("a1"));
        Assert.Null(connections.GetUserIdByConnectionId("nobody"));
        Assert.Null(await connections.GetUserIdByConnectionIdAsync("nobody"));
    }

    [Fact]
    public async Task GetUsersIds_UnknownConnection_Skipped()
    {
        var repository = new Mock<IUserConnectionRepository>();
        repository.Setup(r => r.GetByConnectionId("a1")).Returns(Row("a1", Alice));
        repository.Setup(r => r.GetByConnectionIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Row("a1", Alice)]);
        var connections = new StorageUserConnections(repository.Object);

        Assert.Equal([Alice], connections.GetUsersIdsByConnectionIds(["a1", "unknown"]));
        Assert.Equal([Alice], await connections.GetUsersIdsByConnectionIdsAsync(["a1", "unknown"]));
    }

    [Fact]
    public async Task GetUsersIdsByConnectionIdsAsync_SingleQuery()
    {
        var repository = new Mock<IUserConnectionRepository>();
        repository.Setup(r => r.GetByConnectionIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Row("a1", Alice), Row("a2", Alice), Row("b1", Bob)]);
        var connections = new StorageUserConnections(repository.Object);

        var users = await connections.GetUsersIdsByConnectionIdsAsync(["a1", "a2", "b1"]);

        Assert.Equal([Alice, Bob], users);
        repository.Verify(r => r.GetByConnectionIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(r => r.GetByConnectionIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetUsersConnectionsAsync_SequentialCalls()
    {
        var first = new TaskCompletionSource<List<UserConnection>>();
        var started = new List<string>();
        var repository = new Mock<IUserConnectionRepository>();
        repository.Setup(r => r.GetByUserIdAsync(Alice, It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                started.Add("alice");
                return first.Task;
            });
        repository.Setup(r => r.GetByUserIdAsync(Bob, It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                started.Add("bob");
                return Task.FromResult(new List<UserConnection> { Row("b1", Bob) });
            });
        var connections = new StorageUserConnections(repository.Object);

        var pending = connections.GetUsersConnectionsAsync([Alice, Bob]);
        await Task.Delay(50);

        // one DbContext allows one operation at a time: Bob's lookup must not start before Alice's finished
        Assert.Equal(["alice"], started);
        first.SetResult([Row("a1", Alice)]);
        Assert.Equal(["a1", "b1"], await pending);
    }

    [Fact]
    public void GetUsersConnections_Sync_ReturnsTheConnectionsOfAllUsers()
    {
        var repository = new Mock<IUserConnectionRepository>();
        repository.Setup(r => r.GetByUserId(Alice)).Returns([Row("a1", Alice)]);
        repository.Setup(r => r.GetByUserId(Bob)).Returns([Row("b1", Bob)]);

        Assert.Equal(["a1", "b1"], new StorageUserConnections(repository.Object).GetUsersConnections([Alice, Bob]));
    }

    [Fact]
    public async Task GetByConnectionIdsAsync_DefaultImplementation_AsksOneIdAfterTheOther()
    {
        var repository = new Mock<IUserConnectionRepository> { CallBase = true };
        repository.Setup(r => r.GetByConnectionIdAsync("a1", It.IsAny<CancellationToken>())).ReturnsAsync(Row("a1", Alice));
        repository.Setup(r => r.GetByConnectionIdAsync("gone", It.IsAny<CancellationToken>())).ReturnsAsync((UserConnection?)null);

        var found = await repository.Object.GetByConnectionIdsAsync(["a1", "gone"]);

        Assert.Equal("a1", Assert.Single(found).ConnectionId);
    }
}
