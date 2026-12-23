using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Entities.Enums;
using TabTabGo.WebStream.Notification.Repository;
using TabTabGo.WebStream.Notification.Services;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.Notification.EFCore.Tests;

public class RepositoryAndMappingTests
{
    private static readonly UserIdData Alice = UserIdData.From("alice", "t1");
    private static readonly UserIdData Bob = UserIdData.From("bob", "t1");
    private static readonly UserIdData AliceOtherTenant = UserIdData.From("alice", "t2");
    private static readonly List<Expression<Func<NotificationUser, bool>>> NoCriteria = [];

    [Fact]
    public void NotificationModel_Builds_OnSqlite_WithTheDocumentedTables()
    {
        using var database = new SqliteFixture();
        using var context = database.CreateContext();

        Assert.Equal("notifications", context.Model.FindEntityType(typeof(NotificationMessage))!.GetTableName());
        Assert.Equal("user_notifications", context.Model.FindEntityType(typeof(NotificationUser))!.GetTableName());
        Assert.Equal(0, context.Set<NotificationMessage>().Count());
        Assert.Equal(0, context.Set<NotificationUser>().Count());
    }

    [Fact]
    public void Model_KeepsTheIndexesAndTheEnabledFilters()
    {
        using var database = new SqliteFixture();
        using var context = database.CreateContext();

        var user = context.Model.FindEntityType(typeof(NotificationUser))!;
        var indexes = user.GetIndexes().Select(i => string.Join(',', i.Properties.Select(p => p.Name))).Order().ToList();
        Assert.Equal(["NotificationMessageId", "UserId,TenantId,NotifiedDateTime,Status", "UserId,TenantId,ReadDateTime"], indexes); // the first is the foreign-key index EF adds
        Assert.NotNull(user.GetQueryFilter());
        Assert.NotNull(context.Model.FindEntityType(typeof(NotificationMessage))!.GetQueryFilter());
    }

    [Fact]
    public void ApplyWebStreamNotifications_ReturnsTheModelBuilder()
    {
        var builder = new ModelBuilder();

        Assert.Same(builder, builder.ApplyWebStreamNotifications());
        Assert.Throws<ArgumentNullException>(() => ((ModelBuilder)null!).ApplyWebStreamNotifications());
    }

    [Fact]
    public void NotificationMessage_EditedMessage_Saved()
    {
        using var database = new SqliteFixture();
        var id = Guid.NewGuid();
        using (var writer = database.CreateContext())
        {
            writer.Add(new NotificationMessage { Id = id, EventName = "e", Message = new { Text = "first" } });
            writer.SaveChanges();
        }

        using (var editor = database.CreateContext())
        {
            var row = editor.Set<NotificationMessage>().Single();
            var edited = (JsonElement)row.Message;
            row.Message = new { Text = "second", Previous = edited.GetProperty("Text").GetString() };
            editor.SaveChanges();
        }

        using var reader = database.CreateContext();
        var stored = (JsonElement)reader.Set<NotificationMessage>().Single(m => m.Id == id).Message;
        Assert.Equal("second", stored.GetProperty("Text").GetString());
        Assert.Equal("first", stored.GetProperty("Previous").GetString());
    }

    [Fact]
    public void NotificationMessage_ExtraProperties_RoundTrip_AndDefaultToAnEmptyBag()
    {
        using var database = new SqliteFixture();
        var id = Guid.NewGuid();
        using (var writer = database.CreateContext())
        {
            writer.Add(new NotificationMessage { Id = id, EventName = "e", Message = "m", ExtraProperties = new Dictionary<string, object?> { ["k"] = "v" } });
            writer.Add(new NotificationUser { NotificationMessageId = id, UserId = "u", TenantId = "t" });
            writer.SaveChanges();
        }

        using var reader = database.CreateContext();
        Assert.Single(reader.Set<NotificationMessage>().Single().ExtraProperties);
        Assert.Empty(reader.Set<NotificationUser>().Single().ExtraProperties);
    }

