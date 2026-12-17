using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.MessageStorage.Services
{
    public interface IUserConnectionRepository : TabTabGo.Core.Data.IGenericRepository<UserConnection, Guid>
    {
        List<UserConnection> GetByUserId(UserIdData userId);
        UserConnection? GetByConnectionId(string connectionId);
        Task<List<UserConnection>> GetByUserIdAsync(UserIdData userId, CancellationToken cancellationToken = default);
        Task<UserConnection?> GetByConnectionIdAsync(string connectionId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Finds the stored connections with these ids. Implementations should answer with one query; the default
        /// implementation asks one id after the other, so a repository written before this member keeps working.
        /// </summary>
        async Task<List<UserConnection>> GetByConnectionIdsAsync(IEnumerable<string> connectionIds, CancellationToken cancellationToken = default)
        {
            var found = new List<UserConnection>();
            foreach (var id in connectionIds)
            {
                var connection = await GetByConnectionIdAsync(id, cancellationToken);
                if (connection is not null)
                {
                    found.Add(connection);
                }
            }

            return found;
        }
    }
}
