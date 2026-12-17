using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TabTabGo.WebStream.MessageStorage.EFCore;
using TabTabGo.WebStream.Notification.EFCore;

namespace TabTabGo.WebStream.TestApp;

/// <summary>The host context: it owns the WebStream tables, so the host also owns their migrations.</summary>
public class SampleDbContext(DbContextOptions<SampleDbContext> options) : DbContext(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite cannot compare DateTimeOffset values in SQL; a sample-only workaround for this provider.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
        configurationBuilder.Properties<DateTimeOffset?>().HaveConversion<DateTimeOffsetToBinaryConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyWebStreamMessageStorage().ApplyWebStreamNotifications();
}
