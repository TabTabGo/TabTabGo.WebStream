using Microsoft.Extensions.DependencyInjection;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.EFCore.Shared;
using TabTabGo.WebStream.MessageStorage.Repository;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Tests;

public class PagerTests
{
    private static readonly List<System.Linq.Expressions.Expression<Func<WebStreamStorageMessage, bool>>> NoCriteria = [];

    private static SqliteFixture Seeded(int count = 7, Func<int, string>? eventName = null)
    {
        var database = new SqliteFixture();
        using var context = database.CreateContext();
        for (var i = 0; i < count; i++)
        {
            context.Add(new WebStreamStorageMessage { Id = Guid.NewGuid(), EventName = eventName?.Invoke(i) ?? $"event-{i:00}", Message = "m" });
        }

        context.SaveChanges();
        return database;
    }

    [Fact]
    public async Task Pager_UsesAsync()
    {
        using var database = Seeded();
        using var context = database.CreateContext();

        var page = await Pager.PageAsync(context.Set<WebStreamStorageMessage>(), NoCriteria, "EventName", false, 3, 2, CancellationToken.None);

        Assert.Equal(7, page.TotalItems);
        Assert.Equal(3, page.PageSize);
        Assert.Equal(2, page.PageNumber);
        Assert.Equal(["event-03", "event-04", "event-05"], page.Items.Select(m => m.EventName));
    }

    [Fact]
    public void Pager_PagesAndCounts_Sync_Descending()
    {
        using var database = Seeded();
        using var context = database.CreateContext();

        var page = Pager.Page(context.Set<WebStreamStorageMessage>(), NoCriteria, "EventName", true, 3, 1);

        Assert.Equal(7, page.TotalItems);
        Assert.Equal(["event-06", "event-05", "event-04"], page.Items.Select(m => m.EventName));
    }

    [Fact]
    public async Task Pager_AppliesCriteria()
    {
        using var database = Seeded();
        using var context = database.CreateContext();
        List<System.Linq.Expressions.Expression<Func<WebStreamStorageMessage, bool>>> criteria = [m => m.EventName.CompareTo("event-04") >= 0];

        var page = await Pager.PageAsync(context.Set<WebStreamStorageMessage>(), criteria, "EventName", false, 10, 1, CancellationToken.None);

        Assert.Equal(3, page.TotalItems);
    }

    [Fact]
    public async Task Pager_UnknownOrder_Throws()
    {
        using var database = Seeded();
        using var context = database.CreateContext();

        await Assert.ThrowsAsync<ArgumentException>(
            () => Pager.PageAsync(context.Set<WebStreamStorageMessage>(), NoCriteria, "NoSuchColumn", false, 3, 1, CancellationToken.None));
        Assert.Throws<ArgumentException>(
            () => Pager.Page(context.Set<WebStreamStorageMessage>(), NoCriteria, "Message.Nope", false, 3, 1));
    }

    [Fact]
    public async Task Pager_NoOrder_FallsBackToTheIdTieBreak()
    {
        using var database = Seeded();
        using var context = database.CreateContext();

        var page = await Pager.PageAsync(context.Set<WebStreamStorageMessage>(), NoCriteria, null, false, 10, 1, CancellationToken.None);

        Assert.Equal(page.Items.Select(m => m.Id).Order(), page.Items.Select(m => m.Id));
    }

    [Fact]
    public async Task Pager_StableOrderWithTieBreakOnId()
    {
        using var database = Seeded(count: 9, eventName: _ => "same");
        using var context = database.CreateContext();
        var seen = new List<Guid>();

        for (var number = 1; number <= 3; number++)
        {
            var page = await Pager.PageAsync(context.Set<WebStreamStorageMessage>(), NoCriteria, "EventName", false, 3, number, CancellationToken.None);
            seen.AddRange(page.Items.Select(m => m.Id));
        }

        Assert.Equal(9, seen.Distinct().Count());
    }

    [Theory]
    [InlineData(int.MaxValue, 100)]
    [InlineData(21_474_838, 100)] // (page - 1) * size just above int.MaxValue
    public async Task Pager_PageBeyondRange_ThrowsArgumentOutOfRange(int pageNumber, int pageSize)
    {
        using var database = Seeded();
        using var context = database.CreateContext();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => Pager.PageAsync(context.Set<WebStreamStorageMessage>(), NoCriteria, "EventName", false, pageSize, pageNumber, CancellationToken.None));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Pager.Page(context.Set<WebStreamStorageMessage>(), NoCriteria, "EventName", false, pageSize, pageNumber));
    }

    [Fact]
    public async Task Pager_LastValidPage_StillWorks()
    {
        using var database = Seeded();
        using var context = database.CreateContext();

        var page = await Pager.PageAsync(context.Set<WebStreamStorageMessage>(), NoCriteria, "EventName", false, 100, 21_474_837, CancellationToken.None);

        Assert.Empty(page.Items);
        Assert.Equal(7, page.TotalItems);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(3, 0)]
    public async Task Pager_InvalidPaging_Throws(int pageSize, int pageNumber)
    {
        using var database = Seeded();
        using var context = database.CreateContext();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => Pager.PageAsync(context.Set<WebStreamStorageMessage>(), NoCriteria, "EventName", false, pageSize, pageNumber, CancellationToken.None));
    }

    [Fact]
    public async Task Repositories_UsePagerForTheirPageLists()
    {
        using var host = new StorageHost();
        using (var context = host.Fresh())
        {
            for (var i = 0; i < 5; i++)
            {
                context.Add(new WebStreamStorageMessage { Id = Guid.NewGuid(), EventName = $"e{i}", Message = "m" });
            }

            context.SaveChanges();
        }

        using var scope = host.CreateScope();
        var messages = scope.ServiceProvider.GetRequiredService<IMessageRepository>();
        var recipients = scope.ServiceProvider.GetRequiredService<IUserStreamStorageMessageRepository>();

        var page = await messages.GetPageListAsync(NoCriteria, "EventName", true, 2, 1);
        var sync = messages.GetPageList(NoCriteria, "EventName", false, 2, 1);

        Assert.Equal(5, page.TotalItems);
        Assert.Equal(["e4", "e3"], page.Items.Select(m => m.EventName));
        Assert.Equal(["e0", "e1"], sync.Items.Select(m => m.EventName));
        Assert.Equal(0, (await recipients.GetPageListAsync([], "UserId", false, 5, 1)).TotalItems);
        Assert.Equal(0, recipients.GetPageList([], "UserId", false, 5, 1).TotalItems);
    }
}
