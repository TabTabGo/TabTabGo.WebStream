using Microsoft.EntityFrameworkCore;
using TabTabGo.WebStream.MessageStorage.EFCore.Mappers;
using TabTabGo.WebStream.MessageStorage.Entites;

namespace TabTabGo.WebStream.MessageStorage.EFCore;

/// <summary>Registers the message-storage mappings in the host's model.</summary>
public static class ModelBuilderExtensions
{
    /// <summary>
    /// Maps <c>user_connections</c>, <c>stream_messages</c> and <c>user_stream_messages</c>. The library ships no migration:
    /// the host generates its own and applies it under its own approval.
    /// </summary>
    /// <param name="modelBuilder">The model builder of the host's context.</param>
    public static ModelBuilder ApplyWebStreamMessageStorage(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.Entity<UserConnection>().DataMapperBuilder();
        modelBuilder.ApplyConfiguration(new WebStreamStorageMessageMapper());
        modelBuilder.ApplyConfiguration(new UserWebStreamStorageMessageMapper());
        return modelBuilder;
    }
}
