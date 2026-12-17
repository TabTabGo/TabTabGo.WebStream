using System.Linq.Expressions;
using TabTabGo.Core.Models;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Internal;

/// <summary>Pages a query on the database: count and page are two async queries, ordering is validated and stable.</summary>
internal static class Pager
{
    public static Task<PageList<T>> PageAsync<T>(
        IQueryable<T> source,
        List<Expression<Func<T, bool>>> criteria,
        string? orderBy,
        bool isDesc,
        int pageSize,
        int pageNumber,
        CancellationToken cancellationToken)
        where T : class
    {
        // TODO: stub for the WS-47 tests; implemented in the fix commit
        _ = (source, criteria, orderBy, isDesc, pageSize, pageNumber, cancellationToken);
        throw new NotImplementedException();
    }

    public static PageList<T> Page<T>(
        IQueryable<T> source,
        List<Expression<Func<T, bool>>> criteria,
        string? orderBy,
        bool isDesc,
        int pageSize,
        int pageNumber)
        where T : class
    {
        _ = (source, criteria, orderBy, isDesc, pageSize, pageNumber);
        throw new NotImplementedException();
    }
}
