using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using TabTabGo.Core.Data;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.MessageStorage.EFCore.Mappers;
using TabTabGo.WebStream.MessageStorage.Services;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Tests;

/// <summary>The A5 review fixes (spec 14.5): recipients, purge, save boundary, mapping check, async unregister.</summary>
public class ReviewFixTests
{
    private static readonly UserIdData Alice = UserIdData.From("alice", "t1");
    private static readonly UserIdData Bob = UserIdData.From("bob", "t1");
    private static readonly UserIdData Carol = UserIdData.From("carol", "t1");

    [Fact]
    public async Task Persister_SameMessageSameUserTwice_OneRecipientRow()
    {
        using var host = new StorageHost();
        var message = new WebStreamMessage("e", 1);

        for (var i = 0; i < 2; i++)
        {
            using var scope = host.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IPushEvent>().PushToUserAsync(Alice, message);
        }

        using var reader = host.Fresh();
        Assert.Single(reader.Set<WebStreamStorageMessage>());
        Assert.Single(reader.Set<UserWebStreamStorageMessage>());
    }

    [Fact]
    public async Task Persister_SameMessageOverlappingUsers_OnlyTheMissingRecipientsAreAdded()
    {
        using var host = new StorageHost();
        var message = new WebStreamMessage("e", 1);
        using (var first = host.CreateScope())
        {
            await first.ServiceProvider.GetRequiredService<IPushEvent>().PushToUserAsync([Alice, Bob], message);
        }

        using (var second = host.CreateScope())
        {
            await second.ServiceProvider.GetRequiredService<IPushEvent>().PushToUserAsync([Alice, Bob, Carol], message);
        }

        using var reader = host.Fresh();
        Assert.Equal(["alice", "bob", "carol"], reader.Set<UserWebStreamStorageMessage>().Select(r => r.UserId).ToList().Order());
    }

