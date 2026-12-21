using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.MessageStorage.Repository;
using TabTabGo.WebStream.MessageStorage.Services;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Tests;

public class RepositoryTests
{
    private static readonly UserIdData Alice = UserIdData.From("alice", "t1");
    private static readonly UserIdData Bob = UserIdData.From("bob", "t1");
    private static readonly UserIdData AliceOtherTenant = UserIdData.From("alice", "t2");
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    private static void Seed(StorageHost host, params UserConnection[] rows)
    {
        using var context = host.Fresh();
        context.AddRange(rows);
        context.SaveChanges();
    }

    [Fact]
    public async Task UserConnectionRepository_ReadsByUserAndConnection_ScopedByTenant()
    {
        using var host = new StorageHost();
        Seed(host,
            StorageHost.Connection("a1", Alice, Now), StorageHost.Connection("a2", Alice, Now),
            StorageHost.Connection("x1", AliceOtherTenant, Now), StorageHost.Connection("b1", Bob, Now));
        using var scope = host.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IUserConnectionRepository>();

        Assert.Equal(["a1", "a2"], repository.GetByUserId(Alice).Select(c => c.ConnectionId).Order());
        Assert.Equal(["a1", "a2"], (await repository.GetByUserIdAsync(Alice)).Select(c => c.ConnectionId).Order());
        Assert.Equal(["x1"], (await repository.GetByUserIdAsync(AliceOtherTenant)).Select(c => c.ConnectionId));
        Assert.Equal("b1", repository.GetByConnectionId("b1")!.ConnectionId);
        Assert.Equal("b1", (await repository.GetByConnectionIdAsync("b1"))!.ConnectionId);
        Assert.Null(repository.GetByConnectionId("nope"));
        Assert.Null(await repository.GetByConnectionIdAsync("nope"));
    }

    [Fact]
    public async Task GetByConnectionIdsAsync_IsOneQuery_AndSkipsUnknownIds()
    {
        using var host = new StorageHost();
        Seed(host, StorageHost.Connection("a1", Alice, Now), StorageHost.Connection("a2", Alice, Now), StorageHost.Connection("b1", Bob, Now));
        var counter = new CommandCountingInterceptor();
        using var context = host.Database.CreateContext(counter);
        IUserConnectionRepository repository = new Repositories.EfUserConnectionRepository(context);

        var rows = await repository.GetByConnectionIdsAsync(["a1", "b1", "unknown"]);

        Assert.Equal(["a1", "b1"], rows.Select(r => r.ConnectionId).Order());
        Assert.Equal(1, counter.Selects);
    }

    [Fact]
    public async Task GetUsersIdsByConnectionIdsAsync_SingleQuery()
    {
        using var host = new StorageHost();
        Seed(host, StorageHost.Connection("a1", Alice, Now), StorageHost.Connection("a2", Alice, Now), StorageHost.Connection("b1", Bob, Now));
        var counter = new CommandCountingInterceptor();
        using var context = host.Database.CreateContext(counter);
        var connections = new StorageUserConnections(new Repositories.EfUserConnectionRepository(context));

        var users = await connections.GetUsersIdsByConnectionIdsAsync(["a1", "a2", "b1", "unknown"]);

        Assert.Equal([Alice, Bob], users.OrderBy(u => u.UserId));
        Assert.Equal(1, counter.Selects);
    }

    [Fact]
    public async Task GetUsersConnectionsAsync_ThroughEf_ReturnsAllConnectionsOfAllUsers()
    {
        using var host = new StorageHost();
        Seed(host, StorageHost.Connection("a1", Alice, Now), StorageHost.Connection("b1", Bob, Now), StorageHost.Connection("x1", AliceOtherTenant, Now));
        using var scope = host.CreateScope();
        var connections = new StorageUserConnections(scope.ServiceProvider.GetRequiredService<IUserConnectionRepository>());

        Assert.Equal(["a1", "b1"], (await connections.GetUsersConnectionsAsync([Alice, Bob])).Order());
    }

    [Fact]
    public async Task MessageRepository_GetByUserId_ReturnsTheMessagesOfTheUser()
    {
        using var host = new StorageHost();
        var message = new WebStreamStorageMessage { Id = Guid.NewGuid(), EventName = "e", Message = "m" };
        using (var context = host.Fresh())
        {
            context.Add(message);
            context.Add(new UserWebStreamStorageMessage { MessageId = message.Id, UserId = "alice", TenantId = "t1" });
            context.Add(new UserWebStreamStorageMessage { MessageId = message.Id, UserId = "alice", TenantId = "t2" });
            context.SaveChanges();
        }

        using var scope = host.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IMessageRepository>();

        Assert.Equal(message.Id, Assert.Single(repository.GetByUserId(Alice)).Id);
        Assert.Equal(message.Id, Assert.Single(await repository.GetByUserIdAsync(Alice)).Id);
        Assert.Empty(await repository.GetByUserIdAsync(Bob));
    }

    [Fact]
    public async Task UserStreamMessageRepository_ReadsByUserAndMessage_ScopedByTenant()
    {
        using var host = new StorageHost();
        var message = new WebStreamStorageMessage { Id = Guid.NewGuid(), EventName = "e", Message = "m" };
        using (var context = host.Fresh())
        {
            context.Add(message);
            context.Add(new UserWebStreamStorageMessage { MessageId = message.Id, UserId = "alice", TenantId = "t1" });
            context.SaveChanges();
        }

        using var scope = host.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IUserStreamStorageMessageRepository>();

        Assert.Single(repository.GetByUserId(Alice));
        Assert.Single(await repository.GetByUserIdAsync(Alice));
        Assert.Empty(await repository.GetByUserIdAsync(AliceOtherTenant));
        Assert.NotNull(repository.GetByUserIdAndNotificationId(Alice, message.Id));
        Assert.NotNull(await repository.GetByUserIdAndNotificationIdAsync(Alice, message.Id));
        Assert.Null(await repository.GetByUserIdAndNotificationIdAsync(AliceOtherTenant, message.Id));
    }

    [Fact]
    public async Task Purge_RemovesOlderThan_KeepsRecent()
    {
        using var host = new StorageHost();
        Seed(host,
            StorageHost.Connection("old1", Alice, Now.AddDays(-10)),
            StorageHost.Connection("old2", Bob, Now.AddDays(-2)),
            StorageHost.Connection("recent", Alice, Now.AddHours(-1)),
            StorageHost.Connection("edge", Bob, Now.AddDays(-1)));
        using var scope = host.CreateScope();
        using var source = new CancellationTokenSource();

        await scope.ServiceProvider.GetRequiredService<IUserConnectionMaintenance>()
            .PurgeConnectionsAsync(Now.AddDays(-1), source.Token);

        using var reader = host.Fresh();
        Assert.Equal(["edge", "recent"], reader.Set<UserConnection>().IgnoreQueryFilters().Select(c => c.ConnectionId).ToList().Order());
    }
}
