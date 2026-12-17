using Microsoft.AspNetCore.SignalR;
using Moq;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.SignalR.ReceivedEvent;

namespace TabTabGo.WebStream.SignalR.Tests;

public class HubTests
{
    [Fact]
    public async Task OnConnected_WithUser_CallsInboundWithTransportSignalr()
    {
        var harness = new HubHarness();

        await harness.Hub().OnConnectedAsync();

        var connection = Assert.Single(harness.Inbound.Connected);
        Assert.Equal("signalr", connection.Transport);
        Assert.Equal("conn-1", connection.ConnectionId);
        Assert.Equal(UserIdData.From("7", "3"), connection.User);
        harness.Context.Verify(c => c.Abort(), Times.Never);
    }

    [Fact]
    public async Task OnConnected_NoUserId_Aborts()
    {
        var harness = new HubHarness(userId: null);

        await harness.Hub().OnConnectedAsync();

        harness.Context.Verify(c => c.Abort(), Times.Once);
        Assert.Empty(harness.Inbound.Connected);
    }

    [Fact]
    public async Task OnConnected_AllowAnonymous_NotRegistered()
    {
        var harness = new HubHarness(userId: null);
        harness.Options.AllowAnonymous = true;

        await harness.Hub().OnConnectedAsync();

        harness.Context.Verify(c => c.Abort(), Times.Never);
        // the inbound port decides what an anonymous connection may do; the hub only reports it, without a user
        Assert.Null(Assert.Single(harness.Inbound.Connected).User);
    }

    [Fact]
    public async Task OnConnected_NullTenant_UserHasEmptyTenant()
    {
        var harness = new HubHarness(tenantId: null);

        await harness.Hub().OnConnectedAsync();

        Assert.Equal(UserIdData.From("7", string.Empty), Assert.Single(harness.Inbound.Connected).User);
    }

    [Fact]
    public async Task OnConnected_MetadataAreStrings()
    {
        var harness = new HubHarness();
        harness.Options.CaptureConnectionMetadata = true; // opt in: the default stores nothing

        await harness.Hub().OnConnectedAsync();

        var metadata = Assert.Single(harness.Inbound.Connected).Metadata!;
        Assert.Equal("example.test", Assert.IsType<string>(metadata["Host"]));
        Assert.Equal("test-agent", Assert.IsType<string>(metadata["UserAgent"]));
        Assert.Equal("10.1.2.3", Assert.IsType<string>(metadata["RemoteIp"]));
    }

