using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification;
using TabTabGo.WebStream.Notification.DependencyInjection;
using TabTabGo.WebStream.Notification.Services;
using TabTabGo.WebStream.NotificationStorage.Services;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Setup of the notification inbox on the WebStream builder.</summary>
public static class NotificationsWebStreamBuilderExtensions
{
    /// <summary>
    /// Adds the notification inbox: <see cref="INotificationServices{TUserKey}"/> and <see cref="ISendNotification"/>.
    /// Choose the store on the returned builder, for example <c>UseEntityFrameworkCore&lt;TContext&gt;()</c>. Safe to call twice.
    /// Notifications are delivered through <c>IPushEvent</c>, so they reach every transport the host added.
    /// </summary>
    /// <param name="builder">The WebStream builder.</param>
    /// <param name="configure">Optional code settings; applied after <c>WebStream:Notifications</c>, so code wins.</param>
    public static IWebStreamNotificationsBuilder AddNotifications(this IWebStreamBuilder builder, Action<NotificationOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var options = builder.Services.AddOptions<NotificationOptions>();
        if (builder.Configuration is not null)
        {
            options.Bind(builder.Configuration.GetSection(NotificationOptions.SectionName));
        }

        if (configure is not null)
        {
            options.Configure(configure);
        }

        options.ValidateOnStart();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<NotificationOptions>, NotificationOptionsValidator>());
        builder.Services.TryAddScoped<INotificationServices<UserIdData>, DefaultNotificationServices>();
        builder.Services.TryAddScoped<ISendNotification, SendNotificationService>();
        return new NotificationsBuilder(builder);
    }
}
