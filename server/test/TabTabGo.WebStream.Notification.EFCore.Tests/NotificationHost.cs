using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Entities.Enums;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.Notification.EFCore.Tests;

/// <summary>A delivery target for the host under test.</summary>
public sealed class Delivery : RecordingPushEvent;

/// <summary>A host with WebStream, notifications on EF Core and the test context over one in-memory SQLite database.</summary>
public sealed class NotificationHost : IDisposable
{
    private readonly SqliteFixture _database = new();
    private readonly ServiceProvider _provider;

    public NotificationHost(Action<IServiceCollection, SqliteFixture>? before = null, Action<NotificationOptions>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddDbContext<TestWebStreamDbContext>(o => o.UseSqlite(_database.Connection));
        before?.Invoke(services, _database);
        services.AddWebStream()
            .AddPushEvent<Delivery>()
            .AddNotifications(configure)
            .UseEntityFrameworkCore<TestWebStreamDbContext>();
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    public SqliteFixture Database => _database;

    public IServiceScope CreateScope() => _provider.CreateScope();

    public TestWebStreamDbContext Fresh() => _database.CreateContext();

    /// <summary>Stores one notification for one user and returns the message id.</summary>
    public Guid Seed(UserIdData user, string eventName = "SendNotification", NotificationUserStatus status = NotificationUserStatus.Unread,
        DateTime? notified = null, DateTime? read = null, object? message = null)
    {
        using var context = Fresh();
        var notification = new NotificationMessage { Id = Guid.NewGuid(), EventName = eventName, Message = message ?? "body" };
        context.Add(notification);
        context.Add(new NotificationUser
        {
            NotificationMessageId = notification.Id,
            UserId = user.UserId,
            TenantId = user.TenantId,
            Status = status,
            NotifiedDateTime = notified ?? DateTime.UtcNow,
            ReadDateTime = read,
        });
        context.SaveChanges();
        return notification.Id;
    }

    public void Dispose()
    {
        _provider.Dispose();
        _database.Dispose();
    }
}
