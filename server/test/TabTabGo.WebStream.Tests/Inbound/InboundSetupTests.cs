using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.DependencyInjection;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.Tests.Inbound;

public class InboundSetupTests
{
    [Fact]
    public void ClientEventOptions_Defaults_AllowEveryNameUpTo128Characters()
    {
        var options = new WebStreamOptions();

        Assert.Null(options.ClientEvents.AllowedEvents);
        Assert.Equal(128, options.ClientEvents.MaxEventNameLength);
    }

    [Fact]
    public void ClientEventOptions_BindsFromWebStreamClientEventsSection()
    {
        var section = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ClientEvents:MaxEventNameLength"] = "64",
                ["ClientEvents:AllowedEvents:0"] = "chat.message",
                ["ClientEvents:AllowedEvents:1"] = "typing",
            })
            .Build();
        var services = new ServiceCollection();
        services.AddWebStream(section).AddPushEvent<DeliveryA>();
        services.AddSingleton<Journal>();
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<WebStreamOptions>>().Value;

        Assert.Equal(64, options.ClientEvents.MaxEventNameLength);
        Assert.Equal(["chat.message", "typing"], options.ClientEvents.AllowedEvents);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1025)]
    public void WebStreamOptionsValidator_MaxEventNameLengthOutOfRange_FailsAtStartWithNamedMessage(int length)
    {
        var services = new ServiceCollection();
        services.AddSingleton<Journal>();
        services.AddWebStream(o => o.ClientEvents.MaxEventNameLength = length).AddPushEvent<DeliveryA>();
        using var provider = services.BuildServiceProvider();

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains("WebStream:ClientEvents:MaxEventNameLength", string.Join(' ', failure.Failures));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1024)]
    public void WebStreamOptionsValidator_MaxEventNameLengthInRange_Passes(int length)
    {
        var services = new ServiceCollection();
        services.AddSingleton<Journal>();
        services.AddWebStream(o => o.ClientEvents.MaxEventNameLength = length).AddPushEvent<DeliveryA>();
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IStartupValidator>().Validate();
    }

    [Theory]
    [InlineData(null, "c")]
    [InlineData("", "c")]
    [InlineData("signalr", null)]
    [InlineData("signalr", "")]
    public void WebStreamConnection_RequiresTransportAndConnectionId(string? transport, string? connectionId)
    {
        Assert.ThrowsAny<ArgumentException>(() => new WebStreamConnection(transport!, connectionId!, null));
    }

    [Fact]
    public void WebStreamConnection_With_EmptyTransport_Throws()
    {
        var connection = new WebStreamConnection("signalr", "c1", null);

        Assert.ThrowsAny<ArgumentException>(() => connection with { Transport = string.Empty });
        Assert.ThrowsAny<ArgumentException>(() => connection with { ConnectionId = null! });
        Assert.Equal("push", (connection with { Transport = "push" }).Transport);
    }

    [Fact]
    public void WebStreamConnection_KeepsItsValues()
    {
        var user = UserIdData.From("u", "t");
        var metadata = new Dictionary<string, object> { ["k"] = "v" };

        var connection = new WebStreamConnection("signalr", "c1", user, metadata);

        Assert.Equal("signalr", connection.Transport);
        Assert.Equal("c1", connection.ConnectionId);
        Assert.Same(user, connection.User);
        Assert.Same(metadata, connection.Metadata);
        Assert.Null(new WebStreamConnection("signalr", "c1", null).Metadata);
    }

    [Fact]
    public void AddWebStream_RegistersIWebStreamInboundScopedOnce()
    {
        var services = new ServiceCollection();
        services.AddSingleton<Journal>();
        services.AddLogging();
        services.AddWebStream().AddPushEvent<DeliveryA>();
        services.AddWebStream();

        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(IWebStreamInbound));
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
        using var provider = ServiceCollectionHarness.Build(services);
        using var scope = provider.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IWebStreamInbound>());
    }

    [Fact]
    public async Task RecordingWebStreamInbound_RecordsCallsAndAnswersWithAccept()
    {
        var inbound = new RecordingWebStreamInbound();
        var connection = new WebStreamConnection("signalr", "c1", null);

        await inbound.ConnectedAsync(connection);
        await inbound.DisconnectedAsync(connection);
        var accepted = await inbound.ReceivedAsync(connection, "e", 1);
        inbound.Accept = false;
        var rejected = await inbound.ReceivedAsync(connection, "e", 1);

        Assert.Single(inbound.Connected);
        Assert.Single(inbound.Disconnected);
        Assert.Equal(2, inbound.Received.Count);
        Assert.True(accepted);
        Assert.False(rejected);
    }

    [Theory]
    [InlineData("TabTabGo.WebStream")]
    [InlineData("TabTabGo.WebStream.MessageStorage")]
    [InlineData("TabTabGo.WebStream.MessageStorage.EFCore")]
    [InlineData("TabTabGo.WebStream.Notification")]
    [InlineData("TabTabGo.WebStream.Notification.EFCore")]
    [InlineData("TabTabGo.WebStream.Notification.API")]
    [InlineData("TabTabGo.WebStream.AMQP")]
    public void Packages_DoNotReferenceSignalR(string package)
    {
        var references = Assembly.Load(package).GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToList();

        Assert.DoesNotContain(references, name =>
            name == "TabTabGo.WebStream.SignalR" || name.StartsWith("Microsoft.AspNetCore.SignalR", StringComparison.Ordinal));
    }
}
