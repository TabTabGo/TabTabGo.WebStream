using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.DependencyInjection;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.Tests.DependencyInjection;

public class WebStreamBuilderTests
{
    private static readonly UserIdData User = UserIdData.From("u1", "t1");

    private static int Count(IServiceCollection services, Type serviceType) =>
        services.Count(d => d.ServiceType == serviceType);

    private static IConfiguration Config(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();

    [Fact]
    public void AddWebStream_CalledTwice_RegistersCoreServicesOnce()
    {
        var services = new ServiceCollection();

        var first = services.AddWebStream();
        var second = services.AddWebStream();

        foreach (var type in new[]
                 {
                     typeof(IPushEvent), typeof(ILocalPushEvent), typeof(IConnectionManager), typeof(IUserConnections),
                     typeof(IReceiveEvent), typeof(TimeProvider), typeof(IValidateOptions<WebStreamOptions>),
                 })
        {
            Assert.Equal(1, Count(services, type));
        }

        Assert.Same(services, first.Services);
        Assert.Same(services, second.Services);
    }

    [Fact]
    public void AddWebStream_RegistersTheScopedPortsAndSingletonOptions()
    {
        var services = new ServiceCollection();

        services.AddWebStream();

        foreach (var type in new[]
                 {
                     typeof(IPushEvent), typeof(ILocalPushEvent), typeof(IConnectionManager), typeof(IUserConnections),
                     typeof(IReceiveEvent),
                 })
        {
            Assert.Equal(ServiceLifetime.Scoped, services.Single(d => d.ServiceType == type).Lifetime);
        }

        Assert.Equal(ServiceLifetime.Singleton, services.Single(d => d.ServiceType == typeof(TimeProvider)).Lifetime);
        Assert.Equal(ServiceLifetime.Singleton, services.Single(d => d.ServiceType == typeof(IValidateOptions<WebStreamOptions>)).Lifetime);
    }

    [Fact]
    public void AddWebStream_KeepsATimeProviderTheHostRegisteredFirst()
    {
        var fake = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(fake);

        services.AddWebStream();

        using var provider = services.BuildServiceProvider();
        Assert.Same(fake, provider.GetRequiredService<TimeProvider>());
    }

    [Fact]
    public void AddWebStream_NoSection_ConfigurationIsNull()
    {
        var builder = new ServiceCollection().AddWebStream();

        Assert.Null(builder.Configuration);
    }

    [Fact]
    public void AddWebStream_Section_IsKeptOnTheBuilder()
    {
        var section = Config(("LogPushes", "true"));

        var builder = new ServiceCollection().AddWebStream(section);

        Assert.Same(section, builder.Configuration);
    }

    [Fact]
    public void AddWebStream_SectionBound_CodeOverridesConfig()
    {
        var section = Config(("LogPushes", "true"), ("LogReceivedEvents", "true"), ("LogPayloads", "true"));
        var services = new ServiceCollection();

        services.AddWebStream(section, o => o.LogPayloads = false).AddPushEvent<DeliveryA>();
        services.AddSingleton<Journal>();

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<WebStreamOptions>>().Value;
        Assert.True(options.LogPushes);
        Assert.True(options.LogReceivedEvents);
        Assert.False(options.LogPayloads);
    }

    [Fact]
    public void AddWebStream_ConfigureRunsOnce()
    {
        var calls = 0;
        var services = new ServiceCollection();
        services.AddSingleton<Journal>();
        services.AddWebStream(o =>
        {
            calls++;
            o.LogPushes = true;
        }).AddPushEvent<DeliveryA>();
        using var provider = services.BuildServiceProvider();

        for (var i = 0; i < 3; i++)
        {
            using var scope = provider.CreateScope();
            _ = scope.ServiceProvider.GetRequiredService<IPushEvent>();
            _ = scope.ServiceProvider.GetRequiredService<IReceiveEvent>();
            _ = scope.ServiceProvider.GetRequiredService<IOptions<WebStreamOptions>>().Value;
        }

        Assert.Equal(1, calls);
    }

    [Fact]
    public void WebStreamOptions_Defaults_AreOff()
    {
        var options = new WebStreamOptions();

        Assert.Equal("WebStream", WebStreamOptions.SectionName);
        Assert.False(options.LogPushes);
        Assert.False(options.LogReceivedEvents);
        Assert.False(options.LogPayloads);
    }

    [Fact]
    public void AddWebStream_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => ((IServiceCollection)null!).AddWebStream());
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddWebStream((IConfiguration)null!));
    }

    [Fact]
    public void BuilderMethods_WithoutAddWebStream_ThrowWithTheNameOfTheMissingCall()
    {
        IWebStreamBuilder orphan = new TestBuilder(new ServiceCollection());

        var failure = Assert.Throws<InvalidOperationException>(() => orphan.AddPushEvent<DeliveryA>());

        Assert.Contains("AddWebStream()", failure.Message);
    }

    [Fact]
    public void BuilderMethods_NullBuilder_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => ((IWebStreamBuilder)null!).AddPushEvent<DeliveryA>());
        Assert.Throws<ArgumentNullException>(() => ((IWebStreamBuilder)null!).AddOriginPushEvent<OriginA>());
        Assert.Throws<ArgumentNullException>(() => ((IWebStreamBuilder)null!).AddConnectionManager<ManagerA>());
        Assert.Throws<ArgumentNullException>(() => ((IWebStreamBuilder)null!).AddUserConnections<SourceA>());
        Assert.Throws<ArgumentNullException>(() => ((IWebStreamBuilder)null!).AddEventHandler<HandlerA>());
        Assert.Throws<ArgumentNullException>(() => ((IWebStreamBuilder)null!).AddEventHandler<HandlerA>("e"));
        Assert.Throws<ArgumentNullException>(() => ((IWebStreamBuilder)null!).AddEventHandler<HandlerA>(_ => true));
    }

    [Fact]
    public void AddPushEvent_CalledTwice_RegistersOnceScopedOrderKept()
    {
        var services = new ServiceCollection();
        var builder = services.AddWebStream();

        var returned = builder.AddPushEvent<DeliveryA>().AddPushEvent<DeliveryB>().AddPushEvent<DeliveryA>();

        Assert.Same(builder, returned);
        AssertScopedOnce<DeliveryA>(services);
        AssertScopedOnce<DeliveryB>(services);
        Assert.Equal([typeof(DeliveryA), typeof(DeliveryB)], WebStreamRegistry.From(services).DeliveryTargets);
    }

    [Fact]
    public void AddOriginPushEvent_CalledTwice_RegistersOnceScopedOrderKept()
    {
        var services = new ServiceCollection();
        var builder = services.AddWebStream();

        builder.AddOriginPushEvent<OriginB>().AddOriginPushEvent<OriginA>().AddOriginPushEvent<OriginB>();

        AssertScopedOnce<OriginA>(services);
        AssertScopedOnce<OriginB>(services);
        Assert.Equal([typeof(OriginB), typeof(OriginA)], WebStreamRegistry.From(services).OriginSteps);
    }

    [Fact]
    public void AddConnectionManager_CalledTwice_RegistersOnceScopedOrderKept()
    {
        var services = new ServiceCollection();
        var builder = services.AddWebStream();

        builder.AddConnectionManager<ManagerA>().AddConnectionManager<ManagerB>().AddConnectionManager<ManagerA>();

        AssertScopedOnce<ManagerA>(services);
        AssertScopedOnce<ManagerB>(services);
        Assert.Equal([typeof(ManagerA), typeof(ManagerB)], WebStreamRegistry.From(services).ConnectionManagers);
    }

    [Fact]
    public void AddUserConnections_CalledTwice_RegistersOnceScopedOrderKept()
    {
        var services = new ServiceCollection();
        var builder = services.AddWebStream();

        builder.AddUserConnections<SourceB>().AddUserConnections<SourceA>().AddUserConnections<SourceB>();

        AssertScopedOnce<SourceA>(services);
        AssertScopedOnce<SourceB>(services);
        Assert.Equal([typeof(SourceB), typeof(SourceA)], WebStreamRegistry.From(services).UserConnections);
    }

    [Fact]
    public void AddEventHandler_CalledTwice_RegistersTheTypeOnceAndTheSameRuleOnce()
    {
        var services = new ServiceCollection();
        var builder = services.AddWebStream();
        Func<WebStreamMessage, bool> rule = _ => true;

        builder.AddEventHandler<HandlerA>()
            .AddEventHandler<HandlerA>()
            .AddEventHandler<HandlerA>("chat")
            .AddEventHandler<HandlerA>("chat")
            .AddEventHandler<HandlerA>(rule)
            .AddEventHandler<HandlerA>(rule);

        AssertScopedOnce<HandlerA>(services);
        Assert.Equal(3, WebStreamRegistry.From(services).Handlers.Count);
    }

    [Fact]
    public void AddEventHandler_EmptyName_Throws()
    {
        var builder = new ServiceCollection().AddWebStream();

        Assert.Throws<ArgumentException>(() => builder.AddEventHandler<HandlerA>(string.Empty));
        Assert.Throws<ArgumentNullException>(() => builder.AddEventHandler<HandlerA>((string)null!));
        Assert.Throws<ArgumentNullException>(() => builder.AddEventHandler<HandlerA>((Func<WebStreamMessage, bool>)null!));
    }

    [Fact]
    public async Task AddEventHandler_ByName_OrdinalExactOnly()
    {
        var journal = new Journal();
        using var provider = Provider(journal, b => b.AddPushEvent<DeliveryA>().AddEventHandler<HandlerA>("chat"));
        using var scope = provider.CreateScope();
        var receive = scope.ServiceProvider.GetRequiredService<IReceiveEvent>();

        await receive.OnEventReceived(User, new WebStreamMessage("chat", null), CancellationToken.None);
        await receive.OnEventReceived(User, new WebStreamMessage("Chat", null), CancellationToken.None);
        await receive.OnEventReceived(User, new WebStreamMessage("chat.sub", null), CancellationToken.None);
        await receive.OnEventReceived(User, new WebStreamMessage("chat ", null), CancellationToken.None);

        Assert.Equal(["A:chat"], journal);
    }

    [Fact]
    public async Task AddEventHandler_Predicate()
    {
        var journal = new Journal();
        using var provider = Provider(
            journal,
            b => b.AddPushEvent<DeliveryA>().AddEventHandler<HandlerA>(m => m.EventName.StartsWith("order.", StringComparison.Ordinal)));
        using var scope = provider.CreateScope();
        var receive = scope.ServiceProvider.GetRequiredService<IReceiveEvent>();

        await receive.OnEventReceived(User, new WebStreamMessage("order.created", null), CancellationToken.None);
        await receive.OnEventReceived(User, new WebStreamMessage("invoice.created", null), CancellationToken.None);

        Assert.Equal(["A:order.created"], journal);
    }

    [Fact]
    public async Task AddEventHandler_All()
    {
        var journal = new Journal();
        using var provider = Provider(journal, b => b.AddPushEvent<DeliveryA>().AddEventHandler<HandlerA>().AddEventHandler<HandlerB>());
        using var scope = provider.CreateScope();
        var receive = scope.ServiceProvider.GetRequiredService<IReceiveEvent>();

        await receive.OnEventReceived(User, new WebStreamMessage("anything", null), CancellationToken.None);

        Assert.Equal(["A:anything", "B:anything"], journal);
    }

    [Fact]
    public async Task EventDispatcher_NoHandlerRegistered_ThroughDi_Ignores()
    {
        var journal = new Journal();
        using var provider = Provider(journal, b => b.AddPushEvent<DeliveryA>());
        using var scope = provider.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IReceiveEvent>()
            .OnEventReceived(User, new WebStreamMessage("e", null), CancellationToken.None);

        Assert.Empty(journal);
    }

    [Fact]
    public void NoDeliveryTarget_FailsAtStartWithNamedMessage()
    {
        var services = new ServiceCollection();
        services.AddWebStream();
        using var provider = ServiceCollectionHarness.Build(services);

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        var message = string.Join(' ', failure.Failures);
        Assert.Contains("AddPushEvent<T>()", message);
        Assert.Contains("AddWebStream()", message);
    }

    [Fact]
    public void NoDeliveryTarget_FailsOnFirstUseOfTheOptionsToo()
    {
        var services = new ServiceCollection();
        services.AddWebStream();
        using var provider = ServiceCollectionHarness.Build(services);

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<WebStreamOptions>>().Value);
    }

    [Fact]
    public void Valid_Passes()
    {
        var journal = new Journal();
        using var provider = Provider(journal, b => b.AddPushEvent<DeliveryA>());

        provider.GetRequiredService<IStartupValidator>().Validate();
    }

    [Fact]
    public void RegisteredTypeMissingFromTheCollection_FailsAtStartNamingTheType()
    {
        var services = new ServiceCollection();
        services.AddSingleton<Journal>();
        services.AddWebStream().AddPushEvent<DeliveryA>().AddEventHandler<HandlerA>();
        services.RemoveAll<HandlerA>();
        using var provider = ServiceCollectionHarness.Build(services);

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains(nameof(HandlerA), string.Join(' ', failure.Failures));
    }

    [Fact]
    public void ServiceCollectionHarness_FullSampleRegistration_ValidatesScopesAndBuild()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddWebStream(Config(("LogPushes", "true")), o => o.LogReceivedEvents = true)
            .AddOriginPushEvent<OriginA>()
            .AddPushEvent<DeliveryA>()
            .AddPushEvent<DeliveryB>()
            .AddConnectionManager<ManagerA>()
            .AddUserConnections<SourceA>()
            .AddEventHandler<HandlerA>("chat")
            .AddEventHandler<HandlerB>(m => m.EventName.Length > 3);
        services.AddSingleton<Journal>();

        using var provider = ServiceCollectionHarness.Build(services);
        provider.GetRequiredService<IStartupValidator>().Validate();
        using var scope = provider.CreateScope();
        var resolved = scope.ServiceProvider;

        Assert.NotNull(resolved.GetRequiredService<IPushEvent>());
        Assert.NotNull(resolved.GetRequiredService<ILocalPushEvent>());
        Assert.NotNull(resolved.GetRequiredService<IConnectionManager>());
        Assert.NotNull(resolved.GetRequiredService<IUserConnections>());
        Assert.NotNull(resolved.GetRequiredService<IReceiveEvent>());
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IPushEvent>());
    }

    private static ServiceProvider Provider(Journal journal, Action<IWebStreamBuilder> setup)
    {
        var services = new ServiceCollection();
        services.AddSingleton(journal);
        setup(services.AddWebStream());
        return ServiceCollectionHarness.Build(services);
    }

    private static void AssertScopedOnce<T>(IServiceCollection services)
    {
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(T));
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    private sealed class TestBuilder(IServiceCollection services) : IWebStreamBuilder
    {
        public IServiceCollection Services { get; } = services;

        public IConfiguration? Configuration => null;
    }
}
