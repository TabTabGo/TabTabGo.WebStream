using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace TabTabGo.WebStream.TestKit;

/// <summary>
/// One throw-away in-memory SQLite database. Contexts created from it share the open connection, so several contexts see
/// the same data. The schema is created by <c>EnsureCreated</c> on this private database only; no migration is involved.
/// </summary>
public sealed class SqliteFixture : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public SqliteFixture()
    {
        _connection.Open();
        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    /// <summary>The open connection every context of this fixture shares.</summary>
    public SqliteConnection Connection => _connection;

    /// <summary>Creates a new context on the shared connection.</summary>
    public TestWebStreamDbContext CreateContext(params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<TestWebStreamDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(interceptors)
            .Options;
        return new TestWebStreamDbContext(options);
    }

    /// <summary>
    /// Builds the model on a fresh internal service provider (so EF's per-process model cache cannot hide it) and returns the
    /// messages of the model warnings with the given EF event id, for example 10620 (a converted collection without a comparer).
    /// </summary>
    public List<string> ModelWarnings(int eventId)
    {
        var logged = new List<string>();
        var options = new DbContextOptionsBuilder<TestWebStreamDbContext>()
            .UseSqlite(_connection)
            .EnableServiceProviderCaching(false)
            .LogTo(logged.Add, (id, _) => id.Id == eventId)
            .Options;
        using var context = new TestWebStreamDbContext(options);
        _ = context.Model;
        return logged;
    }

    public void Dispose() => _connection.Dispose();
}