    [Fact]
    public async Task OnConnected_SpoofedForwardedFor_NotStored()
    {
        var harness = new HubHarness();
        harness.Options.CaptureConnectionMetadata = true; // opt in: the default stores nothing
        harness.Http!.Request.Headers["X-Forwarded-For"] = "6.6.6.6";
        harness.Http.Request.Headers["X-Real-IP"] = "7.7.7.7";

        await harness.Hub().OnConnectedAsync();

        var metadata = Assert.Single(harness.Inbound.Connected).Metadata!;
        Assert.DoesNotContain(metadata.Values, value => value.ToString()!.Contains("6.6.6.6") || value.ToString()!.Contains("7.7.7.7"));
        Assert.DoesNotContain(metadata.Keys, key => key.Contains("Forward", StringComparison.OrdinalIgnoreCase) || key.Contains("Real", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task OnConnected_NoHttpContext_Registers()
    {
        var harness = new HubHarness(withHttpContext: false);

        await harness.Hub().OnConnectedAsync();

        var connection = Assert.Single(harness.Inbound.Connected);
        Assert.Null(connection.Metadata);
        Assert.NotNull(connection.User);
    }

    [Fact]
    public async Task CaptureConnectionMetadata_Default_StoresNoMetadata()
    {
        var harness = new HubHarness(); // default options: no IP address, user agent or host is collected, so none is stored

        await harness.Hub().OnConnectedAsync();

        var connection = Assert.Single(harness.Inbound.Connected);
        Assert.True(connection.Metadata is null or { Count: 0 });
        Assert.NotNull(connection.User);
    }

    [Fact]
    public async Task OnConnected_CaptureOff_NoMetadata()
    {
        var harness = new HubHarness();
        harness.Options.CaptureConnectionMetadata = false;

        await harness.Hub().OnConnectedAsync();

        Assert.Null(Assert.Single(harness.Inbound.Connected).Metadata);
    }

    [Fact]
    public async Task OnDisconnected_CallsInbound_AndBase()
    {
        var harness = new HubHarness();

        await harness.Hub().OnDisconnectedAsync(new InvalidOperationException("socket closed"));
        await harness.Hub().OnDisconnectedAsync(null);

        Assert.Equal(2, harness.Inbound.Disconnected.Count);
        Assert.Equal(UserIdData.From("7", "3"), harness.Inbound.Disconnected[0].User);
    }

    [Fact]
    public async Task OnDisconnected_Anonymous_ReportsWithoutUser()
    {
        var harness = new HubHarness(userId: null);

        await harness.Hub().OnDisconnectedAsync(null);

        Assert.Null(Assert.Single(harness.Inbound.Disconnected).User);
    }

    [Fact]
    public async Task ClientEvent_CallsInbound_WithTheNameAndPayload()
    {
        var harness = new HubHarness();
        var payload = new { Text = "hi" };

        await harness.Hub().ClientEvent(new SignalReceiveEvent { EventName = "chat", Data = payload });

        var call = Assert.Single(harness.Inbound.Received);
        Assert.Equal("chat", call.EventName);
        Assert.Same(payload, call.Data);
        Assert.Equal("signalr", call.Connection.Transport);
        Assert.Equal(UserIdData.From("7", "3"), call.Connection.User);
    }

    [Fact]
    public async Task ClientEvent_Rejected_HubException()
    {
        var harness = new HubHarness();
        harness.Inbound.Accept = false;

        var failure = await Assert.ThrowsAsync<HubException>(() => harness.Hub().ClientEvent(new SignalReceiveEvent { EventName = "chat" }));

        Assert.DoesNotContain("chat", failure.Message); // generic: no echo of the client's input
    }

    [Fact]
    public async Task ClientEvent_Anonymous_HubException()
    {
        var harness = new HubHarness(userId: null);
        harness.Options.AllowAnonymous = true;
        harness.Inbound.Accept = false; // the inbound port rejects anonymous events

        await Assert.ThrowsAsync<HubException>(() => harness.Hub().ClientEvent(new SignalReceiveEvent { EventName = "chat" }));
        Assert.Null(Assert.Single(harness.Inbound.Received).Connection.User);
    }

    [Fact]
    public async Task Hub_HoldsNoGate()
    {
        var harness = new HubHarness();

        await harness.Hub().ClientEvent(new SignalReceiveEvent { EventName = string.Empty });
        await harness.Hub().ClientEvent(new SignalReceiveEvent { EventName = new string('x', 5000) });

        // the hub never checks names itself: both reach the inbound port, which owns the rules
        Assert.Equal(2, harness.Inbound.Received.Count);
    }

    [Fact]
    public void SignalReceiveEvent_HasDefaults()
    {
        var message = new SignalReceiveEvent();

        Assert.Equal(string.Empty, message.EventName);
        Assert.Null(message.Data);
    }

    [Fact]
    public async Task Identity_IsResolvedOnce_PerConnection()
    {
        var harness = new HubHarness();
        await harness.Hub().OnConnectedAsync();
        harness.Security.Setup(s => s.GetUserId()).Returns((int?)null); // the transport no longer shows the request

        await harness.Hub().ClientEvent(new SignalReceiveEvent { EventName = "chat" });
        await harness.Hub().OnDisconnectedAsync(null);

        Assert.Equal(UserIdData.From("7", "3"), Assert.Single(harness.Inbound.Received).Connection.User);
        Assert.Equal(UserIdData.From("7", "3"), Assert.Single(harness.Inbound.Disconnected).User);
    }

    [Fact]
    public async Task Identity_Anonymous_StaysAnonymous_ForTheConnection()
    {
        var harness = new HubHarness(userId: null);
        harness.Options.AllowAnonymous = true;
        await harness.Hub().OnConnectedAsync();
        harness.Security.Setup(s => s.GetUserId()).Returns((int?)5); // a later call must not turn the connection into a user

        await harness.Hub().ClientEvent(new SignalReceiveEvent { EventName = "chat" });

        Assert.Null(Assert.Single(harness.Inbound.Received).Connection.User);
    }
}
