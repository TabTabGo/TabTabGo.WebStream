using System.Linq.Expressions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moq;
using TabTabGo.Core.Models;
using TabTabGo.Core.ViewModels;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Entities.Enums;
using TabTabGo.WebStream.Notification.Module;
using TabTabGo.WebStream.Notification.Repository;
using TabTabGo.WebStream.Notification.Services;

namespace TabTabGo.WebStream.Notification.Tests;

public class DefaultNotificationServicesTests
{
    private static readonly UserIdData Alice = UserIdData.From("alice", "t1");
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private readonly Mock<INotificationUserRepository> _repository = new();
    private readonly FakeTimeProvider _clock = new(Now);
    private readonly NotificationOptions _options = new();

    private List<Expression<Func<NotificationUser, bool>>> _criteria = [];
    private string? _orderBy;
    private bool _isDesc;
    private int _pageSize;
    private int _pageNumber;
    private CancellationToken _token;

    public DefaultNotificationServicesTests()
    {
        _repository
            .Setup(r => r.GetPageListAsync(It.IsAny<List<Expression<Func<NotificationUser, bool>>>>(), It.IsAny<string?>(), It.IsAny<bool>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<List<Expression<Func<NotificationUser, bool>>>, string?, bool, int, int, CancellationToken>((criteria, orderBy, isDesc, size, page, token) =>
            {
                _criteria = criteria;
                _orderBy = orderBy;
                _isDesc = isDesc;
                _pageSize = size;
                _pageNumber = page;
                _token = token;
            })
            .ReturnsAsync(() => new PageList<NotificationUser>([], 0, _pageSize, _pageNumber));
    }

    private DefaultNotificationServices Service() => new(_repository.Object, Options.Create(_options), _clock);

    private static NotificationUser Row(string eventName, string user = "alice", string tenant = "t1", NotificationUserStatus status = NotificationUserStatus.Unread,
        DateTime? notified = null, DateTime? read = null) =>
        new()
        {
            UserId = user,
            TenantId = tenant,
            Status = status,
            NotifiedDateTime = notified ?? new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            ReadDateTime = read,
            NotificationMessage = new NotificationMessage { EventName = eventName },
        };

    private List<string> Matching(params NotificationUser[] rows) =>
        _criteria.Aggregate(rows.AsQueryable(), (query, criterion) => query.Where(criterion)).Select(r => r.NotificationMessage.EventName).ToList();

    private Task Search(UserNotificationFilter? filter = null, PagingOptionRequest? paging = null) =>
        Service().GetUserNotifications(Alice, filter ?? new UserNotificationFilter(), paging ?? new PagingOptionRequest { Page = 1, PageSize = 10 });

    [Fact]
    public async Task Filter_EventsNames_CaseInsensitive()
    {
        await Search(new UserNotificationFilter { EventsNames = "SendNotification|Other" });

        Assert.Equal(["SendNotification", "OTHER"], Matching(Row("SendNotification"), Row("OTHER"), Row("Unrelated")));
    }

    [Fact]
    public async Task Filter_Q_MatchesTheEventNameAnywhere_CaseInsensitive()
    {
        await Search(new UserNotificationFilter { Q = "NOTIF" });

        Assert.Equal(["SendNotification"], Matching(Row("SendNotification"), Row("Invoice")));
    }

    [Fact]
    public async Task Filter_DoesNotMutateInput()
    {
        var filter = new UserNotificationFilter { Q = "UPPER", EventsNames = "A|B", Status = "Read" };

        await Search(filter);

        Assert.Equal("UPPER", filter.Q);
        Assert.Equal("A|B", filter.EventsNames);
        Assert.Equal("Read", filter.Status);
    }

    [Fact]
    public async Task Filter_Status_IgnoresUnknownNames()
    {
        await Search(new UserNotificationFilter { Status = "read|nonsense" });

        Assert.Equal(["b"], Matching(Row("a", status: NotificationUserStatus.Unread), Row("b", status: NotificationUserStatus.Read)));
    }

    [Fact]
    public async Task Filter_DateRanges_BothEndsInclusive()
    {
        var day = (int d) => new DateTime(2026, 12, d, 0, 0, 0, DateTimeKind.Utc);
        await Search(new UserNotificationFilter
        {
            NotifiedDateTimeRangeStart = day(2),
            NotifiedDateTimeRangeEnd = day(4),
            ReadDateRangeStart = day(10),
            ReadDateRangeEnd = day(12),
        });

        var matched = Matching(
            Row("in", notified: day(3), read: day(11)),
            Row("edge", notified: day(2), read: day(12)),
            Row("early", notified: day(1), read: day(11)),
            Row("late", notified: day(5), read: day(11)),
            Row("unread", notified: day(3), read: null),
            Row("readLate", notified: day(3), read: day(13)));
        Assert.Equal(["in", "edge"], matched);
    }

    [Fact]
    public async Task Filter_Null_AddsOnlyTheUserScope()
    {
        await Service().GetUserNotifications(Alice, null!, new PagingOptionRequest { Page = 1, PageSize = 5 });

        Assert.Single(_criteria);
    }

    [Fact]
    public async Task GetUserNotifications_ScopedToUserAndTenant()
    {
        await Search();

        Assert.Equal(
            ["mine"],
            Matching(Row("mine"), Row("otherUser", user: "bob"), Row("otherTenant", tenant: "t2")));
    }

    [Fact]
    public async Task Search_PageSize1000_ClampedTo100()
    {
        await Search(paging: new PagingOptionRequest { Page = 3, PageSize = 1000 });

        Assert.Equal(100, _pageSize);
        Assert.Equal(3, _pageNumber);
    }

    [Fact]
    public async Task Search_ConfiguredMax_IsTheClamp()
    {
        _options.MaxPageSize = 25;

        await Search(paging: new PagingOptionRequest { Page = 1, PageSize = 60 });

        Assert.Equal(25, _pageSize);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-5, -1)]
    public async Task Search_NoPaging_UsesTheDefaultsAndPageOne(int pageSize, int page)
    {
        await Search(paging: new PagingOptionRequest { Page = page, PageSize = pageSize });

        Assert.Equal(20, _pageSize);
        Assert.Equal(1, _pageNumber);
    }

    [Theory]
    [InlineData("notifiedDateTime", "NotifiedDateTime")]
    [InlineData("READDATETIME", "ReadDateTime")]
    [InlineData("Status", "Status")]
    [InlineData("eventName", "NotificationMessage.EventName")]
    [InlineData("CreatedDate", "NotifiedDateTime")]
    public async Task Search_AllowedOrderBy_IsMappedToTheProperty(string requested, string expected)
    {
        await Search(paging: new PagingOptionRequest { Page = 1, PageSize = 10, OrderBy = requested, OrderDirection = "DESC" });

        Assert.Equal(expected, _orderBy);
        Assert.True(_isDesc);
    }

    [Theory]
    [InlineData("password")]
    [InlineData("NotificationMessage.Message")]
    [InlineData("Id; drop table")]
    public async Task Search_UnknownOrderBy_Throws(string requested)
    {
        var failure = await Assert.ThrowsAsync<NotificationRequestException>(
            () => Search(paging: new PagingOptionRequest { Page = 1, PageSize = 10, OrderBy = requested }));

        Assert.Contains("orderBy", failure.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Search_OrderByCreatedDate_Ok()
    {
        // Lisa sends OrderBy=CreatedDate&OrderDirection=Desc
        await Search(paging: new PagingOptionRequest { Page = 1, PageSize = 10, OrderBy = "CreatedDate", OrderDirection = "Desc" });

        // the DTO's createdDate is the notified time (WS-70), so that is what it sorts on
        Assert.Equal("NotifiedDateTime", _orderBy);
        Assert.True(_isDesc);
    }

    [Fact]
    public async Task Search_RequestErrors_DoNotNameInternalArguments()
    {
        var failure = await Assert.ThrowsAsync<NotificationRequestException>(
            () => Search(paging: new PagingOptionRequest { Page = 1, PageSize = 10, OrderBy = "password" }));

        Assert.DoesNotContain("Parameter", failure.Message);
        Assert.Null(failure.ParamName);
    }

    [Fact]
    public async Task Search_PageOutOfRange_IsANotificationRequestException()
    {
        // the pager rejects an offset that does not fit; the service says it in the library's own type
        _repository.Setup(r => r.GetPageListAsync(It.IsAny<List<Expression<Func<NotificationUser, bool>>>>(), It.IsAny<string?>(), It.IsAny<bool>(),
                It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ArgumentOutOfRangeException("pageNumber", "the offset does not fit"));

        var failure = await Assert.ThrowsAsync<NotificationRequestException>(
            () => Search(paging: new PagingOptionRequest { Page = int.MaxValue, PageSize = 100 }));

        Assert.IsAssignableFrom<ArgumentException>(failure);
        Assert.Contains("page", failure.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Search_NoOrderBy_NewestFirst()
    {
        await Search(paging: new PagingOptionRequest { Page = 1, PageSize = 10 });

        Assert.Equal("NotifiedDateTime", _orderBy);
        Assert.True(_isDesc);
    }

    [Fact]
    public async Task Search_OrderAscending_WhenAsked()
    {
        await Search(paging: new PagingOptionRequest { Page = 1, PageSize = 10, OrderBy = "status", OrderDirection = "asc" });

        Assert.False(_isDesc);
    }

    [Fact]
    public async Task Search_PassesTheToken()
    {
        using var source = new CancellationTokenSource();

        await Service().GetUserNotifications(Alice, new UserNotificationFilter(), new PagingOptionRequest { Page = 1, PageSize = 10 }, source.Token);

        Assert.Equal(source.Token, _token);
    }

    [Fact]
    public async Task ReadAllNotifications_UsesTheClockAndTheToken()
    {
        using var source = new CancellationTokenSource();
        _repository.Setup(r => r.UpdateAllUnreadNotificationsAsync(It.IsAny<UserIdData>(), It.IsAny<NotificationUserStatus>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await Service().ReadAllNotifications(Alice, source.Token);

        _repository.Verify(r => r.UpdateAllUnreadNotificationsAsync(Alice, NotificationUserStatus.Read, Now.UtcDateTime, source.Token), Times.Once);
    }

    [Fact]
    public async Task ReadNotification_MarksReadOnce_FirstReadTimeKept()
    {
        _repository.Setup(r => r.UpdateAsync(It.IsAny<NotificationUser>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((NotificationUser u, CancellationToken _) => u);
        var row = Row("a");
        using var source = new CancellationTokenSource();

        await Service().ReadNotification(row, source.Token);
        var firstRead = row.ReadDateTime;
        _clock.Advance(TimeSpan.FromHours(3));
        await Service().ReadNotification(row, source.Token);

        Assert.Equal(NotificationUserStatus.Read, row.Status);
        Assert.Equal(Now.UtcDateTime, firstRead);
        Assert.Equal(firstRead, row.ReadDateTime);
        _repository.Verify(r => r.UpdateAsync(row, source.Token), Times.Once);
    }

    [Fact]
    public async Task UpdateAllUnreadNotificationsAsync_DefaultOverload_DelegatesToTheOldMember()
    {
        var repository = new Mock<INotificationUserRepository> { CallBase = true };
        repository.Setup(r => r.UpdateAllUnreadNotificationsAsync(Alice, NotificationUserStatus.Read, Now.UtcDateTime)).Returns(Task.CompletedTask);

        await repository.Object.UpdateAllUnreadNotificationsAsync(Alice, NotificationUserStatus.Read, Now.UtcDateTime, CancellationToken.None);

        repository.Verify(r => r.UpdateAllUnreadNotificationsAsync(Alice, NotificationUserStatus.Read, Now.UtcDateTime), Times.Once);
    }
}
