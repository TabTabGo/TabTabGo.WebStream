using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.MessageStorage.Services
{
    /// <summary>
    /// The stored connections as an <see cref="IUserConnections"/> source. Lookups run one after the other (a scoped
    /// context runs one operation at a time); connection ids are resolved with one batch query.
    /// </summary>
    internal sealed class StorageUserConnections(IUserConnectionRepository userConnectionRepository) : IUserConnections
    {
        public List<string> GetUserConnectionIds(UserIdData userId)
        {
            return userConnectionRepository.GetByUserId(userId).Select(userConnection => userConnection.ConnectionId).ToList();
        }

        public async Task<List<string>> GetUserConnectionIdsAsync(UserIdData userId, CancellationToken cancellationToken = default)
        {
            return (await userConnectionRepository.GetByUserIdAsync(userId, cancellationToken)).Select(userConnection => userConnection.ConnectionId).ToList();
        }

        public UserIdData? GetUserIdByConnectionId(string connectionId)
        {
            var result = userConnectionRepository.GetByConnectionId(connectionId);
            return result == null ? null : UserIdData.From(result.UserId, result.TenantId);
        }

        public async Task<UserIdData?> GetUserIdByConnectionIdAsync(string connectionId, CancellationToken cancellationToken = default)
        {
            var result = await userConnectionRepository.GetByConnectionIdAsync(connectionId, cancellationToken);
            return result == null ? null : UserIdData.From(result.UserId, result.TenantId);
        }

        public List<string> GetUsersConnections(IEnumerable<UserIdData> userIds)
        {
            return userIds
                .SelectMany(userId => userConnectionRepository.GetByUserId(userId))
                .Select(userConnection => userConnection.ConnectionId)
                .ToList();
        }

        public async Task<List<string>> GetUsersConnectionsAsync(IEnumerable<UserIdData> userIds, CancellationToken cancellationToken = default)
        {
            var connectionIds = new List<string>();
            foreach (var userId in userIds)
            {
                var rows = await userConnectionRepository.GetByUserIdAsync(userId, cancellationToken);
                connectionIds.AddRange(rows.Select(c => c.ConnectionId));
            }

            return connectionIds;
        }

        public List<UserIdData> GetUsersIdsByConnectionIds(IEnumerable<string> connectionIds)
        {
            return connectionIds
               .Select(connectionId => userConnectionRepository.GetByConnectionId(connectionId))
               .OfType<UserConnection>()
               .Select(userConnection => UserIdData.From(userConnection.UserId, userConnection.TenantId))
               .ToList();
        }

        public async Task<List<UserIdData>> GetUsersIdsByConnectionIdsAsync(IEnumerable<string> connectionIds, CancellationToken cancellationToken = default)
        {
            var rows = await userConnectionRepository.GetByConnectionIdsAsync(connectionIds.Distinct(StringComparer.Ordinal).ToList(), cancellationToken);
            return rows.Select(uc => UserIdData.From(uc.UserId, uc.TenantId)).Distinct().ToList();
        }
    }
}
