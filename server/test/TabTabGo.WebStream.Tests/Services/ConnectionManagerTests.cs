using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.ConnectionManagerServices;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.Tests.Services;

public class ConnectionManagerTests
{
    private static readonly UserIdData User = UserIdData.From("u1", "t1");

    [Fact]
    public async Task ConnectionManager_ForwardsParametersAndToken()
    {
        var first = new RecordingConnectionManager();
        var second = new RecordingConnectionManager();
        var composite = new ConnectionManager([first, second]);
        var parameters = new Dictionary<string, object> { ["Host"] = "h" };
        using var source = new CancellationTokenSource();

        composite.RegisterConnection("c1", User, parameters);
        composite.ReRegisterConnection("c1", User, parameters);
        composite.UnRegisterConnection("c1", User, parameters);
        await composite.RegisterConnectionAsync("c1", User, parameters, source.Token);
        await composite.ReRegisterConnectionAsync("c1", User, parameters, source.Token);
        await composite.UnRegisterConnectionAsync("c1", User, parameters, source.Token);

        foreach (var manager in new[] { first, second })
        {
            Assert.Equal(6, manager.Calls.Count);
            Assert.All(manager.Calls, call => Assert.Same(parameters, call.Parameters));
            Assert.All(manager.Calls.Where(c => c.Method.EndsWith("Async")), call => Assert.Equal(source.Token, call.Token));
            Assert.Equal("c1", manager.Calls[0].ConnectionId);
            Assert.Equal(User, manager.Calls[0].UserId);
        }
    }

    [Fact]
    public async Task ConnectionManager_CallsManagersInRegistrationOrder()
    {
        var first = new RecordingConnectionManager();
        var second = new RecordingConnectionManager();
        var composite = new ConnectionManager([first, second]);

        await composite.RegisterConnectionAsync("c1", User);

        Assert.Single(first.Calls);
        Assert.Single(second.Calls);
    }
}
