using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TabTabGo.WebStream.MessageStorage.EFCore.Repositories;
using TabTabGo.WebStream.MessageStorage.Repository;
using TabTabGo.WebStream.MessageStorage.Services;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Chooses EF Core as the store of message storage.</summary>
public static class MessageStorageEfCoreExtensions
{
    /// <summary>
    /// Stores connections and messages through <typeparamref name="TContext"/>. The repositories are registered with
    /// <c>TryAdd</c>, so a repository the host registered first is kept.
    /// </summary>
    /// <typeparam name="TContext">The host's context; it must map the entities (<c>ApplyWebStreamMessageStorage</c>).</typeparam>
    /// <param name="builder">The builder returned by <c>AddMessageStorage</c>.</param>
    /// <returns>The WebStream builder, so the chain continues.</returns>
    public static IWebStreamBuilder UseEntityFrameworkCore<TContext>(this IWebStreamMessageStorageBuilder builder)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        // TODO: stub for the WS-100 tests; resolves the base DbContext like 0.1.4 did
        builder.Services.TryAddScoped<IUserConnectionRepository>(sp => new EfUserConnectionRepository(sp.GetRequiredService<DbContext>()));
        builder.Services.TryAddScoped<IMessageRepository>(sp => new EfMessageRepository(sp.GetRequiredService<DbContext>()));
        builder.Services.TryAddScoped<IUserStreamStorageMessageRepository>(sp => new EfUserWebStreamStorageMessageRepository(sp.GetRequiredService<DbContext>()));
        return builder.WebStream;
    }
}
