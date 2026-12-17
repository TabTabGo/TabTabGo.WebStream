using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.Notification;
using TabTabGo.WebStream.Notification.EFCore.DependencyInjection;
using TabTabGo.WebStream.Notification.EFCore.Repositories;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Repository;
using TabTabGo.WebStream.Notification.Services;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Chooses EF Core as the store of the notification inbox.</summary>
public static class NotificationEfCoreExtensions
{
    /// <summary>
    /// Stores notifications through <typeparamref name="TContext"/>. The repositories are registered with <c>TryAdd</c>, so a
    /// repository the host registered first is kept. The save and transaction boundary is the same context.
    /// </summary>
    /// <typeparam name="TContext">The host's context; it must map the entities (<c>ApplyWebStreamNotifications</c>).</typeparam>
    /// <param name="builder">The builder returned by <c>AddNotifications</c>.</param>
    /// <returns>The WebStream builder, so the chain continues.</returns>
    public static IWebStreamBuilder UseEntityFrameworkCore<TContext>(this IWebStreamNotificationsBuilder builder)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;
        services.TryAddScoped<INotificationRepository>(sp => new EfNotificationRepository(sp.GetRequiredService<TContext>()));
        services.TryAddScoped<INotificationUserRepository>(sp => new EfNotificationUserRepository(sp.GetRequiredService<TContext>()));
        services.TryAddScoped<INotificationUnitOfWork>(sp => new EfNotificationUnitOfWork<TContext>(sp.GetRequiredService<TContext>()));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<NotificationOptions>, EfCoreNotificationValidator<TContext>>());
        return builder.WebStream;
    }

    /// <summary>
    /// Fails at host start, naming the fix, when <typeparamref name="TContext"/> is not registered or its model lacks the
    /// notification entities. The mapping check is skipped when the context cannot be created at start (a database that is
    /// down must not block start-up); the first use reports it.
    /// </summary>
    private sealed class EfCoreNotificationValidator<TContext>(IServiceProvider provider, IServiceProviderIsService isService)
        : IValidateOptions<NotificationOptions>
        where TContext : DbContext
    {
        public ValidateOptionsResult Validate(string? name, NotificationOptions options)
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
                return ValidateOptionsResult.Success;
            }

            var missing = new[] { typeof(NotificationMessage), typeof(NotificationUser) }
                .Where(type => model.FindEntityType(type) is null)
                .Select(type => type.Name)
                .ToList();
            return missing.Count == 0
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail(
                    $"{typeof(TContext).FullName} does not map {string.Join(", ", missing)}: call modelBuilder.ApplyWebStreamNotifications() "
                    + "in OnModelCreating.");
        }
    }
}
