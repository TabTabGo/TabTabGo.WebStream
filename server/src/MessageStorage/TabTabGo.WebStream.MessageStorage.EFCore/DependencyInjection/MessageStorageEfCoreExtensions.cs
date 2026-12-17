using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.MessageStorage;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.MessageStorage.EFCore.Internal;
using TabTabGo.WebStream.MessageStorage.EFCore.Repositories;
using TabTabGo.WebStream.MessageStorage.Repository;
using TabTabGo.WebStream.MessageStorage.Services;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Chooses EF Core as the store of message storage.</summary>
public static class MessageStorageEfCoreExtensions
{
    /// <summary>
    /// Stores connections and messages through <typeparamref name="TContext"/>. The repositories are registered with
    /// <c>TryAdd</c>, so a repository the host registered first is kept. The host also registers its <c>IUnitOfWork</c>.
    /// </summary>
    /// <typeparam name="TContext">The host's context; it must map the entities (<c>ApplyWebStreamMessageStorage</c>).</typeparam>
    /// <param name="builder">The builder returned by <c>AddMessageStorage</c>.</param>
    /// <returns>The WebStream builder, so the chain continues.</returns>
    public static IWebStreamBuilder UseEntityFrameworkCore<TContext>(this IWebStreamMessageStorageBuilder builder)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;
        services.TryAddScoped<IUserConnectionRepository>(sp => new EfUserConnectionRepository(sp.GetRequiredService<TContext>()));
        services.TryAddScoped<IMessageRepository>(sp => new EfMessageRepository(sp.GetRequiredService<TContext>()));
        services.TryAddScoped<IUserStreamStorageMessageRepository>(sp => new EfUserWebStreamStorageMessageRepository(sp.GetRequiredService<TContext>()));
        services.TryAddScoped<IMessageStorageUnitOfWork>(sp => new EfMessageStorageUnitOfWork<TContext>(sp.GetRequiredService<TContext>()));
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<MessageStorageOptions>, EfCoreMessageStorageValidator<TContext>>());
        return builder.WebStream;
    }

    /// <summary>
    /// Fails at host start, naming the fix, when <typeparamref name="TContext"/> is not registered or its model lacks the
    /// entities storage writes: <c>UserConnection</c> always, the two message entities when messages are persisted.
    /// </summary>
    private sealed class EfCoreMessageStorageValidator<TContext>(IServiceProvider provider, IServiceProviderIsService isService)
        : IValidateOptions<MessageStorageOptions>
        where TContext : DbContext
    {
        public ValidateOptionsResult Validate(string? name, MessageStorageOptions options)
        {
            if (!isService.IsService(typeof(TContext)))
            {
                return ValidateOptionsResult.Fail(
                    $"UseEntityFrameworkCore<{typeof(TContext).Name}>() needs {typeof(TContext).FullName} in the service collection: "
                    + $"call services.AddDbContext<{typeof(TContext).Name}>(...).");
            }

            Microsoft.EntityFrameworkCore.Metadata.IModel model;
            try
            {
                using var scope = provider.CreateScope();
                model = scope.ServiceProvider.GetRequiredService<TContext>().Model;
            }
            catch (Exception)
            {
                // a database that is down at start must not block start-up; the first use reports it
                return ValidateOptionsResult.Success;
            }

            var required = options.PersistMessages
                ? new[] { typeof(UserConnection), typeof(WebStreamStorageMessage), typeof(UserWebStreamStorageMessage) }
                : [typeof(UserConnection)];
            var missing = required.Where(type => model.FindEntityType(type) is null).Select(type => type.Name).ToList();
            return missing.Count == 0
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail(
                    $"{typeof(TContext).FullName} does not map {string.Join(", ", missing)}: call modelBuilder.ApplyWebStreamMessageStorage() "
                    + "in OnModelCreating.");
        }
    }
}
