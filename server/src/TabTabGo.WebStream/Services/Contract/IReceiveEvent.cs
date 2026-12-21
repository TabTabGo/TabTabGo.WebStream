using System.Threading;
using System.Threading.Tasks;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.Services.Contract
{
    /// <summary>
    /// Library client have to use this Interface to handel Event Received from StreamClients
    /// </summary>
    public interface IReceiveEvent
    {
        /// <summary>
        /// Handles an event received from a client.
        /// </summary>
        Task OnEventReceived(UserIdData userId, WebStreamMessage message);

        /// <summary>
        /// Handles an event received from a client and observes the cancellation token of the inbound invocation.
        /// The default implementation delegates to <see cref="OnEventReceived(UserIdData, WebStreamMessage)"/>, so
        /// implementations written before the token existed keep working; override it to use the token.
        /// </summary>
        Task OnEventReceived(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken)
            => OnEventReceived(userId, message);
    }
}
