namespace TabTabGo.WebStream.MessageStorage.Services;

/// <summary>
/// The save boundary of message storage. Storage writes through its own store (for EF Core, the context given to
/// <c>UseEntityFrameworkCore&lt;TContext&gt;()</c>), so it saves through that same store, whatever unit of work the host uses.
/// </summary>
public interface IMessageStorageUnitOfWork
{
    /// <summary>Saves the pending storage changes.</summary>
    void SaveChanges();

    /// <summary>Saves the pending storage changes.</summary>
    /// <param name="cancellationToken">Cancellation.</param>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
