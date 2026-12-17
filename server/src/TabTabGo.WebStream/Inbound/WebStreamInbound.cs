using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.DependencyInjection;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.Inbound;

internal sealed class WebStreamInbound(
    IConnectionManager connectionManager,
    IUserConnections userConnections,
    IReceiveEvent receiveEvent,
    IOptions<WebStreamOptions> options,
    ILoggerFactory? loggerFactory = null) : IWebStreamInbound
{
    public Task ConnectedAsync(WebStreamConnection connection, CancellationToken cancellationToken = default)
    {
        _ = (connectionManager, userConnections, receiveEvent, options, loggerFactory); // TODO: stub for the red tests
        throw new NotImplementedException();
    }

    public Task DisconnectedAsync(WebStreamConnection connection, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    public Task<bool> ReceivedAsync(WebStreamConnection connection, string? eventName, object? data, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}
