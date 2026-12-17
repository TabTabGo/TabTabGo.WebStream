using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using TabTabGo.Core.Models;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.MessageStorage.Repository
{
    /// <summary>
    /// Reads and writes stored messages.
    /// </summary>
    public interface IMessageRepository  :TabTabGo.Core.Data.IGenericRepository<WebStreamStorageMessage, Guid>
    { 
        /// <summary>
        /// Makes sure the message row exists: inserts it unless a row with the same id is there. Two pushes of one message
        /// racing each other leave one row. The default implementation checks, then inserts without saving (the caller
        /// saves); the EF Core implementation saves and tolerates the duplicate key.
        /// </summary>
        async Task InsertIfMissingAsync(WebStreamStorageMessage message, CancellationToken cancellationToken = default)
        {
            if (await GetByKeyAsync(message.Id, cancellationToken: cancellationToken) is null)
            {
                await InsertAsync(message, cancellationToken);
            }
        }

        /// <summary>
        /// Gets the rows of the user.
        /// </summary>
        List<WebStreamStorageMessage> GetByUserId(UserIdData userId);   
        /// <summary>
        /// Gets the rows of the user.
        /// </summary>
        Task<List<WebStreamStorageMessage>> GetByUserIdAsync(UserIdData userId, CancellationToken cancellationToken = default);  
        /// <summary>
        /// Gets one page of the rows that match every criterion, in the given order.
        /// </summary>
        Task<PageList<WebStreamStorageMessage>> GetPageListAsync(List<Expression<Func<WebStreamStorageMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber, CancellationToken cancellationToken = default);
        /// <summary>
        /// Gets one page of the rows that match every criterion, in the given order.
        /// </summary>
        PageList<WebStreamStorageMessage> GetPageList(List<Expression<Func<WebStreamStorageMessage, bool>>> criteria, string orderBy, bool isDesc, int pageSize, int pageNumber); 
    }
}
