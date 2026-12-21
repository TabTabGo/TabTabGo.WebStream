using Microsoft.EntityFrameworkCore;
using TabTabGo.WebStream.MessageStorage.Services;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Internal;

/// <summary>Saves through the context the storage repositories write to.</summary>
internal sealed class EfMessageStorageUnitOfWork<TContext>(TContext context) : IMessageStorageUnitOfWork
    where TContext : DbContext
{
    public void SaveChanges() => context.SaveChanges();

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => context.SaveChangesAsync(cancellationToken);
}
