using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.Services.EventHandlersServices;

namespace TabTabGo.WebStream.Tests.Services;

public class ReceiveEventTests
{
    [Fact]
    public async Task IReceiveEvent_DefaultOverload_Delegates()
    {
        var legacy = new LegacyHandler();
        IReceiveEvent handler = legacy;
        var message = new WebStreamMessage("chat", "hi");

        await handler.OnEventReceived(UserIdData.From("u1", "t1"), message, CancellationToken.None);

        Assert.Same(message, legacy.Received);
    }

    [Fact]
    public async Task NullReceiveEvent_CompletesBothOverloads()
    {
        IReceiveEvent handler = new NullReceiveEvent();
        var message = new WebStreamMessage("chat", null);

        await handler.OnEventReceived(UserIdData.From("u1", "t1"), message);
        await handler.OnEventReceived(UserIdData.From("u1", "t1"), message, CancellationToken.None);
    }

    /// <summary>Implements only the member that existed before the token overload.</summary>
    private sealed class LegacyHandler : IReceiveEvent
    {
        public WebStreamMessage? Received { get; private set; }

        public Task OnEventReceived(UserIdData userId, WebStreamMessage message)
        {
            Received = message;
            return Task.CompletedTask;
        }
    }
}
