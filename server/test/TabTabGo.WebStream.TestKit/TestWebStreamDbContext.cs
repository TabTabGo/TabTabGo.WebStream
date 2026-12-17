using Microsoft.EntityFrameworkCore;
using TabTabGo.WebStream.MessageStorage.EFCore;

namespace TabTabGo.WebStream.TestKit;

/// <summary>A host context that registers the WebStream mappings, the way the README tells hosts to.</summary>
public class TestWebStreamDbContext(DbContextOptions<TestWebStreamDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyWebStreamMessageStorage();
}
