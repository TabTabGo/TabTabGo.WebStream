using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;

namespace TabTabGo.WebStream.SignalR.Hub;

/// <summary>
/// Makes <c>IHttpContextAccessor.HttpContext</c> the connect-time request of the connection around connect, every hub
/// invocation and disconnect, and clears it afterwards. On long polling and server-sent events the accessor
/// has no request inside hub calls, so a host <c>ISecurityService</c> that reads it would see no user and the connection would
/// be aborted. It sets the accessor only when it holds no request: on WebSockets it already holds the connect request, and
/// replacing it would null the previous holder of the flow. Does nothing when the host registered no accessor.
/// </summary>
internal sealed class HttpContextHubFilter(IServiceProvider serviceProvider) : IHubFilter
{
    public async ValueTask<object?> InvokeMethodAsync(HubInvocationContext invocationContext, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        using (Scope(invocationContext.Context))
        {
            return await next(invocationContext);
        }
    }

    public async Task OnConnectedAsync(HubLifetimeContext context, Func<HubLifetimeContext, Task> next)
    {
        using (Scope(context.Context))
        {
            await next(context);
        }
    }

    public async Task OnDisconnectedAsync(HubLifetimeContext context, Exception? exception, Func<HubLifetimeContext, Exception?, Task> next)
    {
        using (Scope(context.Context))
        {
            await next(context, exception);
        }
    }

    private IDisposable Scope(HubCallerContext context)
    {
        var accessor = serviceProvider.GetService(typeof(IHttpContextAccessor)) as IHttpContextAccessor;
        var connectRequest = context.GetHttpContext();
        if (accessor is null || connectRequest is null || accessor.HttpContext is not null)
        {
            return NoScope.Instance;
        }

        accessor.HttpContext = connectRequest;
        return new Restore(accessor);
    }

    private sealed class Restore(IHttpContextAccessor accessor) : IDisposable
    {
        public void Dispose() => accessor.HttpContext = null;
    }

    private sealed class NoScope : IDisposable
    {
        public static readonly NoScope Instance = new();

        public void Dispose()
        {
        }
    }
}
