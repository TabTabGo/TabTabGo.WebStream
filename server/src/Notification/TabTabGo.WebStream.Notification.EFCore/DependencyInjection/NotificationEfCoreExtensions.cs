using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TabTabGo.WebStream.Notification.EFCore.DependencyInjection;
using TabTabGo.WebStream.Notification.EFCore.Repositories;
using TabTabGo.WebStream.Notification.Repository;
using TabTabGo.WebStream.Notification.Services;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Chooses EF Core as the store of the notification inbox.</summary>
public static class NotificationEfCoreExtensions
{
    /// <summary>
    /// Stores notifications through <typeparamref name="TContext"/>. The repositories are registered with <c>TryAdd</c>, so a
    /// repository the host registered first is kept.
    /// </summary>
    /// <typeparam name="TContext">The host's context; it must map the entities (<c>ApplyWebStreamNotifications</c>).</typeparam>
    /// <param name="builder">The builder returned by <c>AddNotifications</c>.</param>
    /// <returns>The WebStream builder, so the chain continues.</returns>
    public static IWebStreamBuilder UseEntityFrameworkCore<TContext>(this IWebStreamNotificationsBuilder builder)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        // TODO: red stub, resolves the base DbContext like 0.1.4 did and has no validator yet
        builder.Services.TryAddScoped<INotificationRepository>(sp => new EfNotificationRepository(sp.GetRequiredService<DbContext>()));
        builder.Services.TryAddScoped<INotificationUserRepository>(sp => new EfNotificationUserRepository(sp.GetRequiredService<DbContext>()));
        builder.Services.TryAddScoped<INotificationUnitOfWork>(sp => new EfNotificationUnitOfWork<TContext>(sp.GetRequiredService<TContext>()));
        return builder.WebStream;
    }
}
