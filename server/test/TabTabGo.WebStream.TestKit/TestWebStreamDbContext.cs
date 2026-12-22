using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TabTabGo.WebStream.MessageStorage.EFCore;
using TabTabGo.WebStream.Notification.EFCore;

namespace TabTabGo.WebStream.TestKit;

/// <summary>A host context that registers the WebStream mappings, the way the README tells hosts to.</summary>
public class TestWebStreamDbContext(DbContextOptions<TestWebStreamDbContext> options) : DbContext(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite cannot compare DateTimeOffset values in SQL; the other providers can. A test-only workaround.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
        configurationBuilder.Properties<DateTimeOffset?>().HaveConversion<DateTimeOffsetToBinaryConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyWebStreamMessageStorage().ApplyWebStreamNotifications();
}
