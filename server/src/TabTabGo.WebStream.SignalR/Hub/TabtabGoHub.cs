using Microsoft.AspNetCore.SignalR;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.SignalR.ReceivedEvent;

namespace TabTabGo.WebStream.SignalR.Hub
{

    public class WebStreamHub<TUserKey, TTenantKey>(
        IReceiveEvent eventHandler,
        IConnectionManager connectionManager,
        TabTabGo.Core.Services.ISecurityService<TUserKey, TTenantKey> securityService,
        IUserConnections connections)
        : Microsoft.AspNetCore.SignalR.Hub where TUserKey : struct where TTenantKey : struct
    {
        public override async Task OnConnectedAsync()
        {
            await base.OnConnectedAsync();
            // get relative client info from headers
            // justified: a hub connection always has an HttpContext on the WebSockets / SSE / long polling transports (WS-23 makes this null-safe in A4)
            var httpContext = Context.GetHttpContext()!;
            var host = httpContext.Request.Headers["Host"];
            var userAgent = httpContext.Request.Headers["User-Agent"];
            var realIP = httpContext.Request.Headers["X-Real-IP"];
            var forwardeds = httpContext.Request.Headers["X-Forwarded-For"];
            var connectedInfo = new Dictionary<string, object>()
            {
                {"Host", host},
                {"UserAgent", userAgent},
                {"Real-IP", realIP},
                {"Forward-For", forwardeds},
            };
            var userId = GetUserIdData();
            var userConnections = await connections.GetUserConnectionIdsAsync(userId);
            if (!userConnections.Contains(this.Context.ConnectionId))
            {
                await connectionManager.RegisterConnectionAsync(this.Context.ConnectionId, userId, connectedInfo);
            }
            else
            {
                await connectionManager.ReRegisterConnectionAsync(this.Context.ConnectionId, userId);
            }
        }
        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            var userId = GetUserIdData();
            await connectionManager.UnRegisterConnectionAsync(this.Context.ConnectionId, userId);

        }
        public Task ClientEvent(SignalReceiveEvent webStreamMessage)
        {
            var userId = GetUserIdData();
            return eventHandler.OnEventReceived(userId, new WebStreamMessage(webStreamMessage.EventName, webStreamMessage.Data));
        }
        private UserIdData GetUserIdData()
        {
            return UserIdData.From(securityService.GetUserId().ToString() ?? string.Empty, securityService.GetTenantId().ToString() ?? string.Empty);
        }
    }
}
