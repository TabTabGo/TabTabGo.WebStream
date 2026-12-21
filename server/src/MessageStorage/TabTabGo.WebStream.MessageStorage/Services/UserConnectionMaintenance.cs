namespace TabTabGo.WebStream.MessageStorage.Services;

internal sealed class UserConnectionMaintenance(IMessageStorageUnitOfWork unitOfWork, IUserConnectionRepository connections)
    : IUserConnectionMaintenance
{
    public async Task<int> PurgeConnectionsAsync(DateTimeOffset updatedBefore, CancellationToken cancellationToken = default)
    {
        var deleted = await connections.DeleteUpdatedBeforeAsync(updatedBefore, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken); // a repository that only marks rows deleted needs the save
        return deleted;
    }
}
