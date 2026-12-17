
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using TabTabGo.Core.Models;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.MessageStorage.Repository;
using TabTabGo.WebStream.MessageStorage.EFCore.Internal;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Repositories
{
#pragma warning disable CS8613, CS8766 // justified: TabTabGo.Core 8.0.1 GenericReadRepository annotates the FirstOrDefault* results as nullable while IGenericReadRepository does not (Core annotation mismatch; fixed on the Core 10 line)
    class EfUserWebStreamStorageMessageRepository(DbContext context) : TabTabGo.Data.EF.Repositories.GenericRepository<UserWebStreamStorageMessage, Guid>(context), IUserStreamStorageMessageRepository
    { 
        public Task<PageList<UserWebStreamStorageMessage>> GetPageListAsync(List<Expression<Func<UserWebStreamStorageMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber, CancellationToken cancellationToken = default)
        {
            return Pager.PageAsync(_dbContext.Set<UserWebStreamStorageMessage>(), criteria, orderBy, isDesc, pageSize, pageNumber, cancellationToken);
        }

        public PageList<UserWebStreamStorageMessage> GetPageList(List<Expression<Func<UserWebStreamStorageMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber)
        {
            return Pager.Page(_dbContext.Set<UserWebStreamStorageMessage>(), criteria, orderBy, isDesc, pageSize, pageNumber);
        } 
        /// <summary>One query: the rows of the message for these user ids, then the tenant is matched in memory.</summary>
        public async Task<List<UserWebStreamStorageMessage>> GetByMessageAndUsersAsync(Guid messageId, IEnumerable<UserIdData> users, CancellationToken cancellationToken = default)
        {
            var wanted = users.ToHashSet();
            var userIds = wanted.Select(u => u.UserId).Distinct().ToList();
            if (userIds.Count == 0)
            {
                return [];
            }

            var rows = await _dbContext.Set<UserWebStreamStorageMessage>()
                .Where(r => r.MessageId == messageId && userIds.Contains(r.UserId))
                .ToListAsync(cancellationToken);
            return rows.Where(r => wanted.Contains(UserIdData.From(r.UserId, r.TenantId))).ToList();
        }

        public List<UserWebStreamStorageMessage> GetByUserId(UserIdData userId)
        {
            return _dbContext.Set<UserWebStreamStorageMessage>().Where(s => s.UserId.Equals(userId.UserId) && s.TenantId.Equals(userId.TenantId)).ToList();
        } 
        public UserWebStreamStorageMessage? GetByUserIdAndNotificationId(UserIdData userId, Guid messageId)
        {
            return _dbContext.Set<UserWebStreamStorageMessage>().Where(s => s.MessageId.Equals(messageId) && s.UserId.Equals(userId.UserId) && s.TenantId.Equals(userId.TenantId)).FirstOrDefault();
        } 
        public Task<UserWebStreamStorageMessage?> GetByUserIdAndNotificationIdAsync(UserIdData userId, Guid messageId, CancellationToken cancellationToken = default)
        {
            return _dbContext.Set<UserWebStreamStorageMessage>().Where(s => s.MessageId.Equals(messageId) && s.UserId.Equals(userId.UserId) && s.TenantId.Equals(userId.TenantId)).FirstOrDefaultAsync(cancellationToken);
        } 
        public Task<List<UserWebStreamStorageMessage>> GetByUserIdAsync(UserIdData userId, CancellationToken cancellationToken = default)
        {
            return _dbContext.Set<UserWebStreamStorageMessage>().Where(s => s.UserId.Equals(userId.UserId) && s.TenantId.Equals(userId.TenantId)).ToListAsync(cancellationToken);
        }
    }
#pragma warning restore CS8613, CS8766
}