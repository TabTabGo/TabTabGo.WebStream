using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.TestKit;

/// <summary>An <see cref="IUserConnections"/> source over a fixed list of (connection id, user) pairs.</summary>
public class InMemoryUserConnections(params (string ConnectionId, UserIdData User)[] connections) : IUserConnections
{
    public List<string> GetUserConnectionIds(UserIdData userId) =>
        connections.Where(c => c.User.Equals(userId)).Select(c => c.ConnectionId).ToList();

    public UserIdData? GetUserIdByConnectionId(string connectionId) =>
        connections.Where(c => c.ConnectionId == connectionId).Select(c => c.User).FirstOrDefault();

    public Task<List<string>> GetUserConnectionIdsAsync(UserIdData userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(GetUserConnectionIds(userId));

    public Task<UserIdData?> GetUserIdByConnectionIdAsync(string connectionId, CancellationToken cancellationToken = default) =>
        Task.FromResult(GetUserIdByConnectionId(connectionId));

    public List<UserIdData> GetUsersIdsByConnectionIds(IEnumerable<string> connectionIds) =>
        connectionIds.Select(GetUserIdByConnectionId).OfType<UserIdData>().ToList();

    public Task<List<UserIdData>> GetUsersIdsByConnectionIdsAsync(IEnumerable<string> connectionIds, CancellationToken cancellationToken = default) =>
        Task.FromResult(GetUsersIdsByConnectionIds(connectionIds));

    public List<string> GetUsersConnections(IEnumerable<UserIdData> userIds) =>
        userIds.SelectMany(GetUserConnectionIds).ToList();

    public Task<List<string>> GetUsersConnectionsAsync(IEnumerable<UserIdData> userIds, CancellationToken cancellationToken = default) =>
        Task.FromResult(GetUsersConnections(userIds));
}
