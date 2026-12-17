using Microsoft.EntityFrameworkCore;

namespace TabTabGo.WebStream.MessageStorage.EFCore;

/// <summary>Registers the message-storage mappings in the host's model.</summary>
public static class ModelBuilderExtensions
{
    /// <summary>Maps <c>user_connections</c>, <c>stream_messages</c> and <c>user_stream_messages</c>. Ships no migration.</summary>
    /// <param name="modelBuilder">The model builder of the host's context.</param>
    public static ModelBuilder ApplyWebStreamMessageStorage(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        throw new NotImplementedException(); // TODO: stub for the WS-40 tests
    }
}
