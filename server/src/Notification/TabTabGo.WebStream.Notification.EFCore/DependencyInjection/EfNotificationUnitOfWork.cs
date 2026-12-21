using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TabTabGo.WebStream.Notification.Services;

namespace TabTabGo.WebStream.Notification.EFCore.DependencyInjection;

/// <summary>
/// Saves and runs transactions through the context the notification repositories write to. When the host has already opened
/// a transaction on the context, <see cref="BeginTransactionAsync"/> joins it: this class then only saves, and the host that
/// opened the transaction commits or rolls it back.
/// </summary>
internal sealed class EfNotificationUnitOfWork<TContext>(TContext context) : INotificationUnitOfWork
    where TContext : DbContext
{
    private IDbContextTransaction? _transaction;
    private bool _joined;

    public void SaveChanges() => context.SaveChanges();

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => context.SaveChangesAsync(cancellationToken);

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction is not null || _joined)
        {
            throw new InvalidOperationException("A notification transaction is already open.");
        }

        if (context.Database.CurrentTransaction is not null)
        {
            _joined = true;
            return;
        }

        _transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        if (_joined)
        {
            // the transaction belongs to the host: save into it and leave the end to its owner
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _joined = false;
            return;
        }

        var transaction = _transaction ?? throw new InvalidOperationException("No notification transaction is open.");
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        await transaction.DisposeAsync().ConfigureAwait(false);
        _transaction = null;
    }

    public async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        if (_joined)
        {
            _joined = false;
            return;
        }

        if (_transaction is null)
        {
            return;
        }

        await _transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
        await _transaction.DisposeAsync().ConfigureAwait(false);
        _transaction = null;
    }
}
