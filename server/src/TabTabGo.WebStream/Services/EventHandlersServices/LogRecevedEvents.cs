using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.Services.EventHandlersServices
{
    /// <summary>
    /// Logs every event received from a client at Debug level with the event name and the sender. The payload is logged
    /// only when <paramref name="logPayloads"/> is set, because it can hold personal data.
    /// </summary>
    internal class LogRecevedEvents(ILogger logger, bool logPayloads = false) : IReceiveEvent
    {
        public Task OnEventReceived(UserIdData userId, WebStreamMessage message)
        {
            if (!logger.IsEnabled(LogLevel.Debug))
            {
                return Task.CompletedTask;
            }

            if (logPayloads)
            {
                logger.LogDebug("received event {EventName} from user {UserId} of tenant {TenantId} with payload {Payload}",
                    message.EventName, userId.UserId, userId.TenantId, message.Data);
            }
            else
            {
                logger.LogDebug("received event {EventName} from user {UserId} of tenant {TenantId}",
                    message.EventName, userId.UserId, userId.TenantId);
            }

            return Task.CompletedTask;
        }
    }
}
