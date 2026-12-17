using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;

namespace TabTabGo.WebStream.SignalR.Hub;

/// <summary>
/// Makes <c>IHttpContextAccessor.HttpContext</c> the connect-time request of the connection around connect, every hub
/// invocation and disconnect, and restores the previous value afterwards. On long polling and server-sent events the accessor
/// has no request inside hub calls, so a host <c>ISecurityService</c> that reads it would see no user and the connection would
/// be aborted. Does nothing when the host registered no accessor.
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
        if (accessor is null || connectRequest is null)
        {
            return NoScope.Instance;
        }

        var previous = accessor.HttpContext;
        accessor.HttpContext = connectRequest;
        return new Restore(accessor, previous);
    }

    private sealed class Restore(IHttpContextAccessor accessor, HttpContext? previous) : IDisposable
    {
        public void Dispose() => accessor.HttpContext = previous;
    }

    private sealed class NoScope : IDisposable
    {
        public static readonly NoScope Instance = new();

        public void Dispose()
        {
        }
    }
}
