using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using TabTabGo.Core.Data;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.MessageStorage.Repository;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Tests;

public class PersistenceTests
{
    private static readonly UserIdData Alice = UserIdData.From("alice", "t1");
    private static readonly UserIdData Bob = UserIdData.From("bob", "t1");

    [Fact]
    public async Task PushToStorage_PersistsMessageAndRecipients()
    {
        using var host = new StorageHost();
        using var scope = host.CreateScope();
        var message = new WebStreamMessage("invoice.paid", new { Amount = 12 });

        await scope.ServiceProvider.GetRequiredService<IPushEvent>().PushToUserAsync([Alice, Bob, Alice], message);

        using var reader = host.Fresh();
        var stored = reader.Set<WebStreamStorageMessage>().Single();
        Assert.Equal(message.Id, stored.Id);
        Assert.Equal("invoice.paid", stored.EventName);
        Assert.Equal(Direction.Out, stored.MessageDirection);
        Assert.Equal(["alice", "bob"], reader.Set<UserWebStreamStorageMessage>().Select(r => r.UserId).ToList().Order());
        Assert.All(reader.Set<UserWebStreamStorageMessage>().ToList(), r => Assert.Equal(message.Id, r.MessageId));
        Assert.Equal(["PushToUserAsync"], scope.ServiceProvider.GetRequiredService<Delivery>().Calls.Select(c => c.Split(':')[1]));
    }

    [Fact]
    public async Task PushToStorage_ByConnection_StoresTheMessageForTheUserOfTheConnection()
    {
        using var host = new StorageHost();
        using (var context = host.Fresh())
        {
            context.Add(StorageHost.Connection("a1", Alice, DateTimeOffset.UtcNow));
            context.SaveChanges();
        }

        using var scope = host.CreateScope();
        var push = scope.ServiceProvider.GetRequiredService<IPushEvent>();
        await push.PushAsync("a1", new WebStreamMessage("e", 1));
        await push.PushAsync(["a1"], new WebStreamMessage("e", 2));
        await push.PushAsync("unknown", new WebStreamMessage("e", 3));

        using var reader = host.Fresh();
        Assert.Equal(2, reader.Set<UserWebStreamStorageMessage>().Count(r => r.UserId == "alice"));
        Assert.Equal(2, reader.Set<WebStreamStorageMessage>().Count());
    }

    [Fact]
    public async Task PushToStorage_PersistMessagesOff_StoresNothingButStillDelivers()
    {
        using var host = new StorageHost(persistMessages: false);
        using var scope = host.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IPushEvent>().PushToUserAsync(Alice, new WebStreamMessage("e", 1));

        using var reader = host.Fresh();
        Assert.Empty(reader.Set<WebStreamStorageMessage>());
        Assert.Single(scope.ServiceProvider.GetRequiredService<Delivery>().Calls);
    }

    [Fact]
    public async Task Persister_SameMessagePushedTwice_OneMessageRowTwoRecipientRows()
    {
        using var host = new StorageHost();
        using var scope = host.CreateScope();
        var push = scope.ServiceProvider.GetRequiredService<IPushEvent>();
        var message = new WebStreamMessage("e", 1);

        await push.PushToUserAsync(Alice, message);
        await push.PushToUserAsync(Bob, message);

        using var reader = host.Fresh();
        Assert.Single(reader.Set<WebStreamStorageMessage>());
        Assert.Equal(2, reader.Set<UserWebStreamStorageMessage>().Count());
    }

    [Fact]
    public async Task Persister_ConcurrentSameMessage_OneRow()
    {
        using var host = new StorageHost();
        var message = new WebStreamStorageMessage { Id = Guid.NewGuid(), EventName = "e", Message = "m" };
        // the competing writer inserts the row between this context's existence check and its insert: the duplicate key race
        var racer = new InsertBeforeSave(host.Database, new WebStreamStorageMessage { Id = message.Id, EventName = "e", Message = "m" });
        using var context = host.Database.CreateContext(racer);
        IMessageRepository repository = new Repositories.EfMessageRepository(context);

        await repository.InsertIfMissingAsync(message);

        using var reader = host.Fresh();
        Assert.Equal(1, racer.Fired);
        Assert.Single(reader.Set<WebStreamStorageMessage>());
    }

    [Fact]
    public async Task InsertIfMissing_ExistingRow_IsLeftAlone()
    {
        using var host = new StorageHost();
        var id = Guid.NewGuid();
        using (var writer = host.Fresh())
        {
            writer.Add(new WebStreamStorageMessage { Id = id, EventName = "first", Message = "m" });
            writer.SaveChanges();
        }

        using var context = host.Fresh();
        await ((IMessageRepository)new Repositories.EfMessageRepository(context)).InsertIfMissingAsync(new WebStreamStorageMessage { Id = id, EventName = "second", Message = "m" });

        using var reader = host.Fresh();
        Assert.Equal("first", reader.Set<WebStreamStorageMessage>().Single().EventName);
    }

    [Fact]
    public async Task InsertIfMissing_OtherDatabaseError_Propagates()
    {
        using var host = new StorageHost();
        using var context = host.Fresh();
        context.Database.ExecuteSqlRaw("DROP TABLE stream_messages"); // throw-away in-memory database of this test only

        await Assert.ThrowsAnyAsync<Exception>(() =>
            ((IMessageRepository)new Repositories.EfMessageRepository(context)).InsertIfMissingAsync(new WebStreamStorageMessage { Id = Guid.NewGuid(), EventName = "e", Message = "m" }));
    }

    private sealed class InsertBeforeSave(SqliteFixture database, WebStreamStorageMessage competing) : SaveChangesInterceptor
    {
        public int Fired { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Fired == 0)
            {
                Fired++;
                using var other = database.CreateContext();
                other.Add(competing);
                other.SaveChanges();
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
