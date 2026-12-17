using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.SignalR.ReceivedEvent;

namespace TabTabGo.WebStream.SignalR.Hub
{
    /// <summary>
    /// The SignalR entry of WebStream. It authenticates the caller, collects the connection details and hands every
    /// connect, disconnect and client event to <see cref="IWebStreamInbound"/>; it holds no rules of its own.
    /// </summary>
    public class WebStreamHub<TUserKey, TTenantKey>(
        IWebStreamInbound inbound,
        TabTabGo.Core.Services.ISecurityService<TUserKey, TTenantKey> securityService,
        IOptions<WebStreamHubOptions> options,
        ILogger<WebStreamHub<TUserKey, TTenantKey>>? logger = null)
        : Microsoft.AspNetCore.SignalR.Hub where TUserKey : struct where TTenantKey : struct
    {
        public override Task OnConnectedAsync()
        {
            _ = (inbound, securityService, options, logger); // TODO: stub for the red tests
            return base.OnConnectedAsync();
        }

        public override Task OnDisconnectedAsync(Exception? exception) => base.OnDisconnectedAsync(exception);

        public Task ClientEvent(SignalReceiveEvent webStreamMessage) => Task.CompletedTask;
    }
}
