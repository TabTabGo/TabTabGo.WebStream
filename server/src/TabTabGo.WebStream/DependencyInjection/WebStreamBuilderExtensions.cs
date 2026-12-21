using Microsoft.Extensions.DependencyInjection.Extensions;
using TabTabGo.WebStream.DependencyInjection;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Setup methods on <see cref="IWebStreamBuilder"/>. Every method registers with <c>TryAdd</c> and is safe to call twice:
/// the same type is registered once and keeps its first position. All registered types are scoped.
/// </summary>
public static class WebStreamBuilderExtensions
{
    /// <summary>
    /// Adds a delivery target: it runs where the push is made and on every instance that receives a forwarded push.
    /// </summary>
    /// <typeparam name="T">The target, registered scoped.</typeparam>
    /// <param name="builder">The builder.</param>
    public static IWebStreamBuilder AddPushEvent<T>(this IWebStreamBuilder builder)
        where T : class, IPushEvent
    {
        ArgumentNullException.ThrowIfNull(builder);
        WebStreamRegistry.From(builder.Services).AddDeliveryTarget(typeof(T));
        builder.Services.TryAddScoped<T>();
        return builder;
    }

    /// <summary>
    /// Adds an origin step: it runs once, where the push is made, before the delivery targets (message persistence,
    /// forwarding to other instances). It is not part of <see cref="ILocalPushEvent"/>.
    /// </summary>
    /// <typeparam name="T">The step, registered scoped.</typeparam>
    /// <param name="builder">The builder.</param>
    public static IWebStreamBuilder AddOriginPushEvent<T>(this IWebStreamBuilder builder)
        where T : class, IPushEvent
    {
        ArgumentNullException.ThrowIfNull(builder);
        WebStreamRegistry.From(builder.Services).AddOriginStep(typeof(T));
        builder.Services.TryAddScoped<T>();
        return builder;
    }

    /// <summary>Adds a connection manager; the registered managers are called in registration order.</summary>
    /// <typeparam name="T">The manager, registered scoped.</typeparam>
    /// <param name="builder">The builder.</param>
    public static IWebStreamBuilder AddConnectionManager<T>(this IWebStreamBuilder builder)
        where T : class, IConnectionManager
    {
        ArgumentNullException.ThrowIfNull(builder);
        WebStreamRegistry.From(builder.Services).AddConnectionManager(typeof(T));
        builder.Services.TryAddScoped<T>();
        return builder;
    }

    /// <summary>Adds a source of user connections; the registered sources are combined into one <see cref="IUserConnections"/>.</summary>
    /// <typeparam name="T">The source, registered scoped.</typeparam>
    /// <param name="builder">The builder.</param>
    public static IWebStreamBuilder AddUserConnections<T>(this IWebStreamBuilder builder)
        where T : class, IUserConnections
    {
        ArgumentNullException.ThrowIfNull(builder);
        WebStreamRegistry.From(builder.Services).AddUserConnections(typeof(T));
        builder.Services.TryAddScoped<T>();
        return builder;
    }

    /// <summary>Adds a handler that receives every event sent by a client.</summary>
    /// <typeparam name="T">The handler, registered scoped.</typeparam>
    /// <param name="builder">The builder.</param>
    public static IWebStreamBuilder AddEventHandler<T>(this IWebStreamBuilder builder)
        where T : class, IReceiveEvent
    {
        ArgumentNullException.ThrowIfNull(builder);
        return AddHandler<T>(builder, null, null);
    }

    /// <summary>Adds a handler that receives the client events with exactly this name (ordinal comparison).</summary>
    /// <typeparam name="T">The handler, registered scoped.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <param name="eventName">The event name; not empty.</param>
    public static IWebStreamBuilder AddEventHandler<T>(this IWebStreamBuilder builder, string eventName)
        where T : class, IReceiveEvent
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrEmpty(eventName);
        return AddHandler<T>(builder, eventName, null);
    }

    /// <summary>Adds a handler that receives the client events for which <paramref name="match"/> returns <c>true</c>.</summary>
    /// <typeparam name="T">The handler, registered scoped.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <param name="match">The rule; never called for an event without a name.</param>
    public static IWebStreamBuilder AddEventHandler<T>(this IWebStreamBuilder builder, Func<WebStreamMessage, bool> match)
        where T : class, IReceiveEvent
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(match);
        return AddHandler<T>(builder, null, match);
    }

    private static IWebStreamBuilder AddHandler<T>(IWebStreamBuilder builder, string? eventName, Func<WebStreamMessage, bool>? match)
        where T : class, IReceiveEvent
    {
        WebStreamRegistry.From(builder.Services).AddHandler(new HandlerRegistration(typeof(T), eventName, match));
        builder.Services.TryAddScoped<T>();
        return builder;
    }
}
