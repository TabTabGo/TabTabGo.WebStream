using TabTabGo.WebStream.MessageStorage.Entites;

namespace TabTabGo.WebStream.MessageStorage.Tests;

public class ObsoleteShimTests
{
    private static IQueryable<WebStreamStorageMessage> Rows(int count) =>
        Enumerable.Range(0, count)
            .Select(i => new WebStreamStorageMessage { Id = Guid.NewGuid(), EventName = $"e{i}", Message = i })
            .ToList()
            .AsQueryable();

    [Fact]
    public void PagingException_HasThreeConstructors()
    {
        var inner = new InvalidOperationException("inner");

        Assert.Null(new PagingException().InnerException);
        Assert.Equal("m", new PagingException("m").Message);
        Assert.Same(inner, new PagingException("m", inner).InnerException);
    }

    [Fact]
    public void PageingListBuilder_InvalidPaging_Throws()
    {
        Assert.Throws<PagingException>(() => new PageingListBuilder<WebStreamStorageMessage>(Rows(1), 0, 10));
        Assert.Throws<PagingException>(() => new PageingListBuilder<WebStreamStorageMessage>(Rows(1), 1, 0));
    }

    [Fact]
    public async Task PageingListBuilder_PagesInMemoryQueries()
    {
        var builder = new PageingListBuilder<WebStreamStorageMessage>(Rows(7), 2, 3, nameof(WebStreamStorageMessage.EventName), true);
        var unordered = new PageingListBuilder<WebStreamStorageMessage>(Rows(7), 1, 3);

        var full = builder.BuildWithFullCount();
        var fullAsync = await builder.BuildWithFullCountAsync();
        var partial = builder.BuildWithPartialCount(1);
        var partialAsync = await builder.BuildWithPartialCountAsync(1);

        Assert.Equal(7, full.TotalItems);
        Assert.Equal(["e3", "e2", "e1"], full.Items.Select(m => m.EventName));
        Assert.Equal(full.Items.Select(m => m.Id), fullAsync.Items.Select(m => m.Id));
        Assert.Equal(7, partial.TotalItems);
        Assert.Equal(partial.TotalItems, partialAsync.TotalItems);
        Assert.Equal(3, unordered.BuildWithFullCount().Items.Count());
    }

    [Fact]
    public void QueryExtensions_ApplyCriteriaAndOrderBy()
    {
        var rows = Rows(5);

        var filtered = rows.ApplyCriteria([m => m.EventName != "e0", m => m.EventName != "e1"]);
        var none = rows.ApplyCriteria(null!);
        var ascending = rows.OrderBy(nameof(WebStreamStorageMessage.EventName), false);
        var descending = rows.OrderBy(nameof(WebStreamStorageMessage.EventName));
        var untouched = rows.OrderBy(" ");

        Assert.Equal(3, filtered.Count());
        Assert.Equal(5, none.Count());
        Assert.Equal("e0", ascending.First().EventName);
        Assert.Equal("e4", descending.First().EventName);
        Assert.Same(rows, untouched);
    }
}
