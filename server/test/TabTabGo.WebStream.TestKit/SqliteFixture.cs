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

    public void Dispose() => _connection.Dispose();
}
