using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using TabTabGo.Core.Data;
using TabTabGo.WebStream.MessageStorage.Repository;
using TabTabGo.WebStream.MessageStorage.Services;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Tests;

public class UseEntityFrameworkCoreTests
{
    [Fact]
    public void UseEntityFrameworkCore_ResolvesTContext_NotBaseDbContext()
    {
        using var host = new StorageHost(); // only TestWebStreamDbContext is registered, there is no DbContext registration

        using var scope = host.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IUserConnectionRepository>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IMessageRepository>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IUserStreamStorageMessageRepository>());
        Assert.Null(scope.ServiceProvider.GetService<DbContext>());
    }

    [Fact]
    public void UseEntityFrameworkCore_MissingContext_FailsAtStart()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Mock.Of<IUnitOfWork>());
        services.AddWebStream().AddPushEvent<Delivery>().AddMessageStorage().UseEntityFrameworkCore<TestWebStreamDbContext>();
        using var provider = services.BuildServiceProvider();

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains(nameof(TestWebStreamDbContext), string.Join(' ', failure.Failures));
    }

    [Fact]
    public void UseEntityFrameworkCore_ReturnsTheParentBuilder()
    {
        var services = new ServiceCollection();
        var web = services.AddWebStream();

        var returned = web.AddMessageStorage().UseEntityFrameworkCore<TestWebStreamDbContext>();

        Assert.Same(web, returned);
        Assert.Throws<ArgumentNullException>(() => ((IWebStreamMessageStorageBuilder)null!).UseEntityFrameworkCore<TestWebStreamDbContext>());
    }

    [Fact]
    public void UseEntityFrameworkCore_HostRepositoryKept()
    {
        var own = Mock.Of<IUserConnectionRepository>();
        using var host = new StorageHost(before: (services, _) => services.AddScoped<IUserConnectionRepository>(_ => own));

        using var scope = host.CreateScope();

        Assert.Same(own, scope.ServiceProvider.GetRequiredService<IUserConnectionRepository>());
        Assert.IsNotType<Mock<IUserConnectionRepository>>(scope.ServiceProvider.GetRequiredService<IMessageRepository>());
    }

    [Fact]
    public void UseEntityFrameworkCore_CalledTwice_RegistersOnce()
    {
        var services = new ServiceCollection();
        var storage = services.AddWebStream().AddMessageStorage();

        storage.UseEntityFrameworkCore<TestWebStreamDbContext>();
        storage.UseEntityFrameworkCore<TestWebStreamDbContext>();

        Assert.Single(services, d => d.ServiceType == typeof(IUserConnectionRepository));
        Assert.Single(services, d => d.ServiceType == typeof(IMessageRepository));
        Assert.Single(services, d => d.ServiceType == typeof(IUserStreamStorageMessageRepository));
        Assert.Equal(1, services.Count(d => d.ServiceType == typeof(IValidateOptions<MessageStorageOptions>)
                                            && d.ImplementationType!.IsGenericType));
    }

    [Fact]
    public void FullHost_ValidatesAtStart()
    {
        using var host = new StorageHost();
        using var scope = host.CreateScope();

        scope.ServiceProvider.GetRequiredService<IStartupValidator>().Validate();
    }
}
