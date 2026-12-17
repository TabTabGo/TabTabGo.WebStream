using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using TabTabGo.Core.Services;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.SignalR.Tests;

/// <summary>A delivery-less host: the hub on a TestServer, a test authentication scheme and the recording inbound port.</summary>
public sealed class HubServer : IAsyncDisposable
{
    private readonly WebApplication _app;

    private HubServer(WebApplication app, RecordingWebStreamInbound inbound)
    {
        _app = app;
        Inbound = inbound;
    }

    public RecordingWebStreamInbound Inbound { get; }

    public IServiceProvider Services => _app.Services;

    public static async Task<HubServer> StartAsync(Action<WebStreamHubOptions>? hub = null)
    {
        var inbound = new RecordingWebStreamInbound();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Test", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ISecurityService<int, int>>(sp =>
        {
            var accessor = sp.GetRequiredService<IHttpContextAccessor>();
            var security = new Mock<ISecurityService<int, int>>();
            // read on every call, like a host implementation: the accessor may have no request outside the hub filter
            security.Setup(s => s.GetUserId()).Returns(() => int.TryParse(accessor.HttpContext?.User.FindFirstValue("uid"), out var id) ? id : null);
            security.Setup(s => s.GetTenantId()).Returns(() => int.TryParse(accessor.HttpContext?.User.FindFirstValue("tid"), out var tenant) ? tenant : null);
            return security.Object;
        });
        builder.Services.AddSingleton<IWebStreamInbound>(inbound);
        builder.Services.AddWebStream()
            .AddUserConnections<NoConnections>()
            .AddSignalR<int, int>(hub);
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapWebStreamHub<int, int>("/hub");
        await app.StartAsync();
        return new HubServer(app, inbound);
    }

    public HubConnection Connect(string? user = "7", string? tenant = "3", HttpTransportType transport = HttpTransportType.WebSockets)
    {
        var server = _app.GetTestServer();
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, "/hub"), options =>
            {
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
                options.Transports = transport;
                options.WebSocketFactory = async (context, cancellationToken) =>
                {
                    var socket = server.CreateWebSocketClient();
                    socket.ConfigureRequest = request => SetUser(request.Headers, user, tenant);
                    return await socket.ConnectAsync(context.Uri, cancellationToken);
                };
                if (user is not null)
                {
                    options.Headers["X-Test-User"] = user;
                    options.Headers["X-Test-Tenant"] = tenant ?? string.Empty;
                }
            })
            .Build();
        return connection;
    }

    private static void SetUser(IHeaderDictionary headers, string? user, string? tenant)
    {
        if (user is not null)
        {
            headers["X-Test-User"] = user;
            headers["X-Test-Tenant"] = tenant ?? string.Empty;
        }
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    public sealed class NoConnections : InMemoryUserConnections;

    private sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var user))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity(
                [new Claim("uid", user.ToString()), new Claim("tid", Request.Headers["X-Test-Tenant"].ToString())],
                "Test");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "Test")));
        }
    }
}
