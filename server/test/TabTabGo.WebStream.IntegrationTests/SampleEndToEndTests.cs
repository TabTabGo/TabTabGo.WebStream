using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.IntegrationTests;

/// <summary>The sample, end to end: the hub client, the notification routes and the client-event gate, over both transports a browser can fall back to.</summary>
public sealed class SampleEndToEndTests(SampleFactory factory) : IClassFixture<SampleFactory>
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);

    private readonly Guid _tenant = Guid.NewGuid();

    private static Task<JsonElement> Next(HubConnection connection, string eventName)
    {
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<JsonElement>(eventName, received.SetResult);
        return received.Task.WaitAsync(Wait);
    }

    private async Task<HubConnection> Connected(Guid user, HttpTransportType transport)
    {
        var connection = factory.Hub(user, _tenant, transport);
        await connection.StartAsync();

        // the server answers the handshake first and then registers the connection, so a push made right away could miss it
        using var scope = factory.Services.CreateScope();
        var connections = scope.ServiceProvider.GetRequiredService<IUserConnections>();
        var owner = UserIdData.From(user.ToString(), _tenant.ToString());
        var deadline = DateTime.UtcNow + Wait;
        while ((await connections.GetUsersConnectionsAsync([owner])).Count == 0)
        {
            Assert.True(DateTime.UtcNow < deadline, "the server did not register the connection");
            await Task.Delay(20);
        }

        return connection;
    }

    [Fact]
    public async Task Sample_ServesOpenApiDocument()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("api/v1/notifications", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(HttpTransportType.WebSockets)]
    [InlineData(HttpTransportType.LongPolling)]
    public async Task HandShake_ArrivesAfterTheConnectionIsStored(HttpTransportType transport)
    {
        // the documented ready signal: when the client sees HandShake, a push to the user already finds the connection
        var user = Guid.NewGuid();
        var owner = UserIdData.From(user.ToString(), _tenant.ToString());
        var stored = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var connection = factory.Hub(user, _tenant, transport);
        connection.On<string>("HandShake", async _ =>
        {
            using var scope = factory.Services.CreateScope();
            var ids = await scope.ServiceProvider.GetRequiredService<IUserConnections>().GetUsersConnectionsAsync([owner]);
            stored.TrySetResult(ids.Count > 0);
        });

        await connection.StartAsync();

        Assert.True(await stored.Task.WaitAsync(Wait));
    }

    [Fact]
    public async Task Sample_Starts()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("api/v1/notifications");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(HttpTransportType.WebSockets)]
    [InlineData(HttpTransportType.LongPolling)]
    public async Task HubClient_ConnectsWithToken_ReceivesSendNotification(HttpTransportType transport)
    {
        var user = Guid.NewGuid();
        await using var connection = await Connected(user, transport);
        var received = Next(connection, "SendNotification");

        var response = await factory.Client(user, _tenant).PostAsync("api/v1/sample/notify?text=hello", null);
        var notification = await received;

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("hello", notification.GetProperty("message").GetProperty("text").GetString());
        Assert.Equal("Unread", notification.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData(HttpTransportType.WebSockets)]
    [InlineData(HttpTransportType.LongPolling)]
    public async Task HubClient_WithoutAToken_IsRefused(HttpTransportType transport)
    {
        await using var connection = factory.Hub(null, _tenant, transport);

        var failure = await Assert.ThrowsAnyAsync<HttpRequestException>(() => connection.StartAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, failure.StatusCode);
    }

    [Fact]
    public async Task Notifications_WithoutAToken_Are401()
    {
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("api/v1/notifications")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("api/v1/notifications/read", null)).StatusCode);
    }

    [Theory]
    [InlineData(HttpTransportType.WebSockets)]
    [InlineData(HttpTransportType.LongPolling)]
    public async Task ClientEvent_ReachesTheHandler(HttpTransportType transport)
    {
        await using var connection = await Connected(Guid.NewGuid(), transport);
        var echoed = Next(connection, "chat.echo");

        await connection.InvokeAsync("ClientEvent", new { eventName = "chat", data = new { text = "hi" } });

        Assert.Equal("hi", (await echoed).GetProperty("text").GetString());
    }

    [Theory]
    [InlineData(HttpTransportType.WebSockets)]
    [InlineData(HttpTransportType.LongPolling)]
    public async Task ClientEvent_NotOnTheAllowedList_IsRejected(HttpTransportType transport)
    {
        await using var connection = await Connected(Guid.NewGuid(), transport);

        await Assert.ThrowsAsync<HubException>(() => connection.InvokeAsync("ClientEvent", new { eventName = "admin", data = 1 }));
    }

    [Theory]
    [InlineData(HttpTransportType.WebSockets)]
    [InlineData(HttpTransportType.LongPolling)]
    public async Task AfterSendNotification_GetAndRead_Work(HttpTransportType transport)
    {
        var user = Guid.NewGuid();
        await using var connection = await Connected(user, transport);
        var received = Next(connection, "SendNotification");
        var client = factory.Client(user, _tenant);
        await client.PostAsync("api/v1/sample/notify?text=read-me", null);
        var id = (await received).GetProperty("id").GetGuid();

        var fetched = await client.GetAsync($"api/v1/notifications/{id}");
        var read = await client.PostAsync($"api/v1/notifications/{id}/read", null);
        var listed = await client.GetFromJsonAsync<JsonElement>("api/v1/notifications?status=Read");

        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
        Assert.Equal("Unread", (await fetched.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal("Read", (await read.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        Assert.Equal(id, listed.GetProperty("items")[0].GetProperty("id").GetGuid());
    }

    [Theory]
    [InlineData(HttpTransportType.WebSockets)]
    [InlineData(HttpTransportType.LongPolling)]
    public async Task APushToUserA_DoesNotReachUserB(HttpTransportType transport)
    {
        var alice = Guid.NewGuid();
        var bob = Guid.NewGuid();
        await using var aliceConnection = await Connected(alice, transport);
        await using var bobConnection = await Connected(bob, transport);
        var forAlice = Next(aliceConnection, "SendNotification");
        var forBob = Next(bobConnection, "SendNotification");

        await factory.Client(alice, _tenant).PostAsync("api/v1/sample/notify?text=private", null);
        await forAlice;

        var winner = await Task.WhenAny(forBob, Task.Delay(TimeSpan.FromSeconds(1.5)));
        Assert.NotSame(forBob, winner);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.Client(bob, _tenant).GetAsync($"api/v1/notifications/{Guid.NewGuid()}")).StatusCode);
    }

    [Theory]
    [InlineData(HttpTransportType.WebSockets)]
    [InlineData(HttpTransportType.LongPolling)]
    public async Task AnOversizeMessage_ClosesTheConnection(HttpTransportType transport)
    {
        await using var connection = await Connected(Guid.NewGuid(), transport);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };

        await Record.ExceptionAsync(() => connection.InvokeAsync("ClientEvent", new { eventName = "chat", data = new { text = new string('x', 100_000) } }));

        await closed.Task.WaitAsync(Wait);
        Assert.Equal(HubConnectionState.Disconnected, connection.State);
    }

    [Fact]
    public void GettingStarted_BlockOfTheReadme_IsTheSamplesSetup()
    {
        var root = RepositoryRoot();
        var readme = File.ReadAllText(Path.Combine(root, "README.md"));
        var heading = readme.IndexOf("## Getting started", StringComparison.Ordinal);
        var open = readme.IndexOf("```csharp", heading, StringComparison.Ordinal);
        var close = readme.IndexOf("```", open + 9, StringComparison.Ordinal);
        var block = Lines(readme[(open + 9)..close]);
        var program = Lines(File.ReadAllText(Path.Combine(root, "server", "samples", "TabTabGo.WebStream.Sample", "Program.cs")));

        Assert.NotEmpty(block);
        var next = 0;
        foreach (var line in block)
        {
            var found = program.FindIndex(next, candidate => candidate == line);
            Assert.True(found >= 0, $"the README line is not in the sample, in this order: {line}");
            next = found + 1;
        }
    }

    private static List<string> Lines(string text) =>
        [.. text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0 && !line.StartsWith("//", StringComparison.Ordinal))];

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "server", "TabTabGo.WebStream.sln")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }
}
