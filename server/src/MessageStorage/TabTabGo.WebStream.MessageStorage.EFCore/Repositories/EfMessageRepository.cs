using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using TabTabGo.Core.Models;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.MessageStorage.Repository;
using TabTabGo.WebStream.MessageStorage;
using TabTabGo.WebStream.Model;
namespace TabTabGo.WebStream.MessageStorage.EFCore.Repositories
{
#pragma warning disable CS8613, CS8766 // justified: TabTabGo.Core 8.0.1 GenericReadRepository annotates the FirstOrDefault* results as nullable while IGenericReadRepository does not (Core annotation mismatch; fixed on the Core 10 line)
    class EfMessageRepository(DbContext context) : TabTabGo.Data.EF.Repositories.GenericRepository<WebStreamStorageMessage, Guid>(context), IMessageRepository
    { 
        public Task<PageList<WebStreamStorageMessage>> GetPageListAsync(List<Expression<Func<WebStreamStorageMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber, CancellationToken cancellationToken = default)
        {
            IQueryable<WebStreamStorageMessage> query = _dbContext.Set<WebStreamStorageMessage>().ApplyCriteria(criteria);
            return new PageingListBuilder<WebStreamStorageMessage>(query, pageNumber, pageSize, orderBy, isDesc).BuildWithFullCountAsync(cancellationToken);
        } 
        public PageList<WebStreamStorageMessage> GetPageList(List<Expression<Func<WebStreamStorageMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber)
        {
            IQueryable<WebStreamStorageMessage> query = _dbContext.Set<WebStreamStorageMessage>().ApplyCriteria(criteria);
            return new PageingListBuilder<WebStreamStorageMessage>(query, pageNumber, pageSize, orderBy, isDesc).BuildWithFullCount();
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