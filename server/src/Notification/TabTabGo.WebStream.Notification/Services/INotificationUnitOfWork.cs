namespace TabTabGo.WebStream.Notification.Services;

/// <summary>
/// The save and transaction boundary of the notification inbox. The inbox writes through its own store (for EF Core, the
/// context given to <c>UseEntityFrameworkCore&lt;TContext&gt;()</c>), so it saves and runs transactions through that same
/// store, whatever unit of work the host uses.
/// </summary>
public interface INotificationUnitOfWork
{
    /// <summary>Saves the pending changes.</summary>
    void SaveChanges();

    /// <summary>Saves the pending changes.</summary>
    /// <param name="cancellationToken">Cancellation.</param>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Starts a transaction; the changes saved until <see cref="CommitAsync"/> are atomic.</summary>
    /// <param name="cancellationToken">Cancellation.</param>
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>Commits the transaction started by <see cref="BeginTransactionAsync"/>.</summary>
    /// <param name="cancellationToken">Cancellation.</param>
    Task CommitAsync(CancellationToken cancellationToken = default);

    /// <summary>Rolls the transaction back; does nothing when none is open.</summary>
    /// <param name="cancellationToken">Cancellation.</param>
    Task RollbackAsync(CancellationToken cancellationToken = default);
}
