using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace TabTabGo.WebStream.DependencyInjection;

/// <summary>
/// Checks the composition at host start: a push needs at least one delivery target, and everything registered through the
/// builder must be resolvable. The message names the call that is missing.
/// </summary>
internal sealed class WebStreamOptionsValidator(WebStreamRegistry registry, IServiceProviderIsService isService)
    : IValidateOptions<WebStreamOptions>
{
    public ValidateOptionsResult Validate(string? name, WebStreamOptions options)
    {
        var failures = new List<string>();
        if (registry.DeliveryTargets.Count == 0)
        {
            failures.Add(
                "WebStream has no delivery target, so a push would reach nobody. Call AddPushEvent<T>() or add a transport "
                + "such as AddSignalR<TUserKey, TTenantKey>() on the builder returned by AddWebStream().");
        }

        var maxLength = options.ClientEvents.MaxEventNameLength;
        if (maxLength is < 1 or > 1024)
        {
            failures.Add($"WebStream:ClientEvents:MaxEventNameLength must be between 1 and 1024, it is {maxLength}.");
        }

        var registered = registry.DeliveryTargets
            .Concat(registry.OriginSteps)
            .Concat(registry.ConnectionManagers)
            .Concat(registry.UserConnections)
            .Concat(registry.Handlers.Select(h => h.HandlerType))
            .Distinct();
        failures.AddRange(
            registered
                .Where(type => !isService.IsService(type))
                .Select(type => $"{type.FullName} was registered with WebStream but is missing from the service collection."));

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
