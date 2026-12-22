using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.Services.UserConnectionsServices
{
    /// <summary>
    /// Combines several <see cref="IUserConnections"/> sources: connection ids and users are the distinct (ordinal) union
    /// across the sources, in registration order; the user of a connection is the first non-null answer.
    /// </summary>
    internal class UserConnections : IUserConnections
    {
        private readonly List<IUserConnections> _userConnections;

        public UserConnections(IEnumerable<IUserConnections> userConnections)
        {
            _userConnections = userConnections.ToList();
        }

        public List<string> GetUserConnectionIds(UserIdData userId)
        {
            return Distinct(_userConnections.SelectMany(source => source.GetUserConnectionIds(userId)));
        }

        public async Task<List<string>> GetUserConnectionIdsAsync(UserIdData userId, CancellationToken cancellationToken = default)
        {
            var ids = new List<string>();
            foreach (var source in _userConnections)
            {
                ids.AddRange(await source.GetUserConnectionIdsAsync(userId, cancellationToken));
            }

            return Distinct(ids);
        }

        public UserIdData? GetUserIdByConnectionId(string connectionId)
        {
            foreach (var source in _userConnections)
            {
                var user = source.GetUserIdByConnectionId(connectionId);
                if (user is not null)
                {
                    return user;
                }
            }

            return null;
        }

        public async Task<UserIdData?> GetUserIdByConnectionIdAsync(string connectionId, CancellationToken cancellationToken = default)
        {
            foreach (var source in _userConnections)
            {
                var user = await source.GetUserIdByConnectionIdAsync(connectionId, cancellationToken);
                if (user is not null)
                {
                    return user;
                }
            }

            return null;
        }

        public List<string> GetUsersConnections(IEnumerable<UserIdData> userIds)
        {
            var users = userIds.ToList();
            return Distinct(_userConnections.SelectMany(source => source.GetUsersConnections(users)));
        }

        public async Task<List<string>> GetUsersConnectionsAsync(IEnumerable<UserIdData> userIds, CancellationToken cancellationToken = default)
        {
            var users = userIds.ToList();
            var ids = new List<string>();
            foreach (var source in _userConnections)
            {
                ids.AddRange(await source.GetUsersConnectionsAsync(users, cancellationToken));
            }

            return Distinct(ids);
        }

        public List<UserIdData> GetUsersIdsByConnectionIds(IEnumerable<string> connectionIds)
        {
            var ids = connectionIds.ToList();
            return _userConnections.SelectMany(source => source.GetUsersIdsByConnectionIds(ids)).Distinct().ToList();
        }

        public async Task<List<UserIdData>> GetUsersIdsByConnectionIdsAsync(IEnumerable<string> connectionIds, CancellationToken cancellationToken = default)
        {
            var ids = connectionIds.ToList();
            var users = new List<UserIdData>();
            foreach (var source in _userConnections)
            {
                users.AddRange(await source.GetUsersIdsByConnectionIdsAsync(ids, cancellationToken));
            }

            return users.Distinct().ToList();
        }

        private static List<string> Distinct(IEnumerable<string> ids) => ids.Distinct(StringComparer.Ordinal).ToList();
    }
}
