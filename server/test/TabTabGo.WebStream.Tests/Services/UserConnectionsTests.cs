using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.UserConnectionsServices;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.Tests.Services;

public class UserConnectionsTests
{
    private static readonly UserIdData Alice = UserIdData.From("alice", "t1");
    private static readonly UserIdData Bob = UserIdData.From("bob", "t1");

    [Fact]
    public async Task UserConnections_NoProviders_Empty()
    {
        var composite = new UserConnections([]);
        var ct = CancellationToken.None;

        Assert.Empty(composite.GetUserConnectionIds(Alice));
        Assert.Empty(await composite.GetUserConnectionIdsAsync(Alice, ct));
        Assert.Null(composite.GetUserIdByConnectionId("c1"));
        Assert.Null(await composite.GetUserIdByConnectionIdAsync("c1", ct));
        Assert.Empty(composite.GetUsersConnections([Alice]));
        Assert.Empty(await composite.GetUsersConnectionsAsync([Alice], ct));
        Assert.Empty(composite.GetUsersIdsByConnectionIds(["c1"]));
        Assert.Empty(await composite.GetUsersIdsByConnectionIdsAsync(["c1"], ct));
    }

    [Fact]
    public async Task UserConnections_UnionAcrossProviders()
    {
        var first = new InMemoryUserConnections(("c1", Alice), ("c2", Alice), ("c3", Bob));
        var second = new InMemoryUserConnections(("c2", Alice), ("c4", Alice), ("c5", Bob));
        var composite = new UserConnections([first, second]);
        var ct = CancellationToken.None;

        Assert.Equal(["c1", "c2", "c4"], composite.GetUserConnectionIds(Alice));
        Assert.Equal(["c1", "c2", "c4"], await composite.GetUserConnectionIdsAsync(Alice, ct));
        Assert.Equal(["c1", "c2", "c4", "c3", "c5"], composite.GetUsersConnections([Alice, Bob]));
        Assert.Equal(["c1", "c2", "c4", "c3", "c5"], await composite.GetUsersConnectionsAsync([Alice, Bob], ct));
        Assert.Equal([Alice, Bob], composite.GetUsersIdsByConnectionIds(["c1", "c2", "c3", "c5"]));
        Assert.Equal([Alice, Bob], await composite.GetUsersIdsByConnectionIdsAsync(["c1", "c3", "c4"], ct));
    }

    [Fact]
    public async Task UserConnections_UserOfConnection_FirstNonNull()
    {
        var empty = new InMemoryUserConnections();
        var holder = new InMemoryUserConnections(("c1", Bob));
        var other = new InMemoryUserConnections(("c1", Alice));
        var composite = new UserConnections([empty, holder, other]);

        Assert.Equal(Bob, composite.GetUserIdByConnectionId("c1"));
        Assert.Equal(Bob, await composite.GetUserIdByConnectionIdAsync("c1", CancellationToken.None));
        Assert.Null(composite.GetUserIdByConnectionId("unknown"));
    }

    [Fact]
    public void UserConnections_ConnectionIds_AreComparedOrdinal()
    {
        var first = new InMemoryUserConnections(("abc", Alice));
        var second = new InMemoryUserConnections(("ABC", Alice));

        var ids = new UserConnections([first, second]).GetUserConnectionIds(Alice);

        Assert.Equal(["abc", "ABC"], ids);
    }
}
