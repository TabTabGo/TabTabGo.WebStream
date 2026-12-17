using TabTabGo.WebStream.DependencyInjection;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.Pipeline;

/// <summary>Routes an event received from a client to every registered handler whose rule matches.</summary>
internal sealed class EventDispatcher(
    IServiceProvider serviceProvider,
    IReadOnlyList<HandlerRegistration> handlers,
    IReceiveEvent? receiveLogging = null) : IReceiveEvent
{
    public Task OnEventReceived(UserIdData userId, WebStreamMessage message) =>
        OnEventReceived(userId, message, CancellationToken.None);

    public Task OnEventReceived(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken)
    {
        // TODO: stub for the WS-01 / WS-07 tests; the implementation follows in the fix commit.
        _ = (serviceProvider, handlers, receiveLogging);
        return Task.CompletedTask;
    }
}
