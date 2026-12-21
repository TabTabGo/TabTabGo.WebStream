using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.MessageStorage.Services
{
    /// <summary>
    /// Reads and writes the stored connections of users.
    /// </summary>
    public interface IUserConnectionRepository : TabTabGo.Core.Data.IGenericRepository<UserConnection, Guid>
    {
        /// <summary>
        /// Gets the rows of the user.
        /// </summary>
        List<UserConnection> GetByUserId(UserIdData userId);
        /// <summary>
        /// Gets the stored connection with the given connection id, or <c>null</c>.
        /// </summary>
        UserConnection? GetByConnectionId(string connectionId);
        /// <summary>
        /// Gets the rows of the user.
        /// </summary>
        Task<List<UserConnection>> GetByUserIdAsync(UserIdData userId, CancellationToken cancellationToken = default);
        /// <summary>
        /// Gets the stored connection with the given connection id, or <c>null</c>.
        /// </summary>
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

        /// <summary>
        /// Deletes the connections of this user with this connection id. Implementations should delete in the database; the
        /// default implementation marks the rows deleted and the caller saves.
        /// </summary>
        Task DeleteByConnectionIdAsync(string connectionId, UserIdData userId, CancellationToken cancellationToken = default)
        {
            Delete(c => c.ConnectionId == connectionId && c.UserId == userId.UserId && c.TenantId == userId.TenantId);
            return Task.CompletedTask;
        }

        /// <summary>
        /// Deletes every connection whose last update is older than <paramref name="updatedBefore"/>, including disabled rows,
        /// and returns how many were deleted. The default implementation marks the rows deleted for the caller's save and
        /// cannot count them (it returns 0).
        /// </summary>
        Task<int> DeleteUpdatedBeforeAsync(DateTimeOffset updatedBefore, CancellationToken cancellationToken = default)
        {
            Delete(c => c.UpdatedDate < updatedBefore);
            return Task.FromResult(0);
        }
    }
}
