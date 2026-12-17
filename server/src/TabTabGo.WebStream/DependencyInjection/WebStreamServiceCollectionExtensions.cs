using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.DependencyInjection;
using TabTabGo.WebStream.Inbound;
using TabTabGo.WebStream.Pipeline;
using TabTabGo.WebStream.Services.ConnectionManagerServices;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.Services.EventHandlersServices;
using TabTabGo.WebStream.Services.PushEventsServices;
using TabTabGo.WebStream.Services.UserConnectionsServices;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Entry point of the WebStream setup: <c>services.AddWebStream()</c>.</summary>
public static class WebStreamServiceCollectionExtensions
{
    /// <summary>
    /// Adds WebStream and returns the builder that the other packages extend. Safe to call more than once: the core
    /// services are registered once, each call may add its own <paramref name="configure"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optional code settings; applied after the configuration section, so code wins.</param>
    public static IWebStreamBuilder AddWebStream(this IServiceCollection services, Action<WebStreamOptions>? configure = null) =>
        Add(services, null, configure);

    /// <summary>
    /// Adds WebStream, binds <see cref="WebStreamOptions"/> from the given section, and returns the builder that the other
    /// packages extend. Each package binds its own sub-section (<c>Hub</c>, <c>MessageStorage</c>, ...) from the same section.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="section">The <c>WebStream</c> configuration section.</param>
    /// <param name="configure">Optional code settings; applied after the configuration section, so code wins.</param>
    public static IWebStreamBuilder AddWebStream(
        this IServiceCollection services,
        IConfiguration section,
        Action<WebStreamOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(section);
        return Add(services, section, configure);
    }

    private static WebStreamBuilder Add(IServiceCollection services, IConfiguration? section, Action<WebStreamOptions>? configure)
    {
        ArgumentNullException.ThrowIfNull(services);

        WebStreamRegistry.GetOrAdd(services, out var firstCall);
        if (firstCall)
        {
            services.AddOptions<WebStreamOptions>().ValidateOnStart();
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<WebStreamOptions>, WebStreamOptionsValidator>());
            services.TryAddSingleton<TimeProvider>(TimeProvider.System);
            services.TryAddScoped<IPushEvent>(BuildPush);
            services.TryAddScoped<ILocalPushEvent>(BuildLocalPush);
            services.TryAddScoped<IConnectionManager>(BuildConnectionManager);
            services.TryAddScoped<IUserConnections>(BuildUserConnections);
            services.TryAddScoped<IReceiveEvent>(BuildReceive);
            services.TryAddScoped<IWebStreamInbound, WebStreamInbound>();
        }

        var options = services.AddOptions<WebStreamOptions>();
        if (section is not null)
        {
            options.Bind(section);
        }

        if (configure is not null)
        {
            options.Configure(configure);
        }

        return new WebStreamBuilder(services, section);
    }

    private static PushPipeline BuildPush(IServiceProvider provider)
    {
        var registry = provider.GetRequiredService<WebStreamRegistry>();
        var options = provider.GetRequiredService<IOptions<WebStreamOptions>>().Value;
        var steps = new List<IPushEvent>();
        if (options.LogPushes)
        {
            steps.Add(new LogPushEvents(CreateLogger(provider, "TabTabGo.WebStream.Push"), options.LogPayloads));
        }

        steps.AddRange(Resolve<IPushEvent>(provider, registry.OriginSteps));
        return new PushPipeline(steps, Resolve<IPushEvent>(provider, registry.DeliveryTargets));
    }

    private static LocalPushPipeline BuildLocalPush(IServiceProvider provider) =>
        new(Resolve<IPushEvent>(provider, provider.GetRequiredService<WebStreamRegistry>().DeliveryTargets));

    private static ConnectionManager BuildConnectionManager(IServiceProvider provider) =>
        new(Resolve<IConnectionManager>(provider, provider.GetRequiredService<WebStreamRegistry>().ConnectionManagers));

    private static UserConnections BuildUserConnections(IServiceProvider provider) =>
        new(Resolve<IUserConnections>(provider, provider.GetRequiredService<WebStreamRegistry>().UserConnections));

    private static EventDispatcher BuildReceive(IServiceProvider provider)
    {
        var registry = provider.GetRequiredService<WebStreamRegistry>();
        var options = provider.GetRequiredService<IOptions<WebStreamOptions>>().Value;
        IReceiveEvent? logging = options.LogReceivedEvents
            ? new LogRecevedEvents(CreateLogger(provider, "TabTabGo.WebStream.Receive"), options.LogPayloads)
            : null;
        return new EventDispatcher(provider, registry.Handlers, logging);
    }

    private static ILogger CreateLogger(IServiceProvider provider, string category) =>
        provider.GetService<ILoggerFactory>()?.CreateLogger(category) ?? NullLogger.Instance;

    private static List<TService> Resolve<TService>(IServiceProvider provider, IEnumerable<Type> types) =>
        types.Select(type => (TService)provider.GetRequiredService(type)).ToList();
}
