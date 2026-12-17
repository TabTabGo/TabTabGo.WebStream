using TabTabGo.Core.Data;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.MessageStorage.Services
{
    /// <summary>Stores the connections of the users: a row on register, the reconnect time on re-register, a delete on unregister.</summary>
    internal sealed class StorageConnectionManager(
        IUnitOfWork unitOfWork,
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
            userConnectionRepository.Delete(filter: Row(connectionId, userId));
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        public void ReRegisterConnection(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null)
        {
            var userConnection = userConnectionRepository.FirstOrDefault(filter: Row(connectionId, userId));
            if (userConnection != null)
            {
                userConnection.ReConnectedDate = timeProvider.GetUtcNow();
                userConnectionRepository.Update(userConnection);
                unitOfWork.SaveChanges();
            }
        }

        public async Task ReRegisterConnectionAsync(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null, CancellationToken cancellationToken = default)
        {
            var userConnection = await userConnectionRepository.FirstOrDefaultAsync(filter: Row(connectionId, userId), cancellationToken: cancellationToken);
            if (userConnection != null)
            {
                userConnection.ReConnectedDate = timeProvider.GetUtcNow();
                await userConnectionRepository.UpdateAsync(userConnection, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
        }

        private UserConnection NewRow(string connectionId, UserIdData userId, IDictionary<string, object>? parameters) =>
            new()
            {
                ConnectionId = connectionId,
                UserId = userId.UserId,
                TenantId = userId.TenantId,
                ExtraProperties = parameters!, // justified: IEntity.ExtraProperties is non-null on Core 8.0.1, the column is nullable
                UpdatedBy = userId.UserId,
                CreatedBy = userId.UserId,
                UpdatedDate = timeProvider.GetUtcNow(),
            };

        private static System.Linq.Expressions.Expression<Func<UserConnection, bool>> Row(string connectionId, UserIdData userId) =>
            userConn => userConn.ConnectionId == connectionId && userConn.UserId == userId.UserId && userConn.TenantId == userId.TenantId;
    }
}
