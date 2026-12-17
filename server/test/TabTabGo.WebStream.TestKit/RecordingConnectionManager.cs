using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.TestKit;

/// <summary>A connection manager that records the arguments of every call.</summary>
public class RecordingConnectionManager : IConnectionManager
{
    /// <summary>One recorded call.</summary>
    public sealed record Call(string Method, string ConnectionId, UserIdData UserId, IDictionary<string, object>? Parameters, CancellationToken Token);

    public List<Call> Calls { get; } = [];

    /// <summary>When set, every async call throws it after being recorded.</summary>
    public Exception? Failure { get; set; }

    public void RegisterConnection(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null) =>
        Calls.Add(new Call(nameof(RegisterConnection), connectionId, userId, parameters, default));

    public void UnRegisterConnection(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null) =>
        Calls.Add(new Call(nameof(UnRegisterConnection), connectionId, userId, parameters, default));

    public void ReRegisterConnection(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null) =>
        Calls.Add(new Call(nameof(ReRegisterConnection), connectionId, userId, parameters, default));

    public Task RegisterConnectionAsync(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null, CancellationToken cancellationToken = default)
    {
        Calls.Add(new Call(nameof(RegisterConnectionAsync), connectionId, userId, parameters, cancellationToken));
        return Task.CompletedTask;
    }

    public Task UnRegisterConnectionAsync(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null, CancellationToken cancellationToken = default)
    {
        Calls.Add(new Call(nameof(UnRegisterConnectionAsync), connectionId, userId, parameters, cancellationToken));
        return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
    }

    public Task ReRegisterConnectionAsync(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null, CancellationToken cancellationToken = default)
    {
        Calls.Add(new Call(nameof(ReRegisterConnectionAsync), connectionId, userId, parameters, cancellationToken));
        return Task.CompletedTask;
    }
}