    [Fact]
    public async Task UserRepository_ReadsByUserAndNotification_ScopedByTenant_WithTheMessageLoaded()
    {
        using var host = new NotificationHost();
        var mine = host.Seed(Alice);
        host.Seed(Bob);
        host.Seed(AliceOtherTenant);
        using var scope = host.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<INotificationUserRepository>();

        var rows = await repository.GetByUserIdAsync(Alice);
        var row = await repository.GetByUserIdAndNotificationIdAsync(Alice, mine);

        Assert.Single(rows);
        Assert.Single(repository.GetByUserId(Alice));
        Assert.Equal("SendNotification", rows[0].NotificationMessage.EventName);
        Assert.NotNull(row);
        Assert.NotNull(repository.GetByUserIdAndNotificationId(Alice, mine));
        Assert.Null(await repository.GetByUserIdAndNotificationIdAsync(Bob, mine));
        Assert.Null(await repository.GetByUserIdAndNotificationIdAsync(AliceOtherTenant, mine));
        Assert.Null(repository.GetByUserIdAndNotificationId(AliceOtherTenant, mine));
        Assert.NotNull(await repository.GetByUserIdAndUserNotificationId(Alice, row!.Id, CancellationToken.None));
        Assert.NotNull(repository.GetByUserIdAndUserNotificationId(Alice, row.Id));
        Assert.Null(await repository.GetByUserIdAndUserNotificationId(Bob, row.Id, CancellationToken.None));
        Assert.Null(repository.GetByUserIdAndUserNotificationId(Bob, row.Id));
    }

    [Fact]
    public async Task MessageRepository_GetByUserId_ReturnsTheMessagesOfTheUser()
    {
        using var host = new NotificationHost();
        var mine = host.Seed(Alice);
        host.Seed(Bob);
        using var scope = host.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<INotificationRepository>();

        Assert.Equal(mine, Assert.Single(repository.GetByUserId(Alice)).Id);
        Assert.Equal(mine, Assert.Single(await repository.GetByUserIdAsync(Alice)).Id);
        Assert.Empty(await repository.GetByUserIdAsync(AliceOtherTenant));
    }

    [Fact]
    public async Task ReadAll_BulkUpdate_RunsOnRelationalProvider()
    {
        using var host = new NotificationHost();
        host.Seed(Alice);
        host.Seed(Alice);
        host.Seed(Bob);
        host.Seed(AliceOtherTenant);
        var readAt = new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);
        using var scope = host.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<INotificationUserRepository>();

        await repository.UpdateAllUnreadNotificationsAsync(Alice, NotificationUserStatus.Read, readAt, CancellationToken.None);

