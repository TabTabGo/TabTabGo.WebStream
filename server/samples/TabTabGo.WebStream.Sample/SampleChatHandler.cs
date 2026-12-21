using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.Sample;

/// <summary>Handles the client event <c>chat</c>: it answers the sender with a <c>chat.echo</c> push carrying the same data.</summary>
public sealed class SampleChatHandler(IPushEvent push) : IReceiveEvent
{
    public Task OnEventReceived(UserIdData userId, WebStreamMessage message) =>
        push.PushToUserAsync(userId, new WebStreamMessage("chat.echo", message.Data));
}
