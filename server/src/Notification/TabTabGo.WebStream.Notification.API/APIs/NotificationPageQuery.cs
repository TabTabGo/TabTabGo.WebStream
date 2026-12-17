using TabTabGo.Core.ViewModels;

namespace TabTabGo.WebStream.Notification.API.APIs;

/// <summary>
/// The paging part of the query string. <see cref="PagingOptionRequest"/> cannot be bound directly: minimal APIs treat its
/// non-nullable <c>Page</c> and <c>PageSize</c> as required, so a request without them would be refused.
/// </summary>
internal sealed record NotificationPageQuery(int? Page, int? PageSize, string? OrderBy, string? OrderDirection)
{
    /// <summary>Maps to the paging request; a missing size becomes 0, which the service replaces with the default size.</summary>
    public PagingOptionRequest ToRequest() => new()
    {
        Page = Page ?? 1,
        PageSize = PageSize ?? 0,
        OrderBy = OrderBy,
        OrderDirection = OrderDirection,
    };
}
