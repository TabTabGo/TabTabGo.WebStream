using Microsoft.Extensions.DependencyInjection;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.DependencyInjection;

/// <summary>One registered event handler and the rule that selects the events it receives.</summary>
/// <param name="HandlerType">The <see cref="Services.Contract.IReceiveEvent"/> implementation, registered scoped.</param>
/// <param name="EventName">Ordinal exact event name, or <c>null</c> when the handler matches by predicate or receives everything.</param>
/// <param name="Predicate">Match predicate, or <c>null</c> when the handler matches by name or receives everything.</param>
internal sealed record HandlerRegistration(Type HandlerType, string? EventName, Func<WebStreamMessage, bool>? Predicate);

/// <summary>
/// The ordered record of what the host registered through the builder. It holds types and matchers only; the pipelines are
/// built from it, per scope, out of the service provider.
/// </summary>
internal sealed class WebStreamRegistry
{
    private readonly List<Type> _deliveryTargets = [];
    private readonly List<Type> _originSteps = [];
    private readonly List<Type> _connectionManagers = [];
    private readonly List<Type> _userConnections = [];
    private readonly List<HandlerRegistration> _handlers = [];

    public IReadOnlyList<Type> DeliveryTargets => _deliveryTargets;

    public IReadOnlyList<Type> OriginSteps => _originSteps;

    public IReadOnlyList<Type> ConnectionManagers => _connectionManagers;

    public IReadOnlyList<Type> UserConnections => _userConnections;

    public IReadOnlyList<HandlerRegistration> Handlers => _handlers;

    /// <summary>Finds the registry that <c>AddWebStream</c> put into the collection, or creates and adds it.</summary>
    public static WebStreamRegistry GetOrAdd(IServiceCollection services, out bool created)
    {
        var existing = Find(services);
        created = existing is null;
        if (existing is not null)
        {
            return existing;
        }

        var registry = new WebStreamRegistry();
        services.AddSingleton(registry);
        return registry;
    }

    /// <summary>Returns the registry of the collection; fails with the name of the missing call when there is none.</summary>
    public static WebStreamRegistry From(IServiceCollection services) =>
        Find(services) ?? throw new InvalidOperationException(
            "WebStream is not set up. Call services.AddWebStream() before configuring it through the builder.");

    public bool AddDeliveryTarget(Type type) => AddOnce(_deliveryTargets, type);

    public bool AddOriginStep(Type type) => AddOnce(_originSteps, type);

    public bool AddConnectionManager(Type type) => AddOnce(_connectionManagers, type);

    public bool AddUserConnections(Type type) => AddOnce(_userConnections, type);

    /// <summary>Adds a handler registration once: the same type with the same name or predicate is not added twice.</summary>
    public bool AddHandler(HandlerRegistration registration)
    {
        if (_handlers.Contains(registration))
        {
            return false;
        }

        _handlers.Add(registration);
        return true;
    }

    private static WebStreamRegistry? Find(IServiceCollection services) =>
        services
            .Where(d => d.ServiceType == typeof(WebStreamRegistry))
            .Select(d => d.ImplementationInstance)
            .OfType<WebStreamRegistry>()
            .FirstOrDefault();

    private static bool AddOnce(List<Type> list, Type type)
    {
        if (list.Contains(type))
        {
            return false;
        }

        list.Add(type);
        return true;
    }
}
