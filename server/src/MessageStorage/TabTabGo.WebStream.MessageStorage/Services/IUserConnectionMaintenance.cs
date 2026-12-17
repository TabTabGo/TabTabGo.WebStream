namespace TabTabGo.WebStream.MessageStorage.Services;

/// <summary>
/// Housekeeping of the stored connections. Rows of connections that never disconnected cleanly (a crash, a scale-in)
/// stay until they are purged; the host schedules the purge.
/// </summary>
public interface IUserConnectionMaintenance
{
    /// <summary>Deletes every stored connection whose last update is older than <paramref name="updatedBefore"/>.</summary>
    /// <param name="updatedBefore">The cut-off; rows updated at or after it are kept.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    Task PurgeConnectionsAsync(DateTimeOffset updatedBefore, CancellationToken cancellationToken = default);
}
