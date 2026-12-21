using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.TestKit;

/// <summary>
/// A push port that records its calls, optionally into a journal shared with other fakes so the order across them can be asserted.
/// </summary>
public class RecordingPushEvent(string name = "push", List<string>? journal = null) : ILocalPushEvent
{
    /// <summary>Every call as <c>name:Method:EventName</c>, in call order.</summary>
    public List<string> Calls { get; } = [];

    /// <summary>The cancellation token of the last call.</summary>
    public CancellationToken LastToken { get; private set; }

    /// <summary>When set, every call throws it after being recorded.</summary>
    public Exception? Failure { get; set; }

    public Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Record(nameof(PushAsync), message, cancellationToken);

    public Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Record(nameof(PushAsync), message, cancellationToken);

    public Task PushToUserAsync(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Record(nameof(PushToUserAsync), message, cancellationToken);

    public Task PushToUserAsync(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        Record(nameof(PushToUserAsync), message, cancellationToken);

    private Task Record(string method, WebStreamMessage message, CancellationToken cancellationToken)
    {
        var entry = $"{name}:{method}:{message.EventName}";
        Calls.Add(entry);
        journal?.Add(entry);
        LastToken = cancellationToken;
        return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
    }
}
