using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Data.Sqlite;

namespace TabTabGo.WebStream.IntegrationTests;

/// <summary>
/// The sample, started the way a host starts: its own <c>Program</c>, on a TestServer, over a throw-away SQLite file. The sample's
/// header / query sign-in is the "token" of these tests.
/// </summary>
public sealed class SampleFactory : WebApplicationFactory<Program>
{
    public const string HubPath = "api/v1/web-stream-hub";

    private readonly string _database = Path.Combine(Path.GetTempPath(), $"webstream-integration-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("WebStream:Hub:SendHandshake", "true");
        builder.UseSetting("ConnectionStrings:Sample", $"Data Source={_database}");
    }

    /// <summary>An HTTP client signed in as the user of the tenant.</summary>
    public HttpClient Client(Guid user, Guid tenant)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Sample-User", user.ToString());
        client.DefaultRequestHeaders.Add("X-Sample-Tenant", tenant.ToString());
        return client;
    }

    /// <summary>A hub connection over the transport; a browser WebSocket cannot send headers, so the sign-in goes in the query string.</summary>
    public HubConnection Hub(Guid? user, Guid tenant, HttpTransportType transport)
    {
        var server = Server;
        var query = user is null ? string.Empty : $"?sampleUser={user}&sampleTenant={tenant}";
        return new HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, HubPath + query), options =>
            {
                options.Transports = transport;
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
                options.WebSocketFactory = async (context, cancellationToken) =>
                    await server.CreateWebSocketClient().ConnectAsync(context.Uri, cancellationToken);
            })
            .Build();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            SqliteConnection.ClearAllPools();
            foreach (var file in Directory.GetFiles(Path.GetDirectoryName(_database)!, Path.GetFileName(_database) + "*"))
            {
                File.Delete(file);
            }
        }
    }
}
