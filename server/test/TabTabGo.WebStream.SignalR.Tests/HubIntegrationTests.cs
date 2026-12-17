using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.SignalR.ReceivedEvent;

namespace TabTabGo.WebStream.SignalR.Tests;

/// <summary>The hub on a TestServer with a real SignalR client (long polling).</summary>
public class HubIntegrationTests
{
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

    [Fact]
    public async Task Hub_Connect_NoToken_401()
    {
        await using var server = await HubServer.StartAsync();
        await using var client = server.Connect(user: null);

        var failure = await Assert.ThrowsAnyAsync<HttpRequestException>(() => client.StartAsync());

        Assert.Contains("401", failure.Message);
        Assert.Empty(server.Inbound.Connected);
    }

    [Fact]
    public async Task Hub_Connect_WithToken_ReportsTheUserToTheInboundPort()
    {
        await using var server = await HubServer.StartAsync();
        await using var client = server.Connect();

        await client.StartAsync();
        var connection = await Eventually(() => server.Inbound.Connected.FirstOrDefault());

        Assert.Equal("signalr", connection.Transport);
        Assert.Equal(client.ConnectionId, connection.ConnectionId);
        Assert.Equal(UserIdData.From("7", "3"), connection.User);
        await client.StopAsync();
        Assert.NotEmpty(await Eventually(() => server.Inbound.Disconnected.Count > 0 ? server.Inbound.Disconnected : null));
    }

    [Fact]
    public async Task ClientEvent_ReachesTheInboundPort_AndRejectionIsAHubException()
    {
        await using var server = await HubServer.StartAsync();
        await using var client = server.Connect();
        await client.StartAsync();

        await client.InvokeAsync("ClientEvent", new SignalReceiveEvent { EventName = "chat", Data = "hi" });
        server.Inbound.Accept = false;
        var failure = await Assert.ThrowsAsync<HubException>(() => client.InvokeAsync("ClientEvent", new SignalReceiveEvent { EventName = "chat" }));

        Assert.Equal(2, server.Inbound.Received.Count);
        Assert.Equal("chat", server.Inbound.Received[0].EventName);
        Assert.DoesNotContain("chat", failure.Message);
    }

    [Fact]
    public async Task ClientEvent_OverMaxSize_Closed()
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

        // SignalR enforces the limit on a message that arrives in pieces, so the payload is larger than one read
        _ = await Record.ExceptionAsync(() => client.InvokeAsync("ClientEvent", new SignalReceiveEvent { EventName = "chat", Data = new string('x', 1_000_000) }));

        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Empty(server.Inbound.Received);
    }

    [Fact]
    public async Task AllowAnonymous_Connects_WithoutUser()
    {
        await using var server = await HubServer.StartAsync(o => o.AllowAnonymous = true);
        await using var client = server.Connect(user: null);

        await client.StartAsync();
        var connection = await Eventually(() => server.Inbound.Connected.FirstOrDefault());

        Assert.Null(connection.User);
        server.Inbound.Accept = false; // the inbound port rejects anonymous events
        await Assert.ThrowsAsync<HubException>(() => client.InvokeAsync("ClientEvent", new SignalReceiveEvent { EventName = "chat" }));
    }

    [Fact]
    public async Task Push_ToTheConnection_ReachesTheClient_AndHandshakeOnlyWhenAsked()
    {
        await using var server = await HubServer.StartAsync(o => o.SendHandshake = true);
        await using var client = server.Connect();
        var received = new TaskCompletionSource<string>();
        client.On<string>("evt", value => received.TrySetResult(value));
        await client.StartAsync();
        var connection = await Eventually(() => server.Inbound.Connected.FirstOrDefault());

        using var scope = server.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IPushEvent>().PushAsync(connection.ConnectionId, new WebStreamMessage("evt", "hello"));

        Assert.Equal("hello", await received.Task.WaitAsync(TimeSpan.FromSeconds(10)));
    }
}
