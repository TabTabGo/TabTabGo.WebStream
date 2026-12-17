using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.SignalR.ReceivedEvent;

namespace TabTabGo.WebStream.SignalR.Tests;

/// <summary>The hub on a TestServer with a real SignalR client, over every transport a browser may fall back to.</summary>
public class HubIntegrationTests
{
    public static TheoryData<HttpTransportType> Transports => new()
    {
        HttpTransportType.WebSockets,
        HttpTransportType.LongPolling,
        HttpTransportType.ServerSentEvents,
    };

    private static async Task<T> Eventually<T>(Func<T?> read) where T : class
    {
        for (var i = 0; i < 100; i++)
        {
            if (read() is { } value)
            {
                return value;
            }

            await Task.Delay(20);
        }

        throw new TimeoutException("the expected state did not arrive");
    }

    [Theory]
    [MemberData(nameof(Transports))]
    public async Task Hub_Connect_NoToken_401(HttpTransportType transport)
    {
        await using var server = await HubServer.StartAsync();
        await using var client = server.Connect(user: null, transport: transport);

        var failure = await Assert.ThrowsAnyAsync<HttpRequestException>(() => client.StartAsync());

        Assert.Contains("401", failure.Message);
        Assert.Empty(server.Inbound.Connected);
    }

    [Theory]
    [MemberData(nameof(Transports))]
    public async Task Hub_Connect_WithToken_ReportsTheUserToTheInboundPort(HttpTransportType transport)
    {
        await using var server = await HubServer.StartAsync();
        await using var client = server.Connect(transport: transport);

        await client.StartAsync();
        var connection = await Eventually(() => server.Inbound.Connected.FirstOrDefault());

        Assert.Equal("signalr", connection.Transport);
        Assert.Equal(client.ConnectionId, connection.ConnectionId);
        Assert.Equal(UserIdData.From("7", "3"), connection.User);
        await client.StopAsync();
        Assert.NotEmpty(await Eventually(() => server.Inbound.Disconnected.Count > 0 ? server.Inbound.Disconnected : null));
    }

    [Fact]
    public async Task OnDisconnected_LongPolling_UnregistersTheConnectUser()
    {
        await using var server = await HubServer.StartAsync();
        await using var client = server.Connect(transport: HttpTransportType.LongPolling);
        await client.StartAsync();
        await Eventually(() => server.Inbound.Connected.FirstOrDefault());
        var connectionId = client.ConnectionId;

        await client.StopAsync();

        var disconnected = await Eventually(() => server.Inbound.Disconnected.FirstOrDefault());
        // not anonymous: the disconnect resolves the same user as the connect, so the stored row and the gauge are released
        Assert.Equal(UserIdData.From("7", "3"), disconnected.User);
        Assert.Equal(connectionId, disconnected.ConnectionId);
    }

    [Theory]
    [MemberData(nameof(Transports))]
    public async Task ClientEvent_ReachesTheInboundPort_AndRejectionIsAHubException(HttpTransportType transport)
    {
        await using var server = await HubServer.StartAsync();
        await using var client = server.Connect(transport: transport);
        await client.StartAsync();

        await client.InvokeAsync("ClientEvent", new SignalReceiveEvent { EventName = "chat", Data = "hi" });
        server.Inbound.Accept = false;
        var failure = await Assert.ThrowsAsync<HubException>(() => client.InvokeAsync("ClientEvent", new SignalReceiveEvent { EventName = "chat" }));

        Assert.Equal(2, server.Inbound.Received.Count);
        Assert.Equal("chat", server.Inbound.Received[0].EventName);
        Assert.Equal(UserIdData.From("7", "3"), server.Inbound.Received[0].Connection.User);
        Assert.DoesNotContain("chat", failure.Message);
    }

    [Fact]
    public async Task MaxReceiveMessageBytes_256_Rejects1000Bytes()
    {
        await using var server = await HubServer.StartAsync(o => o.MaxReceiveMessageBytes = 256);
        await using var client = server.Connect();
        await client.StartAsync();
        var closed = new TaskCompletionSource();
        client.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };

        _ = await Record.ExceptionAsync(() => client.InvokeAsync("ClientEvent", new SignalReceiveEvent { EventName = "chat", Data = new string('x', 1000) }));

        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Empty(server.Inbound.Received);
    }

    [Fact]
    public async Task MaxReceiveMessageBytes_100000_Accepts40KB()
    {
        // the global SignalR limit is 32 KB: this proves the per-hub value overrides it
        await using var server = await HubServer.StartAsync(o => o.MaxReceiveMessageBytes = 100_000);
        await using var client = server.Connect();
        await client.StartAsync();

        await client.InvokeAsync("ClientEvent", new SignalReceiveEvent { EventName = "chat", Data = new string('x', 40_000) });

        Assert.Single(server.Inbound.Received);
        Assert.Equal(HubConnectionState.Connected, client.State);
    }

    [Theory]
    [MemberData(nameof(Transports))]
    public async Task AllowAnonymous_Connects_WithoutUser(HttpTransportType transport)
    {
        await using var server = await HubServer.StartAsync(o => o.AllowAnonymous = true);
        await using var client = server.Connect(user: null, transport: transport);

        await client.StartAsync();
        var connection = await Eventually(() => server.Inbound.Connected.FirstOrDefault());

        Assert.Null(connection.User);
        server.Inbound.Accept = false; // the inbound port rejects anonymous events
        await Assert.ThrowsAsync<HubException>(() => client.InvokeAsync("ClientEvent", new SignalReceiveEvent { EventName = "chat" }));
    }

    [Theory]
    [MemberData(nameof(Transports))]
    public async Task Push_ToTheConnection_ReachesTheClient(HttpTransportType transport)
    {
        await using var server = await HubServer.StartAsync(o => o.SendHandshake = true);
        await using var client = server.Connect(transport: transport);
        var received = new TaskCompletionSource<string>();
        client.On<string>("evt", value => received.TrySetResult(value));
        await client.StartAsync();
        var connection = await Eventually(() => server.Inbound.Connected.FirstOrDefault());

        using var scope = server.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IPushEvent>().PushAsync(connection.ConnectionId, new WebStreamMessage("evt", "hello"));

        Assert.Equal("hello", await received.Task.WaitAsync(TimeSpan.FromSeconds(10)));
    }
}
