using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using TabTabGo.Core.Models;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Module;
using TabTabGo.WebStream.Notification.Repository;

namespace TabTabGo.WebStream.Notification.EFCore.Repositories
{
#pragma warning disable CS8613, CS8766 // justified: TabTabGo.Core 8.0.1 GenericReadRepository annotates the FirstOrDefault* results as nullable while IGenericReadRepository does not (Core annotation mismatch; fixed on the Core 10 line)
    class EfNotificationRepository(DbContext context) : TabTabGo.Data.EF.Repositories.GenericRepository<NotificationMessage, Guid>(context), INotificationRepository
    {
      
        public Task<PageList<NotificationMessage>> GetPageListAsync(List<Expression<Func<NotificationMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber, CancellationToken cancellationToken = default)
        {
            IQueryable<NotificationMessage> query = _dbContext.Set<NotificationMessage>().AppleyCriteria(criteria);
            return new PagingListBuilder<NotificationMessage>(query, pageNumber, pageSize, orderBy, isDesc).BuildWithFullCountAsync(cancellationToken);
        }

       
        public PageList<NotificationMessage> GetPageList(List<Expression<Func<NotificationMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber)
        {
            IQueryable<NotificationMessage> query = _dbContext.Set<NotificationMessage>().AppleyCriteria(criteria);
            return new PagingListBuilder<NotificationMessage>(query, pageNumber, pageSize, orderBy, isDesc).BuildWithFullCount();
        }

        public List<NotificationMessage> GetByUserId(UserIdData userId)
        {
            return _dbContext.Set<NotificationUser>().Where(s => s.UserId.Equals(userId.UserId) && s.TenantId == userId.TenantId).Select(s => s.NotificationMessage).ToList();

        }

        public Task<List<NotificationMessage>> GetByUserIdAsync(UserIdData userId, CancellationToken cancellationToken = default)
        {
            return _dbContext.Set<NotificationUser>().Where(s => s.UserId.Equals(userId.UserId) && s.TenantId == userId.TenantId).Select(s => s.NotificationMessage).ToListAsync(cancellationToken);
        }
    }
#pragma warning restore CS8613, CS8766
} 