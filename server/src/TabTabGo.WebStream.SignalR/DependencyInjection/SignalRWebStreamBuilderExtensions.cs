using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.SignalR;
using TabTabGo.WebStream.SignalR.DependencyInjection;
using TabTabGo.WebStream.SignalR.Hub;
using TabTabGo.WebStream.SignalR.Services;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Adds the optional SignalR transport to WebStream.</summary>
public static class SignalRWebStreamBuilderExtensions
{
    /// <summary>
    /// Adds the SignalR transport: ASP.NET Core SignalR, the SignalR delivery target and connection manager, and the
    /// message size limit of the hub. Map the hub with <c>MapWebStreamHub</c>. Safe to call twice.
    /// </summary>
    /// <typeparam name="TUserKey">The user key type of the host's <c>ISecurityService</c>.</typeparam>
    /// <typeparam name="TTenantKey">The tenant key type of the host's <c>ISecurityService</c>.</typeparam>
    /// <param name="builder">The WebStream builder.</param>
    /// <param name="configure">Optional code settings; applied after <c>WebStream:Hub</c>, so code wins.</param>
    public static IWebStreamBuilder AddSignalR<TUserKey, TTenantKey>(
        this IWebStreamBuilder builder,
        Action<WebStreamHubOptions>? configure = null)
        where TUserKey : struct
        where TTenantKey : struct
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;
        var signalR = services.AddSignalR();

        var options = services.AddOptions<WebStreamHubOptions>();
        if (builder.Configuration is not null)
        {
            options.Bind(builder.Configuration.GetSection(WebStreamHubOptions.SectionName));
        }

        if (configure is not null)
        {
            options.Configure(configure);
        }

        options.ValidateOnStart();
        if (!services.Any(d => d.ServiceType == typeof(IValidateOptions<WebStreamHubOptions>)))
        {
            // AddHubOptions marks the per-hub options as set; without it SignalR ignores them and the global limit applies (R-24).
            // The filter keeps the connect-time request visible to the host's ISecurityService on every transport (R-21).
            signalR.AddHubOptions<WebStreamHub<TUserKey, TTenantKey>>(hub => hub.AddFilter<HttpContextHubFilter>());
            services.AddOptions<HubOptions<WebStreamHub<TUserKey, TTenantKey>>>()
                .Configure<IOptions<WebStreamHubOptions>>((hub, hubOptions) => hub.MaximumReceiveMessageSize = hubOptions.Value.MaxReceiveMessageBytes);
            // the validator reads the live collection, so it sees sources registered after this call
            services.AddSingleton<IValidateOptions<WebStreamHubOptions>>(
                sp => new WebStreamHubOptionsValidator<TUserKey, TTenantKey>(services, sp.GetRequiredService<IServiceProviderIsService>()));
        }


        return builder
            .AddPushEvent<PushSignalREvent<TUserKey, TTenantKey>>()
            .AddConnectionManager<SignalRConnectionManager<TUserKey, TTenantKey>>();
    }

    /// <summary>
    /// Maps the WebStream hub. The hub requires an authenticated user (<see cref="WebStreamHubOptions.AuthorizationPolicy"/>,
    /// or the default policy) unless <see cref="WebStreamHubOptions.AllowAnonymous"/> is set.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="pattern">The hub route, for example <c>api/v1/web-stream-hub</c>.</param>
    public static HubEndpointConventionBuilder MapWebStreamHub<TUserKey, TTenantKey>(this IEndpointRouteBuilder endpoints, string pattern)
        where TUserKey : struct
        where TTenantKey : struct
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var options = endpoints.ServiceProvider.GetRequiredService<IOptions<WebStreamHubOptions>>().Value;
        var hub = endpoints.MapHub<WebStreamHub<TUserKey, TTenantKey>>(pattern);
        if (options.AllowAnonymous)
        {
            hub.AllowAnonymous();
        }
        else if (options.AuthorizationPolicy is null)
        {
            hub.RequireAuthorization();
        }
        else
        {
            hub.RequireAuthorization(options.AuthorizationPolicy);
        }

        return hub;
    }
}
