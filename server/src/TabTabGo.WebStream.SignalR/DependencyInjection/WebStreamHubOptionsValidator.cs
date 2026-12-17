using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TabTabGo.Core.Services;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.SignalR.DependencyInjection;

/// <summary>Checks at host start what the hub needs: the host's security service and a source of user connections.</summary>
internal sealed class WebStreamHubOptionsValidator<TUserKey, TTenantKey>(IServiceCollection services, IServiceProviderIsService isService)
    : IValidateOptions<WebStreamHubOptions>
    where TUserKey : struct
    where TTenantKey : struct
{
    public ValidateOptionsResult Validate(string? name, WebStreamHubOptions options)
    {
        var failures = new List<string>();
        if (!isService.IsService(typeof(ISecurityService<TUserKey, TTenantKey>)))
        {
            failures.Add($"The SignalR hub needs an ISecurityService<{typeof(TUserKey).Name}, {typeof(TTenantKey).Name}> in the service collection.");
        }

        // the composite IUserConnections is always there; a source is a registered type that implements it
        var hasSource = services.Any(d => d.ServiceType != typeof(IUserConnections) && typeof(IUserConnections).IsAssignableFrom(d.ServiceType));
        if (!hasSource)
        {
            failures.Add("The SignalR hub needs a source of user connections to address users: call AddMessageStorage().UseEntityFrameworkCore<TContext>() or AddUserConnections<T>().");
        }

        if (options.MaxReceiveMessageBytes < 1)
        {
            failures.Add("WebStream:Hub:MaxReceiveMessageBytes must be at least 1.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
