using TabTabGo.Core.Data;

namespace TabTabGo.WebStream.MessageStorage.Services;

internal sealed class UserConnectionMaintenance(IUnitOfWork unitOfWork, IUserConnectionRepository connections)
    : IUserConnectionMaintenance
{
    public async Task<int> PurgeConnectionsAsync(DateTimeOffset updatedBefore, CancellationToken cancellationToken = default)
    {
        connections.Delete(connection => connection.UpdatedDate < updatedBefore);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return 0; // TODO: red stub, the set-based delete follows in the fix commit
    }
}
