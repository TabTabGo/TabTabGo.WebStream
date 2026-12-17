using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Linq.Expressions;
using TabTabGo.Core;
using TabTabGo.Core.Models;
using TabTabGo.Core.Services;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.MessageStorage.Services;
using TabTabGo.WebStream.Model;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory.Database;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Repositories
{
#pragma warning disable CS8613, CS8766 // justified: TabTabGo.Core 8.0.1 GenericReadRepository annotates the FirstOrDefault* results as nullable while IGenericReadRepository does not (Core annotation mismatch; fixed on the Core 10 line)
    class EfUserConnectionRepository(DbContext context) : TabTabGo.Data.EF.Repositories.GenericRepository<UserConnection, Guid>(context), IUserConnectionRepository
    {
        public UserConnection? GetByConnectionId(string connectionId)
        {
            return _dbContext.Set<UserConnection>().Where(s => s.ConnectionId.Equals(connectionId)).FirstOrDefault();
        }

        public Task<UserConnection?> GetByConnectionIdAsync(string connectionId, CancellationToken cancellationToken = default)
        {
            return _dbContext.Set<UserConnection>().Where(s => s.ConnectionId.Equals(connectionId)).FirstOrDefaultAsync(cancellationToken);
        }

        /// <summary>One query for all the ids; an unknown id has no row.</summary>
        public Task<List<UserConnection>> GetByConnectionIdsAsync(IEnumerable<string> connectionIds, CancellationToken cancellationToken = default)
        {
            var ids = connectionIds.Distinct().ToList();
            return ids.Count == 0
                ? Task.FromResult(new List<UserConnection>())
                : _dbContext.Set<UserConnection>().Where(s => ids.Contains(s.ConnectionId)).ToListAsync(cancellationToken);
        }

        /// <summary>Deletes in the database, in one statement.</summary>
        public Task DeleteByConnectionIdAsync(string connectionId, UserIdData userId, CancellationToken cancellationToken = default) =>
            _dbContext.Set<UserConnection>()
                .Where(c => c.ConnectionId == connectionId && c.UserId == userId.UserId && c.TenantId == userId.TenantId)
                .ExecuteDeleteAsync(cancellationToken);

        /// <summary>Deletes in the database, in one statement, including disabled rows; returns the count.</summary>
        public Task<int> DeleteUpdatedBeforeAsync(DateTimeOffset updatedBefore, CancellationToken cancellationToken = default) =>
            _dbContext.Set<UserConnection>()
                .IgnoreQueryFilters()
                .Where(c => c.UpdatedDate < updatedBefore)
                .ExecuteDeleteAsync(cancellationToken);

        public List<UserConnection> GetByUserId(UserIdData userId)
        {
            return _dbContext.Set<UserConnection>().Where(s => s.UserId.Equals(userId.UserId) && s.TenantId.Equals(userId.TenantId)).ToList();
        }

        public Task<List<UserConnection>> GetByUserIdAsync(UserIdData userId, CancellationToken cancellationToken = default)
        {
            return _dbContext.Set<UserConnection>().Where(s => s.UserId.Equals(userId.UserId) && s.TenantId.Equals(userId.TenantId)).ToListAsync(cancellationToken);
        }
    }
#pragma warning restore CS8613, CS8766
}
