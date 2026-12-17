using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.Services.PushEventsServices
{
    /// <summary>
    /// Logs every push at Debug level with the event name and the number of targets. The payload is logged only when
    /// <paramref name="logPayloads"/> is set, because it can hold personal data.
    /// </summary>
    internal class LogPushEvents(ILogger logger, bool logPayloads = false) : IPushEvent
    {
        public Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default)
        {
            Log(message, Count(connectionIds), "connection");
            return Task.CompletedTask;
        }

        public Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default)
        {
            Log(message, 1, "connection");
            return Task.CompletedTask;
        }

        public Task PushToUserAsync(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken = default)
        {
            Log(message, Count(userIds), "user");
            return Task.CompletedTask;
        }

        public Task PushToUserAsync(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken = default)
        {
            Log(message, 1, "user");
            return Task.CompletedTask;
        }

        private static int Count<T>(IEnumerable<T> targets) =>
            targets.TryGetNonEnumeratedCount(out var count) ? count : targets.Count();

        private void Log(WebStreamMessage message, int targetCount, string targetKind)
        {
            if (!logger.IsEnabled(LogLevel.Debug))
            {
                return;
            }

            if (logPayloads)
            {
                logger.LogDebug(
                    "pushing event {EventName} to {TargetCount} {TargetKind}(s) with payload {Payload}",
                    message.EventName, targetCount, targetKind, message.Data);
            }
            else
            {
                logger.LogDebug(
                    "pushing event {EventName} to {TargetCount} {TargetKind}(s)",
                    message.EventName, targetCount, targetKind);
            }
        }
    }
}
