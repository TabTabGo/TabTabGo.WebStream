using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.MessageStorage.Services
{
    /// <summary>
    /// Stores the connections of the users: a row on register, a fresh <c>UpdatedDate</c> and the reconnect time on
    /// re-register (so a live connection is never older than a purge cut-off), a delete on unregister.
    /// </summary>
    internal sealed class StorageConnectionManager(
        IMessageStorageUnitOfWork unitOfWork,
        IUserConnectionRepository userConnectionRepository,
        TimeProvider timeProvider) : IConnectionManager
    {
        public void RegisterConnection(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null)
        {
            userConnectionRepository.Insert(NewRow(connectionId, userId, parameters));
            unitOfWork.SaveChanges();
        }

        public async Task RegisterConnectionAsync(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null, CancellationToken cancellationToken = default)
        {
            await userConnectionRepository.InsertAsync(NewRow(connectionId, userId, parameters), cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        public void UnRegisterConnection(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null)
        {
            userConnectionRepository.Delete(filter: Row(connectionId, userId));
            unitOfWork.SaveChanges();
        }

        public async Task UnRegisterConnectionAsync(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null, CancellationToken cancellationToken = default)
        {
            await userConnectionRepository.DeleteByConnectionIdAsync(connectionId, userId, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        public void ReRegisterConnection(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null)
        {
            var userConnection = userConnectionRepository.FirstOrDefault(filter: Row(connectionId, userId));
            if (userConnection != null)
            {
                Stamp(userConnection, userId);
                userConnectionRepository.Update(userConnection);
                unitOfWork.SaveChanges();
            }
        }

        public async Task ReRegisterConnectionAsync(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null, CancellationToken cancellationToken = default)
        {
            var userConnection = await userConnectionRepository.FirstOrDefaultAsync(filter: Row(connectionId, userId), cancellationToken: cancellationToken);
            if (userConnection != null)
            {
                Stamp(userConnection, userId);
                await userConnectionRepository.UpdateAsync(userConnection, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
        }

        private void Stamp(UserConnection userConnection, UserIdData userId)
        {
            var now = timeProvider.GetUtcNow();
            userConnection.ReConnectedDate = now;
            userConnection.UpdatedDate = now;
            userConnection.UpdatedBy = userId.UserId;
        }

        private UserConnection NewRow(string connectionId, UserIdData userId, IDictionary<string, object>? parameters) =>
            new()
            {
                ConnectionId = connectionId,
                UserId = userId.UserId,
                TenantId = userId.TenantId,
                ExtraProperties = (IDictionary<string, object?>?)parameters ?? new Dictionary<string, object?>(), // the column is NOT NULL; the cast only re-annotates
                UpdatedBy = userId.UserId,
                CreatedBy = userId.UserId,
                UpdatedDate = timeProvider.GetUtcNow(),
            };

        private static System.Linq.Expressions.Expression<Func<UserConnection, bool>> Row(string connectionId, UserIdData userId) =>
            userConn => userConn.ConnectionId == connectionId && userConn.UserId == userId.UserId && userConn.TenantId == userId.TenantId;
    }
}
