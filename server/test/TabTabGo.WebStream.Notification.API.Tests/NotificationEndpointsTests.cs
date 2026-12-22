using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using TabTabGo.Core.Models;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Entities.Enums;
using TabTabGo.WebStream.Notification.Module;
using TabTabGo.WebStream.Notification.Repository;
using TabTabGo.WebStream.Notification.Services;

namespace TabTabGo.WebStream.Notification.API.Tests;

public class NotificationEndpointsTests
{
    private const string Alice = ApiHost.Alice;
    private const string Bob = ApiHost.Bob;
    private const string Tenant1 = ApiHost.Tenant1;
    private const string Tenant2 = ApiHost.Tenant2;

    // ---- search ------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Search_ReturnsOnlyTheCallersNotifications()
    {
        await using var host = await ApiHost.StartAsync();
        var mine = host.Seed();
        host.Seed(Bob);
        host.Seed(Alice, Tenant2);

        var response = await host.Client().GetAsync("api/v1/notifications");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await ApiHost.Json(response);
        Assert.Equal(1, page.GetProperty("totalItems").GetInt32());
        Assert.Equal(mine, page.GetProperty("items")[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Search_NoToken_401()
    {
        await using var host = await ApiHost.StartAsync();

        var response = await host.Client(user: null).GetAsync("api/v1/notifications");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Search_AuthenticatedWithoutAUserId_401()
    {
        await using var host = await ApiHost.StartAsync();

        var response = await host.Client(user: "not-a-number").GetAsync("api/v1/notifications");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Search_PageSize1000_ClampedTo100()
    {
        await using var host = await ApiHost.StartAsync();
        host.Seed();

        var page = await ApiHost.Json(await host.Client().GetAsync("api/v1/notifications?page=1&pageSize=1000"));

        Assert.Equal(100, page.GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task Search_UnknownOrderBy_400()
    {
        await using var host = await ApiHost.StartAsync();

        var response = await host.Client().GetAsync("api/v1/notifications?page=1&pageSize=10&orderBy=password");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ApiHost.Json(response);
        Assert.False(string.IsNullOrEmpty(body.GetProperty("message").GetString()));
        Assert.False(string.IsNullOrEmpty(body.GetProperty("code").GetString()));
    }

    [Fact]
    public async Task Search_PageBeyondRange_400()
    {
        await using var host = await ApiHost.StartAsync();

        var response = await host.Client().GetAsync("api/v1/notifications?page=2000000000&pageSize=100");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Search_FiltersAndOrder_AreApplied()
    {
        await using var host = await ApiHost.StartAsync();
        host.Seed(eventName: "Invoice", notified: new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        host.Seed(eventName: "SendNotification", status: NotificationUserStatus.Read, notified: new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc));
        host.Seed(eventName: "Invoice", notified: new DateTime(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc));

        var invoices = await ApiHost.Json(await host.Client().GetAsync("api/v1/notifications?eventsNames=invoice&orderBy=notifiedDateTime&orderDirection=asc"));
        var read = await ApiHost.Json(await host.Client().GetAsync("api/v1/notifications?status=Read"));

        Assert.Equal(2, invoices.GetProperty("totalItems").GetInt32());
        Assert.Equal("Invoice", invoices.GetProperty("items")[0].GetProperty("eventName").GetString());
        Assert.True(
            invoices.GetProperty("items")[0].GetProperty("notifiedDateTime").GetDateTime()
            < invoices.GetProperty("items")[1].GetProperty("notifiedDateTime").GetDateTime());
        Assert.Equal(1, read.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task Search_UnexpectedArgumentException_Is500_AndItsMessageNeverReachesTheClient()
    {
        await using var host = await ApiHost.StartAsync((services, _) => services.AddScoped<INotificationServices<UserIdData>, ArgumentFailingServices>());

        var response = await host.Client().GetAsync("api/v1/notifications");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("internal detail", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Search_ALibraryRequestError_Is400WithItsMessageAndCode()
    {
        await using var host = await ApiHost.StartAsync();

        var body = await ApiHost.Json(await host.Client().GetAsync("api/v1/notifications?orderBy=password"));

        Assert.Contains("orderBy", body.GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("InvalidRequest", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Search_OrderByCreatedDate_Ok()
    {
        await using var host = await ApiHost.StartAsync();
        var first = host.Seed(notified: new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        var second = host.Seed(notified: new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc));

        var desc = await ApiHost.Json(await host.Client().GetAsync("api/v1/notifications?orderBy=CreatedDate&orderDirection=Desc"));
        var asc = await ApiHost.Json(await host.Client().GetAsync("api/v1/notifications?orderBy=CreatedDate&orderDirection=Asc"));

        Assert.Equal([second, first], desc.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToArray());
        Assert.Equal([first, second], asc.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToArray());
    }

    [Fact]
    public async Task Search_ABadRequest_Is400WithoutInternalArgumentNames()
    {
        await using var host = await ApiHost.StartAsync();

        var unknownOrder = await ApiHost.Json(await host.Client().GetAsync("api/v1/notifications?orderBy=password"));
        var pageOutOfRange = await ApiHost.Json(await host.Client().GetAsync("api/v1/notifications?page=2000000000&pageSize=100"));

        Assert.DoesNotContain("Parameter", unknownOrder.GetProperty("message").GetString());
        Assert.DoesNotContain("Parameter", pageOutOfRange.GetProperty("message").GetString());
        Assert.DoesNotContain("pagingParameters", unknownOrder.GetRawText() + pageOutOfRange.GetRawText());
    }

    [Fact]
    public async Task DateTimes_AreUtcWithZ_OnFirstAndRepeatedRead()
    {
        await using var host = await ApiHost.StartAsync();
        var id = host.Seed();
        var client = host.Client();

        var first = await ApiHost.Json(await client.PostAsync($"api/v1/notifications/{id}/read", null));
        var repeat = await ApiHost.Json(await client.PostAsync($"api/v1/notifications/{id}/read", null));
        var fetched = await ApiHost.Json(await client.GetAsync($"api/v1/notifications/{id}"));

        foreach (var dto in new[] { first, repeat, fetched })
        {
            Assert.EndsWith("Z", dto.GetProperty("notifiedDateTime").GetString());
            Assert.EndsWith("Z", dto.GetProperty("readDateTime").GetString());
        }

        Assert.Equal(first.GetProperty("readDateTime").GetString(), repeat.GetProperty("readDateTime").GetString());
    }

    // ---- get ---------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Get_Mine_200()
    {
        await using var host = await ApiHost.StartAsync();
        var id = host.Seed();

        var response = await host.Client().GetAsync($"api/v1/notifications/{id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(id, (await ApiHost.Json(response)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Get_NoToken_401()
    {
        await using var host = await ApiHost.StartAsync();
        var id = host.Seed();

        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client(user: null).GetAsync($"api/v1/notifications/{id}")).StatusCode);
    }

    [Fact]
    public async Task Get_OtherUsersNotification_404()
    {
        await using var host = await ApiHost.StartAsync();
        var id = host.Seed(Bob);

        Assert.Equal(HttpStatusCode.NotFound, (await host.Client().GetAsync($"api/v1/notifications/{id}")).StatusCode);
    }

    [Fact]
    public async Task Get_OtherTenant_404()
    {
        await using var host = await ApiHost.StartAsync();
        var id = host.Seed(Alice, Tenant2);

        Assert.Equal(HttpStatusCode.NotFound, (await host.Client().GetAsync($"api/v1/notifications/{id}")).StatusCode);
    }

    [Fact]
    public async Task Get_Unknown_404_AndANonGuidSegmentDoesNotMatchTheRoute()
    {
        await using var host = await ApiHost.StartAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await host.Client().GetAsync($"api/v1/notifications/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client().GetAsync("api/v1/notifications/not-a-guid")).StatusCode);
    }

    [Fact]
    public async Task UserAndTenant_ComeOnlyFromTheClaims_NeverFromTheQuery()
    {
        await using var host = await ApiHost.StartAsync();
        host.Seed(Bob);

        var page = await ApiHost.Json(await host.Client().GetAsync($"api/v1/notifications?userId={Bob}&tenantId={Tenant1}"));

        Assert.Equal(0, page.GetProperty("totalItems").GetInt32());
    }

    // ---- read one ----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Read_Mine_MarksItReadAndSaves_FirstReadTimeKeptOnRepeat()
    {
        await using var host = await ApiHost.StartAsync();
        var id = host.Seed();
        var client = host.Client();

        var first = await client.PostAsync($"api/v1/notifications/{id}/read", null);
        var firstRead = host.Rows().Single().ReadDateTime;
        await Task.Delay(30);
        var second = await client.PostAsync($"api/v1/notifications/{id}/read", null);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("Read", (await ApiHost.Json(first)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.NotNull(firstRead);
        Assert.Equal(firstRead, host.Rows().Single().ReadDateTime);
        Assert.Equal(NotificationUserStatus.Read, host.Rows().Single().Status);
    }

    [Fact]
    public async Task Read_NoToken_401()
    {
        await using var host = await ApiHost.StartAsync();
        var id = host.Seed();

        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client(user: null).PostAsync($"api/v1/notifications/{id}/read", null)).StatusCode);
        Assert.Equal(NotificationUserStatus.Unread, host.Rows().Single().Status);
    }

    [Fact]
    public async Task Read_OtherUserOrTenant_404_AndNothingChanges()
    {
        await using var host = await ApiHost.StartAsync();
        var bobs = host.Seed(Bob);
        var otherTenant = host.Seed(Alice, Tenant2);

        Assert.Equal(HttpStatusCode.NotFound, (await host.Client().PostAsync($"api/v1/notifications/{bobs}/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client().PostAsync($"api/v1/notifications/{otherTenant}/read", null)).StatusCode);
        Assert.All(host.Rows(), row => Assert.Equal(NotificationUserStatus.Unread, row.Status));
    }

    [Fact]
    public async Task Read_NotFound_RollsBack()
    {
        var log = new SpyLog();
        await using var host = await ApiHost.StartAsync((services, _) =>
        {
            services.AddSingleton(log);
            services.AddScoped<INotificationUnitOfWork, SpyUnitOfWork>();
        });

        var response = await host.Client().PostAsync($"api/v1/notifications/{Guid.NewGuid()}/read", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(["begin", "rollback"], log.Calls);
    }

    [Fact]
    public async Task Read_Success_CommitsThroughTheNotificationPort()
    {
        var log = new SpyLog();
        await using var host = await ApiHost.StartAsync((services, _) =>
        {
            services.AddSingleton(log);
            services.AddScoped<INotificationUnitOfWork, SpyUnitOfWork>();
        });
        var id = host.Seed();

        await host.Client().PostAsync($"api/v1/notifications/{id}/read", null);

        Assert.Equal(["begin", "commit"], log.Calls);
    }

    [Fact]
    public async Task Read_SingleNotification_PersistsWhenTheHostUnitOfWorkIsAnotherContext()
    {
        // a host whose IUnitOfWork wraps a different context: the inbox saves through its own port, so the read is not lost
        await using var host = await ApiHost.StartAsync((services, database) =>
            services.AddScoped<TabTabGo.Core.Data.IUnitOfWork>(_ => new TabTabGo.WebStream.TestKit.TestUnitOfWork(database.CreateContext())));
        var id = host.Seed();

        var response = await host.Client().PostAsync($"api/v1/notifications/{id}/read", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(NotificationUserStatus.Read, host.Rows().Single().Status);
    }

    // ---- read all ----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task ReadAll_NewAndAliasRoutes_Equivalent()
    {
        await using var host = await ApiHost.StartAsync();
        host.Seed();
        host.Seed();
        host.Seed(Bob);

        var viaNew = await host.Client().PostAsync("api/v1/notifications/read", null);
        var afterNew = host.Rows().Count(r => r.Status == NotificationUserStatus.Read);
        host.Seed();
        var viaAlias = await host.Client().PostAsync("api/v1/notifications/read/all", null);

        Assert.Equal(HttpStatusCode.NoContent, viaNew.StatusCode);
        Assert.Equal(HttpStatusCode.OK, viaAlias.StatusCode);
        Assert.Equal(2, afterNew);
        Assert.Equal(3, host.Rows().Count(r => r.Status == NotificationUserStatus.Read));
        Assert.Equal(NotificationUserStatus.Unread, host.Rows().Single(r => r.UserId == Bob).Status);
    }

    [Theory]
    [InlineData("api/v1/notifications/read")]
    [InlineData("api/v1/notifications/read/all")]
    public async Task ReadAll_NoToken_401(string route)
    {
        await using var host = await ApiHost.StartAsync();
        host.Seed();

        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client(user: null).PostAsync(route, null)).StatusCode);
        Assert.All(host.Rows(), row => Assert.Equal(NotificationUserStatus.Unread, row.Status));
    }

    [Fact]
    public async Task ReadAll_OnlyTheCallersTenantAndUser()
    {
        await using var host = await ApiHost.StartAsync();
        host.Seed(Alice, Tenant2);

        await host.Client().PostAsync("api/v1/notifications/read", null);

        Assert.All(host.Rows(), row => Assert.Equal(NotificationUserStatus.Unread, row.Status));
    }

    [Fact]
    public async Task ReadAll_ServiceThrows_RollsBack()
    {
        var log = new SpyLog();
        await using var host = await ApiHost.StartAsync((services, _) =>
        {
            services.AddSingleton(log);
            services.AddScoped<INotificationUnitOfWork, SpyUnitOfWork>();
            services.AddScoped<INotificationServices<UserIdData>, ThrowingServices>();
        });

        var response = await host.Client().PostAsync("api/v1/notifications/read", null);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("service failed", await response.Content.ReadAsStringAsync());
        Assert.Equal(["begin", "rollback"], log.Calls);
    }

    // ---- authorization policy, route table, scoping -------------------------------------------------------------------

    [Fact]
    public async Task AuthorizationPolicy_FromTheOptions_IsApplied()
    {
        await using var host = await ApiHost.StartAsync(options: o => o.AuthorizationPolicy = "inbox");

        var without = await host.Client().GetAsync("api/v1/notifications");
        var with = await host.Client(inboxClaim: true).GetAsync("api/v1/notifications");

        Assert.Equal(HttpStatusCode.Forbidden, without.StatusCode);
        Assert.Equal(HttpStatusCode.OK, with.StatusCode);
    }

    [Fact]
    public async Task Endpoints_DescribeNotificationRoutes()
    {
        await using var host = await ApiHost.StartAsync();

        var routes = host.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(e => (Method: e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single(), Pattern: e.RoutePattern.RawText))
            .OrderBy(r => r.Pattern).ThenBy(r => r.Method)
            .ToList();

        var expected = new List<(string Method, string Pattern)>
        {
            ("GET", "api/v1/notifications"),
            ("GET", "api/v1/notifications/{notificationMessageId:guid}"),
            ("POST", "api/v1/notifications/read"),
            ("POST", "api/v1/notifications/read/all"),
            ("POST", "api/v1/notifications/{notificationMessageId:guid}/read"),
        };
        Assert.Equal(
            expected.OrderBy(r => r.Pattern, StringComparer.Ordinal).ThenBy(r => r.Method).ToList(),
            routes.Select(r => (r.Method, Pattern: r.Pattern!.TrimEnd('/'))).OrderBy(r => r.Item2, StringComparer.Ordinal).ThenBy(r => r.Item1).ToList());
        Assert.DoesNotContain(routes, r => r.Method == "PUT");
    }

    /// <summary>
    /// A repository that answers only the scoped members. It is registered scoped, so the container disposes it at the end of every
    /// request: <c>Dispose</c> must be allowed, or the strict mock throws from the container.
    /// </summary>
    private static Mock<INotificationUserRepository> StrictRepository(UserIdData user, Guid id, NotificationUser row)
    {
        var repository = new Mock<INotificationUserRepository>(MockBehavior.Strict);
        repository.As<IDisposable>().Setup(d => d.Dispose());
        repository.Setup(r => r.GetByUserIdAndNotificationIdAsync(user, id, It.IsAny<CancellationToken>())).ReturnsAsync(row);
        repository.Setup(r => r.UpdateAsync(row, It.IsAny<CancellationToken>())).ReturnsAsync(row);
        repository.Setup(r => r.UpdateAllUnreadNotificationsAsync(user, NotificationUserStatus.Read, It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        repository.Setup(r => r.GetPageListAsync(
                It.Is<List<System.Linq.Expressions.Expression<Func<NotificationUser, bool>>>>(c => c.Count >= 1),
                It.IsAny<string?>(), It.IsAny<bool>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageList<NotificationUser>([row], 1, 20, 1));
        return repository;
    }

    [Fact]
    public void StrictRepository_DisposedWithItsScope_DoesNotThrow()
    {
        var id = Guid.NewGuid();
        var row = new NotificationUser { UserId = Alice, TenantId = Tenant1, NotificationMessageId = id };
        var repository = StrictRepository(UserIdData.From(Alice, Tenant1), id, row);
        var services = new ServiceCollection().AddScoped(_ => repository.Object).BuildServiceProvider();

        var scope = services.CreateScope();
        _ = scope.ServiceProvider.GetRequiredService<INotificationUserRepository>();

        scope.Dispose();
    }

    [Fact]
    public async Task Handlers_CallOnlyScopedRepositoryMembers()
    {
        var user = UserIdData.From(Alice, Tenant1);
        var id = Guid.NewGuid();
        var row = new NotificationUser { UserId = Alice, TenantId = Tenant1, NotificationMessageId = id, NotificationMessage = new NotificationMessage { Id = id, EventName = "e", Message = "m" } };
        var repository = StrictRepository(user, id, row);
        await using var host = await ApiHost.StartAsync((services, _) => services.AddScoped(_ => repository.Object));
        var client = host.Client();

        var statuses = new[]
        {
            (await client.GetAsync("api/v1/notifications")).StatusCode,
            (await client.GetAsync($"api/v1/notifications/{id}")).StatusCode,
            (await client.PostAsync($"api/v1/notifications/{id}/read", null)).StatusCode,
            (await client.PostAsync("api/v1/notifications/read", null)).StatusCode,
            (await client.PostAsync("api/v1/notifications/read/all", null)).StatusCode,
        };

        // a strict mock answers any unscoped member with an exception, which would surface as a 500
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.NoContent, HttpStatusCode.OK], statuses);
    }

    private sealed class ArgumentFailingServices : INotificationServices<UserIdData>
    {
        public Task ReadAllNotifications(UserIdData userKey, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ReadNotification(NotificationUser notificationUser, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<PageList<NotificationUser>> GetUserNotifications(UserIdData userId, UserNotificationFilter filters,
            TabTabGo.Core.ViewModels.PagingOptionRequest pagingParameters, CancellationToken cancellationToken = default) =>
            throw new ArgumentException("internal detail");
    }

    private sealed class ThrowingServices : INotificationServices<UserIdData>
    {
        public Task ReadAllNotifications(UserIdData userKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("service failed");

        public Task ReadNotification(NotificationUser notificationUser, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("service failed");

        public Task<PageList<NotificationUser>> GetUserNotifications(UserIdData userId, UserNotificationFilter filters,
            TabTabGo.Core.ViewModels.PagingOptionRequest pagingParameters, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("service failed");
    }
}
