using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Repository;
using TabTabGo.WebStream.Notification.Services;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.Notification.EFCore.Tests;

public class UseEntityFrameworkCoreTests
{
    private sealed class BareContext(DbContextOptions<BareContext> options) : DbContext(options);

    private static ServiceProvider Provider<TContext>(Action<IServiceCollection>? more = null)
        where TContext : DbContext
    {
        var services = new ServiceCollection();
        services.AddDbContext<TContext>(o => o.UseSqlite("DataSource=:memory:"));
        more?.Invoke(services);
        services.AddWebStream().AddPushEvent<Delivery>().AddNotifications().UseEntityFrameworkCore<TContext>();
        return services.BuildServiceProvider();
    }

    [Fact]
    public void UseEntityFrameworkCore_ResolvesTContext_NotBaseDbContext()
    {
        using var host = new NotificationHost(); // only TestWebStreamDbContext is registered, no DbContext registration

        using var scope = host.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<INotificationRepository>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<INotificationUserRepository>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<INotificationUnitOfWork>());
        Assert.Null(scope.ServiceProvider.GetService<DbContext>());
    }

    [Fact]
    public void UseEntityFrameworkCore_MissingContext_FailsAtStart()
    {
        var services = new ServiceCollection();
        services.AddWebStream().AddPushEvent<Delivery>().AddNotifications().UseEntityFrameworkCore<TestWebStreamDbContext>();
        using var provider = services.BuildServiceProvider();

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains(nameof(TestWebStreamDbContext), string.Join(' ', failure.Failures));
    }

    [Fact]
    public void UseEntityFrameworkCore_ReturnsTheParentBuilder_AndGuardsNull()
    {
        var web = new ServiceCollection().AddWebStream();

        var returned = web.AddNotifications().UseEntityFrameworkCore<TestWebStreamDbContext>();

        Assert.Same(web, returned);
        Assert.Throws<ArgumentNullException>(() => ((IWebStreamNotificationsBuilder)null!).UseEntityFrameworkCore<TestWebStreamDbContext>());
    }

    [Fact]
    public void UseEntityFrameworkCore_HostRepositoryKept()
    {
        var own = Mock.Of<INotificationUserRepository>();
        using var host = new NotificationHost(before: (services, _) => services.AddScoped<INotificationUserRepository>(_ => own));

        using var scope = host.CreateScope();

        Assert.Same(own, scope.ServiceProvider.GetRequiredService<INotificationUserRepository>());
        Assert.IsNotType<Mock<INotificationRepository>>(scope.ServiceProvider.GetRequiredService<INotificationRepository>());
    }

    [Fact]
    public void UseEntityFrameworkCore_CalledTwice_RegistersOnce()
    {
        var services = new ServiceCollection();
        var store = services.AddWebStream().AddNotifications();

        store.UseEntityFrameworkCore<TestWebStreamDbContext>();
        store.UseEntityFrameworkCore<TestWebStreamDbContext>();

        Assert.Single(services, d => d.ServiceType == typeof(INotificationRepository));
        Assert.Single(services, d => d.ServiceType == typeof(INotificationUserRepository));
        Assert.Single(services, d => d.ServiceType == typeof(INotificationUnitOfWork));
        Assert.Equal(1, services.Count(d => d.ServiceType == typeof(IValidateOptions<NotificationOptions>) && d.ImplementationType!.IsGenericType));
    }

    [Fact]
    public void FullHost_ValidatesAtStart_AndNeedsNoHostUnitOfWork()
    {
        using var host = new NotificationHost();
        using var scope = host.CreateScope();

        scope.ServiceProvider.GetRequiredService<IStartupValidator>().Validate();
    }

    [Fact]
    public void ContextWithoutTheMapping_FailsAtStart_NamingApplyWebStreamNotifications()
    {
        using var provider = Provider<BareContext>();

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains("ApplyWebStreamNotifications()", string.Join(' ', failure.Failures));
    }

    [Fact]
    public void ContextThatCannotBeCreatedAtStart_SkipsTheMappingCheck()
    {
        // a database that is down at start must not block start-up (R-20); the first use reports it
        using var provider = Provider<TestWebStreamDbContext>(services =>
            services.AddScoped<TestWebStreamDbContext>(_ => throw new InvalidOperationException("database down")));

        provider.GetRequiredService<IStartupValidator>().Validate();
    }

    [Fact]
    public async Task SaveBoundary_SavesAndCommitsThroughTheContext()
    {
        using var host = new NotificationHost();
        using var scope = host.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<TestWebStreamDbContext>();
        var port = scope.ServiceProvider.GetRequiredService<INotificationUnitOfWork>();

        port.SaveChanges();
        await port.BeginTransactionAsync();
        context.Add(new NotificationMessage { Id = Guid.NewGuid(), EventName = "e", Message = "m" });
        await port.SaveChangesAsync();
        await port.CommitAsync();

        using var reader = host.Fresh();
        Assert.Single(reader.Set<NotificationMessage>());
    }

    [Fact]
    public async Task SaveBoundary_Rollback_DiscardsTheWork()
    {
        using var host = new NotificationHost();
        using var scope = host.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<TestWebStreamDbContext>();
        var port = scope.ServiceProvider.GetRequiredService<INotificationUnitOfWork>();

        await port.BeginTransactionAsync();
        context.Add(new NotificationMessage { Id = Guid.NewGuid(), EventName = "e", Message = "m" });
        await port.SaveChangesAsync();
        await port.RollbackAsync();
        await port.RollbackAsync(); // nothing open: no-op

        using var reader = host.Fresh();
        Assert.Empty(reader.Set<NotificationMessage>());
    }

    [Fact]
    public async Task SaveBoundary_TransactionMisuse_Throws()
    {
        using var host = new NotificationHost();
        using var scope = host.CreateScope();
        var port = scope.ServiceProvider.GetRequiredService<INotificationUnitOfWork>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => port.CommitAsync());
        await port.BeginTransactionAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => port.BeginTransactionAsync());
        await port.RollbackAsync();
    }

    [Fact]
    public async Task SaveBoundary_JoinsATransactionThatIsAlreadyOpen_AndLeavesTheEndToItsOwner()
    {
        using var host = new NotificationHost();
        using var scope = host.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<TestWebStreamDbContext>();
        var port = scope.ServiceProvider.GetRequiredService<INotificationUnitOfWork>();
        await using var outer = await context.Database.BeginTransactionAsync();

        await port.BeginTransactionAsync();
        context.Add(new NotificationMessage { Id = Guid.NewGuid(), EventName = "e", Message = "m" });
        await port.CommitAsync();

        Assert.Same(outer, context.Database.CurrentTransaction);
        await outer.RollbackAsync();
        using var reader = host.Fresh();
        Assert.Empty(reader.Set<NotificationMessage>());
    }

    [Fact]
    public async Task SaveBoundary_JoinedRollback_DoesNotEndTheOuterTransaction()
    {
        using var host = new NotificationHost();
        using var scope = host.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<TestWebStreamDbContext>();
        var port = scope.ServiceProvider.GetRequiredService<INotificationUnitOfWork>();
        await using var outer = await context.Database.BeginTransactionAsync();

        await port.BeginTransactionAsync();
        await port.RollbackAsync();
        context.Add(new NotificationMessage { Id = Guid.NewGuid(), EventName = "e", Message = "m" });
        await context.SaveChangesAsync();

        Assert.Same(outer, context.Database.CurrentTransaction);
        await outer.CommitAsync();
        using var reader = host.Fresh();
        Assert.Single(reader.Set<NotificationMessage>());
    }

    [Fact]
    public async Task SaveBoundary_BeginTwiceOnAJoinedTransaction_Throws()
    {
        using var host = new NotificationHost();
        using var scope = host.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<TestWebStreamDbContext>();
        var port = scope.ServiceProvider.GetRequiredService<INotificationUnitOfWork>();
        await using var outer = await context.Database.BeginTransactionAsync();

        await port.BeginTransactionAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => port.BeginTransactionAsync());
    }
}