    [Fact]
    public async Task Probe_ReRegisteredLiveConnection_SurvivesPurge()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero));
        using var host = new StorageHost(before: (services, _) => services.AddSingleton<TimeProvider>(clock));
        using (var scope = host.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IConnectionManager>().RegisterConnectionAsync("live", Alice);
            await scope.ServiceProvider.GetRequiredService<IConnectionManager>().RegisterConnectionAsync("dead", Bob);
        }

        clock.Advance(TimeSpan.FromDays(2));
        using (var scope = host.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IConnectionManager>().ReRegisterConnectionAsync("live", Alice);
        }

        int purged;
        using (var scope = host.CreateScope())
        {
            purged = await scope.ServiceProvider.GetRequiredService<IUserConnectionMaintenance>()
                .PurgeConnectionsAsync(clock.GetUtcNow().AddDays(-1));
        }

        using var reader = host.Fresh();
        Assert.Equal(1, purged);
        Assert.Equal(["live"], reader.Set<UserConnection>().Select(c => c.ConnectionId).ToList());
    }

    [Fact]
    public async Task Purge_ReturnsTheCountAndIncludesDisabledRows()
    {
        using var host = new StorageHost();
        var cutoff = new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);
        using (var context = host.Fresh())
        {
            var disabled = StorageHost.Connection("disabled", Alice, cutoff.AddDays(-5));
            disabled.IsEnabled = false;
            context.AddRange(disabled, StorageHost.Connection("old", Bob, cutoff.AddDays(-1)), StorageHost.Connection("new", Bob, cutoff.AddDays(1)));
            context.SaveChanges();
        }

        using var scope = host.CreateScope();
        var purged = await scope.ServiceProvider.GetRequiredService<IUserConnectionMaintenance>().PurgeConnectionsAsync(cutoff);

        using var reader = host.Fresh();
        Assert.Equal(2, purged);
        Assert.Equal(["new"], reader.Set<UserConnection>().IgnoreQueryFilters().Select(c => c.ConnectionId).ToList());
    }

    [Fact]
    public async Task Probe_UnitOfWorkOnAnotherContext_ConnectionStillStored()
    {
        using var host = new StorageHost(before: (services, database) =>
            services.AddScoped<IUnitOfWork>(_ => new TestUnitOfWork(database.CreateContext()))); // a different context than TContext
        using (var scope = host.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IConnectionManager>().RegisterConnectionAsync("c1", Alice);
            await scope.ServiceProvider.GetRequiredService<IPushEvent>().PushToUserAsync(Alice, new WebStreamMessage("e", 1));
        }

        using var reader = host.Fresh();
        Assert.Equal(["c1"], reader.Set<UserConnection>().Select(c => c.ConnectionId).ToList());
        Assert.Single(reader.Set<UserWebStreamStorageMessage>());
    }

    [Fact]
    public void UseEntityFrameworkCore_BindsTheSaveBoundaryToTContext_AndHostsNeedNoUnitOfWork()
    {
        var services = new ServiceCollection();
        services.AddDbContext<TestWebStreamDbContext>(o => o.UseSqlite("DataSource=:memory:"));
        services.AddWebStream().AddPushEvent<Delivery>().AddMessageStorage().UseEntityFrameworkCore<TestWebStreamDbContext>();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        provider.GetRequiredService<IStartupValidator>().Validate();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IMessageStorageUnitOfWork>());
    }

    [Fact]
    public void SaveBoundary_SavesTheContext()
    {
        using var host = new StorageHost();
        using var scope = host.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<TestWebStreamDbContext>();
        var port = scope.ServiceProvider.GetRequiredService<IMessageStorageUnitOfWork>();

        context.Add(StorageHost.Connection("c1", Alice, DateTimeOffset.UtcNow));
        port.SaveChanges();

        using var reader = host.Fresh();
        Assert.Single(reader.Set<UserConnection>());
    }

    [Fact]
    public void ContextWithoutTheMapping_FailsAtStart_NamingApplyWebStreamMessageStorage()
    {
        var services = new ServiceCollection();
        services.AddDbContext<BareContext>(o => o.UseSqlite("DataSource=:memory:"));
        services.AddWebStream().AddPushEvent<Delivery>().AddMessageStorage().UseEntityFrameworkCore<BareContext>();
        using var provider = services.BuildServiceProvider();

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains("ApplyWebStreamMessageStorage()", string.Join(' ', failure.Failures));
    }

    [Fact]
    public void ContextMappingOnlyConnections_FailsOnlyWhenMessagesArePersisted()
    {
        var persisting = new ServiceCollection();
        persisting.AddDbContext<ConnectionsOnlyContext>(o => o.UseSqlite("DataSource=:memory:"));
        persisting.AddWebStream().AddPushEvent<Delivery>().AddMessageStorage(o => o.PersistMessages = true).UseEntityFrameworkCore<ConnectionsOnlyContext>();
        var connectionsOnly = new ServiceCollection();
        connectionsOnly.AddDbContext<ConnectionsOnlyContext>(o => o.UseSqlite("DataSource=:memory:"));
        connectionsOnly.AddWebStream().AddPushEvent<Delivery>().AddMessageStorage().UseEntityFrameworkCore<ConnectionsOnlyContext>();
        using var first = persisting.BuildServiceProvider();
        using var second = connectionsOnly.BuildServiceProvider();

        var failure = Assert.Throws<OptionsValidationException>(() => first.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains("ApplyWebStreamMessageStorage()", string.Join(' ', failure.Failures));
        second.GetRequiredService<IStartupValidator>().Validate();
    }

    [Fact]
    public async Task UnRegister_Async_DeletesOnlyThatConnectionOfThatUser()
    {
        using var host = new StorageHost();
        using (var context = host.Fresh())
        {
            context.AddRange(
                StorageHost.Connection("c1", Alice, DateTimeOffset.UtcNow),
                StorageHost.Connection("c1", Bob, DateTimeOffset.UtcNow),
                StorageHost.Connection("c2", Alice, DateTimeOffset.UtcNow));
            context.SaveChanges();
        }

        using (var scope = host.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IConnectionManager>().UnRegisterConnectionAsync("c1", Alice);
        }

        using var reader = host.Fresh();
        Assert.Equal(["c1:bob", "c2:alice"], reader.Set<UserConnection>().Select(c => c.ConnectionId + ":" + c.UserId).ToList().Order());
    }

    [Fact]
    public async Task GetByMessageAndUsersAsync_IsOneQuery_ScopedToTheMessageAndTenant()
    {
        using var host = new StorageHost();
        var message = new WebStreamStorageMessage { Id = Guid.NewGuid(), EventName = "e", Message = "m" };
        var other = new WebStreamStorageMessage { Id = Guid.NewGuid(), EventName = "e", Message = "m" };
        using (var context = host.Fresh())
        {
            context.AddRange(message, other);
            context.AddRange(
                new UserWebStreamStorageMessage { MessageId = message.Id, UserId = "alice", TenantId = "t1" },
                new UserWebStreamStorageMessage { MessageId = message.Id, UserId = "alice", TenantId = "t2" },
                new UserWebStreamStorageMessage { MessageId = other.Id, UserId = "bob", TenantId = "t1" });
            context.SaveChanges();
        }

        var counter = new CommandCountingInterceptor();
        using var counted = host.Database.CreateContext(counter);
        TabTabGo.WebStream.MessageStorage.Repository.IUserStreamStorageMessageRepository repository =
            new Repositories.EfUserWebStreamStorageMessageRepository(counted);

        var rows = await repository.GetByMessageAndUsersAsync(message.Id, [Alice, Bob, Carol]);

        Assert.Equal(["alice"], rows.Select(r => r.UserId));
        Assert.Equal("t1", Assert.Single(rows).TenantId);
        Assert.Equal(1, counter.Selects);
    }

    [Fact]
    public async Task Inbound_Connected_KnownIdOtherUser_MovesToNewUser()
    {
        using var host = new StorageHost();
        const string id = "push:device-1";
        using (var scope = host.CreateScope())
        {
            var inbound = scope.ServiceProvider.GetRequiredService<IWebStreamInbound>();
            await inbound.ConnectedAsync(new WebStreamConnection("push", id, Alice));
        }

        using (var scope = host.CreateScope())
        {
            var inbound = scope.ServiceProvider.GetRequiredService<IWebStreamInbound>();
            await inbound.ConnectedAsync(new WebStreamConnection("push", id, Bob, new Dictionary<string, object> { ["Host"] = "h" }));
        }

        using var reader = host.Fresh();
        var rows = reader.Set<UserConnection>().ToList();
        var owner = Assert.Single(rows);
        Assert.Equal(id, owner.ConnectionId);
        Assert.Equal("bob", owner.UserId);
        Assert.Equal("h", owner.ExtraProperties["Host"]?.ToString());
    }

    [Fact]
    public void ContextThatCannotBeCreatedAtStart_SkipsTheMappingCheck()
    {
        // a database that is down at start must not block start-up (R-20); the first use reports it
        var services = new ServiceCollection();
        services.AddScoped<TestWebStreamDbContext>(_ => throw new InvalidOperationException("database down"));
        services.AddWebStream().AddPushEvent<Delivery>().AddMessageStorage().UseEntityFrameworkCore<TestWebStreamDbContext>();
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IStartupValidator>().Validate();
    }

    private sealed class BareContext(DbContextOptions<BareContext> options) : DbContext(options);

    private sealed class ConnectionsOnlyContext(DbContextOptions<ConnectionsOnlyContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<UserConnection>().DataMapperBuilder();
    }
}
