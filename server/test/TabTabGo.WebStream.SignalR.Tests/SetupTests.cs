using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using TabTabGo.Core.Services;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.SignalR.Hub;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.SignalR.Tests;

public class SetupTests
{
    private sealed class OneSource : InMemoryUserConnections;

    private static IServiceCollection Services(bool security = true, bool source = true, Action<WebStreamHubOptions>? configure = null, IConfiguration? section = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        if (security)
        {
            services.AddSingleton(Mock.Of<ISecurityService<int, int>>());
        }

        var web = section is null ? services.AddWebStream() : services.AddWebStream(section);
        web.AddSignalR<int, int>(configure);
        if (source)
        {
            web.AddUserConnections<OneSource>();
        }

        return services;
    }

    [Fact]
    public void WebStreamHubOptions_Defaults()
    {
        var options = new WebStreamHubOptions();

        Assert.Equal("Hub", WebStreamHubOptions.SectionName);
        Assert.False(options.AllowAnonymous);
        Assert.Null(options.AuthorizationPolicy);
        Assert.Equal(32_768, options.MaxReceiveMessageBytes);
        Assert.False(options.CaptureConnectionMetadata); // owner Q-R5-1: personal data is opt-in
        Assert.False(options.SendHandshake);
    }

    [Fact]
    public void AddSignalR_RegistersTheTargetAndTheConnectionManagerOnce()
    {
        var services = Services();
        services.AddWebStream().AddSignalR<int, int>();

        Assert.Single(services, d => d.ServiceType.Name.StartsWith("PushSignalREvent", StringComparison.Ordinal));
        Assert.Single(services, d => d.ServiceType.Name.StartsWith("SignalRConnectionManager", StringComparison.Ordinal));
        Assert.Single(services, d => d.ServiceType == typeof(IValidateOptions<WebStreamHubOptions>));
    }

    [Fact]
    public void AddSignalR_HubOptionsCarryTheSizeLimit()
    {
        var services = Services(configure: o => o.MaxReceiveMessageBytes = 2048);
        using var provider = services.BuildServiceProvider();

        var hubOptions = provider.GetRequiredService<IOptions<HubOptions<WebStreamHub<int, int>>>>().Value;

        Assert.Equal(2048, hubOptions.MaximumReceiveMessageSize);
    }

    [Fact]
    public void AddSignalR_BindsTheHubSection_CodeWins()
    {
        var section = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Hub:AllowAnonymous"] = "true",
                ["Hub:SendHandshake"] = "true",
                ["Hub:MaxReceiveMessageBytes"] = "4096",
            })
            .Build();
        var services = Services(configure: o => o.SendHandshake = false, section: section);
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<WebStreamHubOptions>>().Value;

        Assert.True(options.AllowAnonymous);
        Assert.False(options.SendHandshake);
        Assert.Equal(4096, options.MaxReceiveMessageBytes);
    }

    [Fact]
    public void MissingSecurityService_FailsAtStart()
    {
        using var provider = Services(security: false).BuildServiceProvider();

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains("ISecurityService", string.Join(' ', failure.Failures));
    }

    [Fact]
    public void MissingUserConnectionsSource_FailsAtStart()
    {
        using var provider = Services(source: false).BuildServiceProvider();

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains("source of user connections", string.Join(' ', failure.Failures));
    }

    [Fact]
    public void SourceRegisteredAfterAddSignalR_IsSeenAtStart()
    {
        var services = Services(source: false);
        services.AddWebStream().AddUserConnections<OneSource>();
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IStartupValidator>().Validate();
    }

    [Fact]
    public void InvalidMaxReceiveMessageBytes_FailsAtStart()
    {
        using var provider = Services(configure: o => o.MaxReceiveMessageBytes = 0).BuildServiceProvider();

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains("MaxReceiveMessageBytes", string.Join(' ', failure.Failures));
    }

    [Fact]
    public void AddSignalR_NullBuilder_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ((IWebStreamBuilder)null!).AddSignalR<int, int>());
    }

    private static Endpoint HubEndpoint(Action<WebStreamHubOptions>? configure)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton(Mock.Of<ISecurityService<int, int>>());
        builder.Services.AddAuthentication();
        builder.Services.AddAuthorization(o => o.AddPolicy("hub-policy", p => p.RequireAuthenticatedUser()));
        builder.Services.AddWebStream().AddSignalR<int, int>(configure).AddUserConnections<OneSource>();
        var app = builder.Build();

        var conventions = app.MapWebStreamHub<int, int>("/hub");

        Assert.NotNull(conventions);
        return ((IEndpointRouteBuilder)app).DataSources.SelectMany(d => d.Endpoints).First(e => e.DisplayName!.Contains("hub", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void MapWebStreamHub_Default_RequiresAuthorization()
    {
        var endpoint = HubEndpoint(null);

        Assert.NotEmpty(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>());
        Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
    }

    [Fact]
    public void MapWebStreamHub_Policy_IsApplied()
    {
        var endpoint = HubEndpoint(o => o.AuthorizationPolicy = "hub-policy");

        Assert.Contains(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>(), a => a.Policy == "hub-policy");
    }

    [Fact]
    public void MapWebStreamHub_AllowAnonymous_MapsWithoutAuthorization()
    {
        var endpoint = HubEndpoint(o => o.AllowAnonymous = true);

        Assert.NotNull(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Empty(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>());
    }

    [Fact]
    public void MapWebStreamHub_NullEndpoints_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ((IEndpointRouteBuilder)null!).MapWebStreamHub<int, int>("/hub"));
    }

    [Fact]
    public async Task MapWebStreamHub_NoAuthorizationMiddleware_Refuses()
    {
        var inbound = new RecordingWebStreamInbound();
        using var host = await new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, DenyAllHandler>("Test", _ => { });
                    services.AddAuthorization();
                    services.AddSingleton<IWebStreamInbound>(inbound);
                    services.AddSingleton(Mock.Of<ISecurityService<int, int>>(s => s.GetUserId() == (int?)7));
                    services.AddWebStream().AddUserConnections<OneSource>().AddSignalR<int, int>();
                })
                // the host forgot app.UseAuthentication() and app.UseAuthorization()
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapWebStreamHub<int, int>("/hub"));
                }))
            .StartAsync();
        var server = host.GetTestServer();
        await using var client = new Microsoft.AspNetCore.SignalR.Client.HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, "/hub"), o =>
            {
                o.HttpMessageHandlerFactory = _ => server.CreateHandler();
                o.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
            })
            .Build();

        await Assert.ThrowsAnyAsync<Exception>(() => client.StartAsync());

        Assert.Empty(inbound.Connected);
    }

    private sealed class DenyAllHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        Microsoft.Extensions.Logging.ILoggerFactory logger,
        System.Text.Encodings.Web.UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(AuthenticateResult.NoResult());
    }
}
