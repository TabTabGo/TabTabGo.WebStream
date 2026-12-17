using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using TabTabGo.Core.Models;

namespace TabTabGo.WebStream.EFCore.Shared;

/// <summary>
/// Pages a query on the database: the count and the page are two (async) queries, an unknown order is an error, and every
/// page is ordered by the requested property and then by <c>Id</c>, so pages never overlap or skip rows.
/// </summary>
internal static class Pager
{
    public static async Task<PageList<T>> PageAsync<T>(
        IQueryable<T> source,
        List<Expression<Func<T, bool>>> criteria,
        string? orderBy,
        bool isDesc,
        int pageSize,
        int pageNumber,
        CancellationToken cancellationToken)
        where T : class
    {
        var query = Filter(source, criteria);
        var page = Order(query, orderBy, isDesc, pageSize, pageNumber);
        var count = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await page.ToListAsync(cancellationToken).ConfigureAwait(false);
        return new PageList<T>(items, count, pageSize, pageNumber);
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
        var query = Filter(source, criteria);
        var page = Order(query, orderBy, isDesc, pageSize, pageNumber);
        return new PageList<T>(page.ToList(), query.Count(), pageSize, pageNumber);
    }

    private static IQueryable<T> Filter<T>(IQueryable<T> source, List<Expression<Func<T, bool>>> criteria)
    {
        foreach (var criterion in criteria ?? [])
        {
            source = source.Where(criterion);
        }

        return source;
    }

    private static IQueryable<T> Order<T>(IQueryable<T> query, string? orderBy, bool isDesc, int pageSize, int pageNumber)
        where T : class
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);

        IOrderedQueryable<T>? ordered = null;
        var parameter = Expression.Parameter(typeof(T), "x");
        if (!string.IsNullOrWhiteSpace(orderBy))
        {
            Expression body = parameter;
            foreach (var part in orderBy.Split('.'))
            {
                var property = body.Type.GetProperty(part, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
                               ?? throw new ArgumentException($"'{orderBy}' is not a property of {typeof(T).Name}.", nameof(orderBy));
                body = Expression.Property(body, property);
            }

            ordered = Apply(query, isDesc ? nameof(Queryable.OrderByDescending) : nameof(Queryable.OrderBy), parameter, body);
        }

        // the tie-break that keeps pages stable when the requested property has equal values
        var id = typeof(T).GetProperty("Id", BindingFlags.Public | BindingFlags.Instance);
        if (id is not null && !string.Equals(orderBy, "Id", StringComparison.OrdinalIgnoreCase))
        {
            var idBody = Expression.Property(parameter, id);
            ordered = ordered is null
                ? Apply(query, nameof(Queryable.OrderBy), parameter, idBody)
                : Apply(ordered, nameof(Queryable.ThenBy), parameter, idBody);
        }

        // the offset is an int in the provider: a page beyond it is the caller's error, not an overflow
        var offset = (long)(pageNumber - 1) * pageSize;
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, int.MaxValue, nameof(pageNumber));
        return (ordered ?? query).Skip((int)offset).Take(pageSize);
    }

    private static IOrderedQueryable<T> Apply<T>(IQueryable<T> query, string method, ParameterExpression parameter, Expression body)
    {
        var call = Expression.Call(
            typeof(Queryable), method, [typeof(T), body.Type], query.Expression, Expression.Quote(Expression.Lambda(body, parameter)));
        return (IOrderedQueryable<T>)query.Provider.CreateQuery<T>(call);
    }
}
