using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.Notification.Repository;
using TabTabGo.WebStream.Notification.Services;

namespace TabTabGo.WebStream.Notification.DependencyInjection;

/// <summary>Checks at host start that a store was chosen and that the page sizes make sense; names the missing call.</summary>
internal sealed class NotificationOptionsValidator(IServiceProviderIsService isService) : IValidateOptions<NotificationOptions>
{
    public ValidateOptionsResult Validate(string? name, NotificationOptions options)
    {
        var failures = new List<string>();
        if (!isService.IsService(typeof(INotificationRepository))
            || !isService.IsService(typeof(INotificationUserRepository))
            || !isService.IsService(typeof(INotificationUnitOfWork)))
        {
            failures.Add(
                "Notifications have no store. Call UseEntityFrameworkCore<TContext>() on the builder returned by "
                + "AddNotifications(), or register an INotificationRepository, an INotificationUserRepository and an INotificationUnitOfWork.");
        }

        if (options.MaxPageSize < 1)
        {
            failures.Add("WebStream:Notifications:MaxPageSize must be at least 1.");
        }

        if (options.DefaultPageSize < 1 || options.DefaultPageSize > options.MaxPageSize)
        {
            failures.Add("WebStream:Notifications:DefaultPageSize must be between 1 and MaxPageSize.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
