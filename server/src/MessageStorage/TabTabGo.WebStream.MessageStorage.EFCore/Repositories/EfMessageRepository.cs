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
    class EfMessageRepository(DbContext context) : TabTabGo.Data.EF.Repositories.GenericRepository<WebStreamStorageMessage, Guid>(context), IMessageRepository
    { 
        public Task<PageList<WebStreamStorageMessage>> GetPageListAsync(List<Expression<Func<WebStreamStorageMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber, CancellationToken cancellationToken = default)
        {
            return Pager.PageAsync(_dbContext.Set<WebStreamStorageMessage>(), criteria, orderBy, isDesc, pageSize, pageNumber, cancellationToken);
        } 
        public PageList<WebStreamStorageMessage> GetPageList(List<Expression<Func<WebStreamStorageMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber)
        {
            return Pager.Page(_dbContext.Set<WebStreamStorageMessage>(), criteria, orderBy, isDesc, pageSize, pageNumber);
        } 
        /// <summary>
        /// Inserts the message unless its id exists, and saves. Two pushes of one message racing each other both pass the
        /// existence check; the loser's insert fails on the key and is ignored when the row is there afterwards.
        /// </summary>
        public async Task InsertIfMissingAsync(WebStreamStorageMessage message, CancellationToken cancellationToken = default)
        {
            var messages = _dbContext.Set<WebStreamStorageMessage>();
            if (await messages.AnyAsync(m => m.Id == message.Id, cancellationToken).ConfigureAwait(false))
            {
                return;
            }

            messages.Add(message);
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateException)
            {
                _dbContext.Entry(message).State = EntityState.Detached;
                if (!await messages.AnyAsync(m => m.Id == message.Id, cancellationToken).ConfigureAwait(false))
                {
                    throw;
                }
            }
        }

        public List<WebStreamStorageMessage> GetByUserId(UserIdData userId)
        {
            return _dbContext.Set<UserWebStreamStorageMessage>().Where(s => s.UserId.Equals(userId.UserId) && s.TenantId.Equals(userId.TenantId)).Select(s => s.Message).ToList(); 
        } 
        public Task<List<WebStreamStorageMessage>> GetByUserIdAsync(UserIdData userId, CancellationToken cancellationToken = default)
        {
            return _dbContext.Set<UserWebStreamStorageMessage>().Where(s => s.UserId.Equals(userId.UserId) && s.TenantId.Equals(userId.TenantId)).Select(s => s.Message).ToListAsync(cancellationToken);
        }
    }
#pragma warning restore CS8613, CS8766
} 