        using var reader = host.Fresh();
        var mine = reader.Set<NotificationUser>().Where(u => u.UserId == "alice" && u.TenantId == "t1").ToList();
        Assert.All(mine, u => Assert.Equal(NotificationUserStatus.Read, u.Status));
        Assert.All(mine, u => Assert.Equal(readAt, u.ReadDateTime));
        Assert.Equal(2, mine.Count);
        Assert.All(reader.Set<NotificationUser>().Where(u => u.UserId != "alice" || u.TenantId != "t1"), u => Assert.Equal(NotificationUserStatus.Unread, u.Status));
    }

    [Fact]
    public void ReadAll_Sync_UpdatesOnlyTheUsersUnreadRows()
    {
        using var host = new NotificationHost();
        var first = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        host.Seed(Alice, status: NotificationUserStatus.Read, read: first);
        host.Seed(Alice);
        using var scope = host.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<INotificationUserRepository>();
        var later = first.AddDays(5);

        repository.UpdateAllUnreadNotifications(Alice, NotificationUserStatus.Read, later);

        using var reader = host.Fresh();
        Assert.Equal([first, later], reader.Set<NotificationUser>().Select(u => u.ReadDateTime!.Value).ToList().Order());
    }

    [Fact]
    public async Task ReadAll_OverloadWithoutToken_Works()
    {
        using var host = new NotificationHost();
        host.Seed(Alice);
        using var scope = host.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<INotificationUserRepository>();

        await repository.UpdateAllUnreadNotificationsAsync(Alice, NotificationUserStatus.Read, DateTime.UtcNow);

        using var reader = host.Fresh();
        Assert.Equal(NotificationUserStatus.Read, reader.Set<NotificationUser>().Single().Status);
    }

    [Fact]
    public async Task UserRepository_PageList_PagesOrdersAndScopes()
    {
        using var host = new NotificationHost();
        for (var day = 1; day <= 5; day++)
        {
            host.Seed(Alice, $"e{day}", notified: new DateTime(2026, 12, day, 0, 0, 0, DateTimeKind.Utc));
        }

        host.Seed(Bob);
        using var scope = host.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<INotificationUserRepository>();
        List<Expression<Func<NotificationUser, bool>>> criteria = [u => u.UserId == "alice" && u.TenantId == "t1"];

        var page = await repository.GetPageListAsync(criteria, "NotifiedDateTime", true, 2, 2);
        var sync = repository.GetPageList(criteria, "NotificationMessage.EventName", false, 3, 1);

        Assert.Equal(5, page.TotalItems);
        Assert.Equal(["e3", "e2"], page.Items.Select(u => u.NotificationMessage.EventName));
        Assert.Equal(["e1", "e2", "e3"], sync.Items.Select(u => u.NotificationMessage.EventName));
        await Assert.ThrowsAsync<ArgumentException>(() => repository.GetPageListAsync(NoCriteria, "NoSuchColumn", false, 5, 1));
    }

    [Fact]
    public async Task MessageRepository_PageList_PagesAndOrders()
    {
        using var host = new NotificationHost();
        host.Seed(Alice, "b");
        host.Seed(Alice, "a");
        using var scope = host.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<INotificationRepository>();
        List<Expression<Func<NotificationMessage, bool>>> none = [];

        var page = await repository.GetPageListAsync(none, "EventName", false, 10, 1);
        var sync = repository.GetPageList(none, "EventName", true, 10, 1);

        Assert.Equal(["a", "b"], page.Items.Select(m => m.EventName));
        Assert.Equal(["b", "a"], sync.Items.Select(m => m.EventName));
    }

    [Fact]
    public async Task NullTenantSender_EmptyTenantReader_Sees()
    {
        using var host = new NotificationHost();
        using (var scope = host.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ISendNotification>().SendNotification(UserIdData.From("u1", null), "hello");
        }

        using var readScope = host.CreateScope();
        var page = await readScope.ServiceProvider.GetRequiredService<INotificationServices<UserIdData>>().GetUserNotifications(
            UserIdData.From("u1", string.Empty),
            new TabTabGo.WebStream.Notification.Module.UserNotificationFilter(),
            new TabTabGo.Core.ViewModels.PagingOptionRequest { Page = 1, PageSize = 10 });

        Assert.Equal(1, page.TotalItems);
    }

    [Fact]
    public async Task SendNotification_EndToEnd_PersistsOnceThenDeliversToTheDistinctUsers()
    {
        using var host = new NotificationHost();
        using var scope = host.CreateScope();

        await scope.ServiceProvider.GetRequiredService<ISendNotification>().SendNotification([Alice, Bob, Alice], new { Text = "hi" });

        using var reader = host.Fresh();
        Assert.Single(reader.Set<NotificationMessage>());
        Assert.Equal(["alice", "bob"], reader.Set<NotificationUser>().Select(u => u.UserId).ToList().Order());
        var delivery = scope.ServiceProvider.GetRequiredService<Delivery>();
        Assert.Single(delivery.Calls);
    }

    [Fact]
    public async Task ReadNotification_IsSavedByTheCaller_AndFirstReadTimeIsKept()
    {
        using var host = new NotificationHost();
        var id = host.Seed(Alice);
        using var scope = host.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<INotificationServices<UserIdData>>();
        var repository = scope.ServiceProvider.GetRequiredService<INotificationUserRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<INotificationUnitOfWork>();

        var row = (await repository.GetByUserIdAndNotificationIdAsync(Alice, id))!;
        await service.ReadNotification(row);
        await unitOfWork.SaveChangesAsync();
        var firstRead = row.ReadDateTime;
        await service.ReadNotification(row);
        await unitOfWork.SaveChangesAsync();

        using var reader = host.Fresh();
        var stored = reader.Set<NotificationUser>().Single();
        Assert.Equal(NotificationUserStatus.Read, stored.Status);
        Assert.Equal(firstRead, stored.ReadDateTime);
    }

    [Fact]
    public void Model_ExtraPropertiesHaveAComparer_NoWarning10620()
    {
        using var database = new TabTabGo.WebStream.TestKit.SqliteFixture();

        Assert.Empty(database.ModelWarnings(10620));
    }

    [Fact]
    public void ExtraProperties_ChangedInPlace_IsSaved()
    {
        using var database = new TabTabGo.WebStream.TestKit.SqliteFixture();
        var id = Guid.NewGuid();
        using (var writer = database.CreateContext())
        {
            writer.Add(new NotificationMessage { Id = id, EventName = "e", Message = "m", ExtraProperties = new Dictionary<string, object?> { ["a"] = "1" } });
            writer.SaveChanges();
        }

        using (var editor = database.CreateContext())
        {
            var message = editor.Set<NotificationMessage>().Single(m => m.Id == id);
            message.ExtraProperties["a"] = "2";
            message.ExtraProperties["b"] = "3";
            Assert.Equal(1, editor.SaveChanges());
        }

        using var reader = database.CreateContext();
        var stored = reader.Set<NotificationMessage>().Single(m => m.Id == id).ExtraProperties;
        Assert.Equal("2", stored["a"]?.ToString());
        Assert.Equal("3", stored["b"]?.ToString());
    }
}
