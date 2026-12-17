using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using TabTabGo.WebStream.MessageStorage.Repository;
using TabTabGo.WebStream.MessageStorage.Services;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.MessageStorage.Tests;

public class AddMessageStorageTests
{
    private static IWebStreamBuilder Core(IServiceCollection services, IConfiguration? section = null)
    {
        services.AddSingleton(Mock.Of<IMessageStorageUnitOfWork>());
        var builder = section is null ? services.AddWebStream() : services.AddWebStream(section);
        return builder.AddPushEvent<NoDelivery>();
    }

    [Fact]
    public void AddMessageStorage_RegistersTheStorageServices_AndReturnsTheStoreBuilder()
    {
        var services = new ServiceCollection();
        var web = Core(services);

        var storage = web.AddMessageStorage();

        Assert.Same(web, storage.WebStream);
        Assert.Same(services, storage.Services);
        Assert.Single(services, d => d.ServiceType == typeof(IUserConnectionMaintenance));
        Assert.Single(services, d => d.ServiceType.Name == "StorageConnectionManager");
        Assert.Single(services, d => d.ServiceType.Name == "StorageUserConnections");
        Assert.Single(services, d => d.ServiceType.Name == "MessagePersister");
    }

    [Fact]
    public void AddMessageStorage_CalledTwice_RegistersOnce()
    {
        var services = new ServiceCollection();
        var web = Core(services);

        web.AddMessageStorage();
        web.AddMessageStorage();

        Assert.Single(services, d => d.ServiceType == typeof(IUserConnectionMaintenance));
        Assert.Single(services, d => d.ServiceType.Name == "MessagePersister");
        Assert.Single(services, d => d.ServiceType == typeof(IValidateOptions<MessageStorageOptions>));
    }

    [Fact]
    public void AddMessageStorage_BindsFromTheSubSection_CodeWins()
    {
        var section = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["MessageStorage:PersistMessages"] = "true" })
            .Build();
        var fromConfig = new ServiceCollection();
        Core(fromConfig, section).AddMessageStorage();
        fromConfig.AddSingleton(Mock.Of<IUserConnectionRepository>());
        fromConfig.AddSingleton(Mock.Of<IMessageRepository>());
        fromConfig.AddSingleton(Mock.Of<IUserStreamStorageMessageRepository>());
        var overridden = new ServiceCollection();
        Core(overridden, section).AddMessageStorage(o => o.PersistMessages = false);
        overridden.AddSingleton(Mock.Of<IUserConnectionRepository>());

        using var first = fromConfig.BuildServiceProvider();
        using var second = overridden.BuildServiceProvider();

        Assert.True(first.GetRequiredService<IOptions<MessageStorageOptions>>().Value.PersistMessages);
        Assert.False(second.GetRequiredService<IOptions<MessageStorageOptions>>().Value.PersistMessages);
        Assert.Equal("MessageStorage", MessageStorageOptions.SectionName);
        Assert.False(new MessageStorageOptions().PersistMessages);
    }

    [Fact]
    public void NoStore_FailsAtStartNamingUseEntityFrameworkCore()
    {
        var services = new ServiceCollection();
        Core(services).AddMessageStorage();
        using var provider = services.BuildServiceProvider();

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains("UseEntityFrameworkCore<TContext>()", string.Join(' ', failure.Failures));
    }

    [Fact]
    public void NoSaveBoundary_FailsAtStart()
    {
        var services = new ServiceCollection();
        services.AddWebStream().AddPushEvent<NoDelivery>().AddMessageStorage();
        services.AddSingleton(Mock.Of<IUserConnectionRepository>()); // a store without the save boundary
        using var provider = services.BuildServiceProvider();

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains("IMessageStorageUnitOfWork", string.Join(' ', failure.Failures));
    }

    [Fact]
    public void PersistMessagesWithoutMessageRepositories_FailsAtStart()
    {
        var services = new ServiceCollection();
        Core(services).AddMessageStorage(o => o.PersistMessages = true);
        services.AddSingleton(Mock.Of<IUserConnectionRepository>());
        using var provider = services.BuildServiceProvider();

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        var text = string.Join(' ', failure.Failures);
        Assert.Contains(nameof(IMessageRepository), text);
        Assert.Contains(nameof(IUserStreamStorageMessageRepository), text);
    }

    [Fact]
    public void WithStoreAndUnitOfWork_Passes()
    {
        var services = new ServiceCollection();
        Core(services).AddMessageStorage();
        services.AddSingleton(Mock.Of<IUserConnectionRepository>());
        using var provider = ServiceCollectionHarness.Build(services);

        provider.GetRequiredService<IStartupValidator>().Validate();
    }

    [Fact]
    public void AddMessageStorage_NullBuilder_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ((IWebStreamBuilder)null!).AddMessageStorage());
    }

    private sealed class NoDelivery : RecordingPushEvent;
}
