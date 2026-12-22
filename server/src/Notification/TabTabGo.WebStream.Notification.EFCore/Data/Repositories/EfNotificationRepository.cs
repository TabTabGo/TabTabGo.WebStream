using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using TabTabGo.Core.Models;
using TabTabGo.WebStream.EFCore.Shared;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Module;
using TabTabGo.WebStream.Notification.Repository;

namespace TabTabGo.WebStream.Notification.EFCore.Repositories
{
    class EfNotificationRepository(DbContext context) : TabTabGo.Data.EF.Repositories.GenericRepository<NotificationMessage, Guid>(context), INotificationRepository
    {
      
        public Task<PageList<NotificationMessage>> GetPageListAsync(List<Expression<Func<NotificationMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber, CancellationToken cancellationToken = default)
        {
            return Pager.PageAsync(_dbContext.Set<NotificationMessage>(), criteria, orderBy, isDesc, pageSize, pageNumber, cancellationToken);
        }

       
        public PageList<NotificationMessage> GetPageList(List<Expression<Func<NotificationMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber)
        {
            return Pager.Page(_dbContext.Set<NotificationMessage>(), criteria, orderBy, isDesc, pageSize, pageNumber);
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
} 