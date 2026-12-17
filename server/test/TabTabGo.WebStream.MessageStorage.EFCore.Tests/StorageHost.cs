using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TabTabGo.Core.Data;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Tests;

/// <summary>A delivery target for the host under test.</summary>
public sealed class Delivery : RecordingPushEvent;

/// <summary>A host with WebStream, message storage on EF Core and the test context over one in-memory SQLite database.</summary>
public sealed class StorageHost : IDisposable
{
    private readonly SqliteFixture _database = new();
    private readonly ServiceProvider _provider;

    public StorageHost(bool persistMessages = true, Action<IServiceCollection, SqliteFixture>? before = null)
    {
        var services = new ServiceCollection();
        services.AddDbContext<TestWebStreamDbContext>(o => o.UseSqlite(_database.Connection));
        services.AddScoped<IUnitOfWork>(sp => new TestUnitOfWork(sp.GetRequiredService<TestWebStreamDbContext>()));
        before?.Invoke(services, _database);
        services.AddWebStream()
            .AddPushEvent<Delivery>()
            .AddMessageStorage(o => o.PersistMessages = persistMessages)
            .UseEntityFrameworkCore<TestWebStreamDbContext>();
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    public SqliteFixture Database => _database;

    public IServiceScope CreateScope() => _provider.CreateScope();

    public TestWebStreamDbContext Fresh() => _database.CreateContext();

    public static UserConnection Connection(string connectionId, UserIdData user, DateTimeOffset updated) =>
        new()
        {
            ConnectionId = connectionId,
            UserId = user.UserId,
            TenantId = user.TenantId,
            UpdatedDate = updated,
            CreatedBy = user.UserId,
            UpdatedBy = user.UserId,
        };

    public void Dispose()
    {
        _provider.Dispose();
        _database.Dispose();
    }
}
