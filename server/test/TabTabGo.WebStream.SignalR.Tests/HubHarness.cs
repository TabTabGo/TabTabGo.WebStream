using System.Net;
using Microsoft.AspNetCore.Http.Connections.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TabTabGo.Core.Services;
using TabTabGo.WebStream.SignalR.Hub;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.SignalR.Tests;

/// <summary>A hub with its collaborators faked, for unit tests that need no server.</summary>
public sealed class HubHarness
{
    public RecordingWebStreamInbound Inbound { get; } = new();

    public Mock<ISecurityService<int, int>> Security { get; } = new();

    public Mock<HubCallerContext> Context { get; } = new();

    public WebStreamHubOptions Options { get; } = new();

    public DefaultHttpContext? Http { get; private set; }

    public HubHarness(int? userId = 7, int? tenantId = 3, bool withHttpContext = true)
    {
        Security.Setup(s => s.GetUserId()).Returns(userId);
        Security.Setup(s => s.GetTenantId()).Returns(tenantId);
        Context.SetupGet(c => c.ConnectionId).Returns("conn-1");
        Context.SetupGet(c => c.Items).Returns(new Dictionary<object, object?>());
        Context.SetupGet(c => c.ConnectionAborted).Returns(CancellationToken.None);
        var features = new FeatureCollection();
        if (withHttpContext)
        {
            Http = new DefaultHttpContext();
            Http.Request.Headers["Host"] = "example.test";
            Http.Request.Headers["User-Agent"] = "test-agent";
            Http.Connection.RemoteIpAddress = IPAddress.Parse("10.1.2.3");
            features.Set<IHttpContextFeature>(new HttpContextFeature(Http));
        }

        Context.SetupGet(c => c.Features).Returns(features);
    }

    public WebStreamHub<int, int> Hub() =>
        new(Inbound, Security.Object, Microsoft.Extensions.Options.Options.Create(Options), NullLogger<WebStreamHub<int, int>>.Instance)
        {
            Context = Context.Object,
        };

    private sealed class HttpContextFeature(HttpContext httpContext) : IHttpContextFeature
    {
        public HttpContext? HttpContext { get; set; } = httpContext;
    }
}
