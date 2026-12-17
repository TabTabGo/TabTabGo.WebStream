using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using TabTabGo.WebStream.SignalR.Hub;

namespace TabTabGo.WebStream.SignalR.Tests;

public class HttpContextHubFilterTests
{
    private static Mock<HubCallerContext> Caller(HttpContext? http)
    {
        var features = new FeatureCollection();
        if (http is not null)
        {
            features.Set<IHttpContextFeature>(new Feature(http));
        }

        var context = new Mock<HubCallerContext>();
        context.SetupGet(c => c.Features).Returns(features);
        return context;
    }

    private static HttpContextHubFilter Filter(IHttpContextAccessor? accessor)
    {
        var services = new ServiceCollection();
        if (accessor is not null)
        {
            services.AddSingleton(accessor);
        }

        return new HttpContextHubFilter(services.BuildServiceProvider());
    }

    private static HubLifetimeContext Lifetime(HubCallerContext caller) => new(caller, Mock.Of<IServiceProvider>(), Mock.Of<Microsoft.AspNetCore.SignalR.Hub>());

    [Fact]
    public async Task Filter_SetsTheConnectRequestAroundEveryCall()
    {
        var accessor = new HttpContextAccessor();
        var connectRequest = new DefaultHttpContext();
        var caller = Caller(connectRequest);
        var seen = new List<HttpContext?>();
        var filter = Filter(accessor);
        var invocation = new HubInvocationContext(caller.Object, Mock.Of<IServiceProvider>(), Mock.Of<Microsoft.AspNetCore.SignalR.Hub>(), typeof(object).GetMethods()[0], []);

        await filter.OnConnectedAsync(Lifetime(caller.Object), _ =>
        {
            seen.Add(accessor.HttpContext);
            return Task.CompletedTask;
        });
        await filter.InvokeMethodAsync(invocation, _ =>
        {
            seen.Add(accessor.HttpContext);
            return ValueTask.FromResult<object?>(null);
        });
        await filter.OnDisconnectedAsync(Lifetime(caller.Object), null, (_, _) =>
        {
            seen.Add(accessor.HttpContext);
            return Task.CompletedTask;
        });

        Assert.Equal(3, seen.Count);
        Assert.All(seen, request => Assert.Same(connectRequest, request));
    }

    [Fact]
    public async Task Filter_AccessorAlreadySet_LeavesItUntouched()
    {
        // WebSockets: the accessor already holds the connect request of the flow; replacing it would null the holder on restore
        var accessor = new HttpContextAccessor();
        var current = new DefaultHttpContext();
        accessor.HttpContext = current;
        var caller = Caller(new DefaultHttpContext());
        var seen = new List<HttpContext?>();

        await Filter(accessor).OnConnectedAsync(Lifetime(caller.Object), _ =>
        {
            seen.Add(accessor.HttpContext);
            return Task.CompletedTask;
        });

        Assert.Same(current, Assert.Single(seen));
        Assert.Same(current, accessor.HttpContext);
    }

    [Fact]
    public async Task Filter_RestoresEvenWhenTheCallThrows()
    {
        var accessor = new HttpContextAccessor();
        var caller = Caller(new DefaultHttpContext());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Filter(accessor).OnConnectedAsync(Lifetime(caller.Object), _ => throw new InvalidOperationException("boom")));

        Assert.Null(accessor.HttpContext);
    }

    [Fact]
    public async Task Filter_WithoutAnAccessor_OrWithoutARequest_JustCallsNext()
    {
        var called = 0;
        var accessor = new HttpContextAccessor();

        await Filter(null).OnConnectedAsync(Lifetime(Caller(new DefaultHttpContext()).Object), _ =>
        {
            called++;
            return Task.CompletedTask;
        });
        await Filter(accessor).OnConnectedAsync(Lifetime(Caller(null).Object), _ =>
        {
            called++;
            return Task.CompletedTask;
        });

        Assert.Equal(2, called);
        Assert.Null(accessor.HttpContext);
    }

    private sealed class Feature(HttpContext httpContext) : IHttpContextFeature
    {
        public HttpContext? HttpContext { get; set; } = httpContext;
    }
}
