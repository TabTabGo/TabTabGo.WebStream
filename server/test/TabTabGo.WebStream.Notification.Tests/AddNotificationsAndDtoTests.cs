using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.DTOs;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Entities.Enums;
using TabTabGo.WebStream.Notification.Module;
using TabTabGo.WebStream.Notification.Repository;
using TabTabGo.WebStream.Notification.Services;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.Notification.Tests;

public class AddNotificationsAndDtoTests
{
    private sealed class NoDelivery : RecordingPushEvent;

    private static IServiceCollection Core(Action<NotificationOptions>? configure = null, IConfiguration? section = null, bool store = false)
    {
        var services = new ServiceCollection();
        var web = section is null ? services.AddWebStream() : services.AddWebStream(section);
        web.AddPushEvent<NoDelivery>().AddNotifications(configure);
        if (store)
        {
            services.AddSingleton(Mock.Of<INotificationRepository>());
            services.AddSingleton(Mock.Of<INotificationUserRepository>());
            services.AddSingleton(Mock.Of<INotificationUnitOfWork>());
        }

        return services;
    }

    [Fact]
    public void AddNotifications_RegistersTheServicesOnce_AndReturnsTheStoreBuilder()
    {
        var services = new ServiceCollection();
        var web = services.AddWebStream();

        var builder = web.AddNotifications();
        web.AddNotifications();

        Assert.Same(web, builder.WebStream);
        Assert.Same(services, builder.Services);
        var inbox = Assert.Single(services, d => d.ServiceType == typeof(INotificationServices<UserIdData>));
        var send = Assert.Single(services, d => d.ServiceType == typeof(ISendNotification));
        Assert.Equal(ServiceLifetime.Scoped, inbox.Lifetime);
        Assert.Equal(ServiceLifetime.Scoped, send.Lifetime);
        Assert.Single(services, d => d.ServiceType == typeof(IValidateOptions<NotificationOptions>));
    }

    [Fact]
    public void NotificationOptions_Defaults()
    {
        var options = new NotificationOptions();

        Assert.Equal("Notifications", NotificationOptions.SectionName);
        Assert.Equal(100, options.MaxPageSize);
        Assert.Equal(20, options.DefaultPageSize);
        Assert.Null(options.AuthorizationPolicy);
    }

    [Fact]
    public void AddNotifications_BindsTheSubSection_CodeWins()
    {
        var section = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Notifications:MaxPageSize"] = "50",
                ["Notifications:DefaultPageSize"] = "10",
                ["Notifications:AuthorizationPolicy"] = "inbox",
            })
            .Build();
        using var provider = Core(o => o.DefaultPageSize = 5, section, store: true).BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<NotificationOptions>>().Value;

        Assert.Equal(50, options.MaxPageSize);
        Assert.Equal(5, options.DefaultPageSize);
        Assert.Equal("inbox", options.AuthorizationPolicy);
    }

    [Fact]
    public void NoStore_FailsAtStartNamingUseEntityFrameworkCore()
    {
        using var provider = Core().BuildServiceProvider();

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains("UseEntityFrameworkCore<TContext>()", string.Join(' ', failure.Failures));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(10, 0)]
    [InlineData(10, 11)]
    public void InvalidPageSizes_FailAtStart(int max, int defaultSize)
    {
        using var provider = Core(o =>
        {
            o.MaxPageSize = max;
            o.DefaultPageSize = defaultSize;
        }, store: true).BuildServiceProvider();

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains("PageSize", string.Join(' ', failure.Failures));
    }

    [Fact]
    public void WithAStore_Passes()
    {
        using var provider = Core(store: true).BuildServiceProvider();

        provider.GetRequiredService<IStartupValidator>().Validate();
    }

    [Fact]
    public void AddNotifications_NullBuilder_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ((IWebStreamBuilder)null!).AddNotifications());
    }

    [Fact]
    public void UserNotificationFilter_HoldsItsFields()
    {
        var filter = new UserNotificationFilter { Q = "q", Status = "Read", EventsNames = "a|b", NotifiedDateTimeRangeStart = DateTime.UnixEpoch };

        Assert.Equal("q", filter.Q);
        Assert.Equal("Read", filter.Status);
        Assert.Equal("a|b", filter.EventsNames);
        Assert.Equal(DateTime.UnixEpoch, filter.NotifiedDateTimeRangeStart);
        Assert.Null(new UserNotificationFilter().Q);
    }

    [Fact]
    public void Dto_FromMessage_UsesTheNotifiedTimeForTheDates()
    {
        var notified = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
        var message = new NotificationMessage { Id = Guid.NewGuid(), Message = "m", EventName = "SendNotification" };

        var dto = NotificationMessageDto.Map(message, notified, "system");

        Assert.Equal(message.Id, dto.Id);
        Assert.Equal(NotificationUserStatus.Unread, dto.Status);
        Assert.Equal(notified, dto.NotifiedDateTime);
        Assert.Equal(new DateTimeOffset(notified), dto.CreatedDate);
        Assert.Equal("system", dto.CreatedBy);
        Assert.Equal("m", dto.Message);
    }

    [Fact]
    public void Dto_FromUser_CopiesTheMessageDetails()
    {
        var message = new NotificationMessage { Id = Guid.NewGuid(), Message = "m", EventName = "SendNotification", CreatedBy = "sys", UpdatedBy = "sys" };
        var user = new NotificationUser
        {
            Status = NotificationUserStatus.Read,
            ReadDateTime = DateTime.UnixEpoch,
            NotifiedDateTime = DateTime.UnixEpoch,
            NotificationMessage = message,
        };

        var dto = NotificationMessageDto.Map(user);

        Assert.Equal(message.Id, dto.Id);
        Assert.Equal("SendNotification", dto.EventName);
        Assert.Equal(NotificationUserStatus.Read, dto.Status);
        Assert.Equal(DateTime.UnixEpoch, dto.ReadDateTime);
        Assert.Equal("sys", dto.CreatedBy);
    }

    [Fact]
    public void Dto_FromUserWithoutMessage_Throws()
    {
        var user = new NotificationUser { NotificationMessage = null! };

        Assert.Throws<ArgumentException>(() => NotificationMessageDto.Map(user));
    }

    [Fact]
    public void Dto_Status_SerialisesAsAStringWithSystemTextJsonAndNewtonsoft()
    {
        var dto = new NotificationMessageDto(new NotificationUser
        {
            Status = NotificationUserStatus.Read,
            NotificationMessage = new NotificationMessage { Message = "m", EventName = "e" },
        });

        Assert.Contains("\"Status\":\"Read\"", JsonSerializer.Serialize(dto));
        Assert.Contains("\"Status\": \"Read\"", Newtonsoft.Json.JsonConvert.SerializeObject(dto, Newtonsoft.Json.Formatting.Indented));
    }
}
