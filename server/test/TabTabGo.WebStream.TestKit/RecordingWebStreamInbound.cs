using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.TestKit;

/// <summary>
/// A stand-in for the inbound port, for testing a transport. Records every call; the result of
/// <see cref="ReceivedAsync"/> is <see cref="Accept"/>.
/// </summary>
public class RecordingWebStreamInbound : IWebStreamInbound
{
    /// <summary>One recorded <c>ReceivedAsync</c> call.</summary>
    public sealed record ReceivedCall(WebStreamConnection Connection, string? EventName, object? Data, CancellationToken Token);

    public List<WebStreamConnection> Connected { get; } = [];

    public List<WebStreamConnection> Disconnected { get; } = [];

    public List<ReceivedCall> Received { get; } = [];

    /// <summary>The answer of <see cref="ReceivedAsync"/>; <c>true</c> by default.</summary>
    public bool Accept { get; set; } = true;

    public Task ConnectedAsync(WebStreamConnection connection, CancellationToken cancellationToken = default)
    {
        Connected.Add(connection);
        return Task.CompletedTask;
    }

    public Task DisconnectedAsync(WebStreamConnection connection, CancellationToken cancellationToken = default)
    {
        Disconnected.Add(connection);
        return Task.CompletedTask;
    }

    public Task<bool> ReceivedAsync(WebStreamConnection connection, string? eventName, object? data, CancellationToken cancellationToken = default)
    {
        Received.Add(new ReceivedCall(connection, eventName, data, cancellationToken));
        return Task.FromResult(Accept);
    }
}
