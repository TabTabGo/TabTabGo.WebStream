using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using System.Threading;
using TabTabGo.Core.Models;
using TabTabGo.Core.Services;
using TabTabGo.WebStream.EFCore.Shared;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Entities.Enums;
using TabTabGo.WebStream.Notification.Module;
using TabTabGo.WebStream.Notification.Repository;

namespace TabTabGo.WebStream.Notification.EFCore.Repositories
{
#pragma warning disable CS8613, CS8766 // justified: TabTabGo.Core 8.0.1 GenericReadRepository annotates the FirstOrDefault* results as nullable while IGenericReadRepository does not (Core annotation mismatch; fixed on the Core 10 line)
    class EfNotificationUserRepository(DbContext context) : TabTabGo.Data.EF.Repositories.GenericRepository<NotificationUser, Guid>(context), INotificationUserRepository
    { 
        public Task<PageList<NotificationUser>> GetPageListAsync(List<Expression<Func<NotificationUser, bool>>> criteria, string? orderBy, bool isDesc, int pageSize, int pageNumber, CancellationToken cancellationToken = default)
        {
            return Pager.PageAsync(_dbContext.Set<NotificationUser>().Include(s => s.NotificationMessage), criteria, orderBy, isDesc, pageSize, pageNumber, cancellationToken);
        }

        public PageList<NotificationUser> GetPageList(List<Expression<Func<NotificationUser, bool>>> criteria, string? orderBy, bool isDesc, int pageSize, int pageNumber)
        {
            return Pager.Page(_dbContext.Set<NotificationUser>().Include(s => s.NotificationMessage), criteria, orderBy, isDesc, pageSize, pageNumber);
        }

        public void UpdateAllUnreadNotifications(UserIdData userId, NotificationUserStatus read, DateTime utcNow)
        {
            _dbContext.Set<NotificationUser>().Where(x => x.UserId == userId.UserId && x.TenantId==userId.TenantId && x.Status == NotificationUserStatus.Unread)
                .ExecuteUpdate(calls =>
                     calls
                         .SetProperty(n => n.Status, read)
                         .SetProperty(n => n.UpdatedDate, utcNow)
                         .SetProperty(n => n.ReadDateTime, utcNow)
                );
        }

        public Task UpdateAllUnreadNotificationsAsync(UserIdData userId, NotificationUserStatus read, DateTime utcNow) =>
            UpdateAllUnreadNotificationsAsync(userId, read, utcNow, CancellationToken.None);

        public Task UpdateAllUnreadNotificationsAsync(UserIdData userId, NotificationUserStatus read, DateTime utcNow, CancellationToken cancellationToken)
        {
           return  _dbContext.Set<NotificationUser>().Where(x => x.UserId == userId.UserId && x.TenantId == userId.TenantId && x.Status == NotificationUserStatus.Unread)
                .ExecuteUpdateAsync(calls =>
                    calls
                        .SetProperty(n => n.Status, read)
                        .SetProperty(n => n.UpdatedDate, utcNow)
                        .SetProperty(n => n.ReadDateTime, utcNow),
                    cancellationToken);
        }

        public List<NotificationUser> GetByUserId(UserIdData userId)
        {
            return _dbContext.Set<NotificationUser>().Where(s => s.UserId.Equals(userId.UserId) && s.TenantId == userId.TenantId).Include(s=>s.NotificationMessage).ToList();
        } 
        public NotificationUser? GetByUserIdAndNotificationId(UserIdData userId, Guid notificationId)
        {
            return _dbContext.Set<NotificationUser>().Include(s => s.NotificationMessage).Where(s => s.NotificationMessageId.Equals(notificationId) && s.UserId.Equals(userId.UserId) && s.TenantId == userId.TenantId).FirstOrDefault();
        } 
        public Task<NotificationUser?> GetByUserIdAndNotificationIdAsync(UserIdData userId, Guid notificationId, CancellationToken cancellationToken = default)
        {
            return _dbContext.Set<NotificationUser>().Include(s => s.NotificationMessage).Where(s => s.NotificationMessageId.Equals(notificationId) && s.UserId.Equals(userId.UserId) && s.TenantId == userId.TenantId).FirstOrDefaultAsync(cancellationToken);
        } 
        public Task<List<NotificationUser>> GetByUserIdAsync(UserIdData userId, CancellationToken cancellationToken = default)
        {
            return _dbContext.Set<NotificationUser>().Include(s => s.NotificationMessage).Where(s => s.UserId.Equals(userId.UserId) && s.TenantId == userId.TenantId).ToListAsync(cancellationToken);
        }

        public Task<NotificationUser?> GetByUserIdAndUserNotificationId(UserIdData userId, Guid userNotificationId,CancellationToken cancellationToken)
        {
            return _dbContext.Set<NotificationUser>().Include(s => s.NotificationMessage).Where(s => s.Id.Equals(userNotificationId) && s.UserId.Equals(userId.UserId) && s.TenantId == userId.TenantId).FirstOrDefaultAsync(cancellationToken);

        }

        public NotificationUser? GetByUserIdAndUserNotificationId(UserIdData userId, Guid userNotificationId)
        {
            return _dbContext.Set<NotificationUser>().Include(s => s.NotificationMessage).Where(s => s.Id.Equals(userNotificationId) && s.UserId.Equals(userId.UserId) && s.TenantId == userId.TenantId).FirstOrDefault();
        }
    }
#pragma warning restore CS8613, CS8766
}