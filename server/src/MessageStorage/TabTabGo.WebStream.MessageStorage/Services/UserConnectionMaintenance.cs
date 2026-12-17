using TabTabGo.Core.Data;

namespace TabTabGo.WebStream.MessageStorage.Services;

internal sealed class UserConnectionMaintenance(IUnitOfWork unitOfWork, IUserConnectionRepository connections)
    : IUserConnectionMaintenance
{
    public Task PurgeConnectionsAsync(DateTimeOffset updatedBefore, CancellationToken cancellationToken = default)
    {
        // TODO: stub for the WS-46 test; the implementation follows in the fix commit.
        _ = (unitOfWork, connections, updatedBefore);
        throw new NotImplementedException();
    }
}
