using TabTabGo.Core.Data;

namespace TabTabGo.WebStream.MessageStorage.Services;

internal sealed class UserConnectionMaintenance(IUnitOfWork unitOfWork, IUserConnectionRepository connections)
    : IUserConnectionMaintenance
{
    public async Task PurgeConnectionsAsync(DateTimeOffset updatedBefore, CancellationToken cancellationToken = default)
    {
        connections.Delete(connection => connection.UpdatedDate < updatedBefore);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
