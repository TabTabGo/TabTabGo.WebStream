using Moq;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.DTOs;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Repository;
using TabTabGo.WebStream.Notification.Services;
using TabTabGo.WebStream.NotificationStorage.Services;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.Notification.Tests;

public class SendNotificationServiceTests
{
    private static readonly UserIdData Alice = UserIdData.From("alice", "t1");
    private static readonly UserIdData Bob = UserIdData.From("bob", "t1");

    private readonly List<string> _journal = [];
    private readonly List<NotificationMessage> _messages = [];
    private readonly List<NotificationUser> _recipients = [];
    private readonly List<WebStreamMessage> _pushed = [];
    private readonly Mock<IPushEvent> _push = new();
    private readonly Mock<INotificationUnitOfWork> _unitOfWork = new();
    private readonly Mock<INotificationRepository> _notifications = new();
    private readonly Mock<INotificationUserRepository> _users = new();

    public SendNotificationServiceTests()
    {
        _notifications.Setup(r => r.InsertAsync(It.IsAny<NotificationMessage>(), It.IsAny<CancellationToken>()))
            .Callback<NotificationMessage, CancellationToken>((m, _) =>
            {
                _journal.Add("insert-message");
                _messages.Add(m);
            })
            .ReturnsAsync((NotificationMessage m, CancellationToken _) => m);
        _users.Setup(r => r.InsertAsync(It.IsAny<NotificationUser>(), It.IsAny<CancellationToken>()))
            .Callback<NotificationUser, CancellationToken>((u, _) =>
            {
                _journal.Add("insert-user");
                _recipients.Add(u);
            })
            .ReturnsAsync((NotificationUser u, CancellationToken _) => u);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _journal.Add("save"))
            .Returns(Task.CompletedTask);
        _push.Setup(p => p.PushToUserAsync(It.IsAny<IEnumerable<UserIdData>>(), It.IsAny<WebStreamMessage>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<UserIdData>, WebStreamMessage, CancellationToken>((_, m, _) =>
            {
                _journal.Add("push");
                _pushed.Add(m);
            })
            .Returns(Task.CompletedTask);
        _push.Setup(p => p.PushToUserAsync(It.IsAny<UserIdData>(), It.IsAny<WebStreamMessage>(), It.IsAny<CancellationToken>()))
            .Callback<UserIdData, WebStreamMessage, CancellationToken>((_, m, _) =>
            {
                _journal.Add("push");
                _pushed.Add(m);
            })
            .Returns(Task.CompletedTask);
    }

    private SendNotificationService Service() => new(_push.Object, _unitOfWork.Object, _notifications.Object, _users.Object, new Microsoft.Extensions.Time.Testing.FakeTimeProvider());

    [Fact]
    public async Task SendNotification_PersistsFirstThenPushes()
    {
        await Service().SendNotification([Alice, Bob], new { Text = "hi" });

        Assert.Equal(["insert-message", "insert-user", "insert-user", "save", "push"], _journal);
    }

    [Fact]
    public async Task SendNotification_SaveFails_NoPush()
    {
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db down"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().SendNotification([Alice], "x"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().SendNotification(Alice, "x"));

        Assert.Empty(_pushed);
    }

    [Fact]
    public async Task SendNotification_DuplicateUsers_SingleRow()
    {
        await Service().SendNotification([Alice, Bob, Alice], "x");

        Assert.Equal(["alice", "bob"], _recipients.Select(r => r.UserId));
        Assert.All(_recipients, r => Assert.Equal(_messages.Single().Id, r.NotificationMessageId));
    }

    [Fact]
    public async Task SendNotification_PushesTheSavedMessageIdToTheDistinctRecipients()
    {
        IEnumerable<UserIdData>? targets = null;
        _push.Setup(p => p.PushToUserAsync(It.IsAny<IEnumerable<UserIdData>>(), It.IsAny<WebStreamMessage>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<UserIdData>, WebStreamMessage, CancellationToken>((users, m, _) =>
            {
                targets = users.ToList();
                _pushed.Add(m);
            })
            .Returns(Task.CompletedTask);

        await Service().SendNotification([Alice, Alice, Bob], "payload");

        var message = Assert.Single(_pushed);
        Assert.Equal("SendNotification", message.EventName);
        Assert.Equal(_messages.Single().Id, Assert.IsType<NotificationMessageDto>(message.Data).Id);
        Assert.Equal([Alice, Bob], targets);
        Assert.Equal("SendNotification", _messages.Single().EventName);
        Assert.Equal("payload", _messages.Single().Message);
    }

    [Fact]
    public async Task SendNotification_NoRecipients_DoesNothing()
    {
        await Service().SendNotification(Array.Empty<UserIdData>(), "x");
        await Service().SendNotification((IEnumerable<UserIdData>)null!, "x");

        Assert.Empty(_journal);
    }

    [Fact]
    public async Task SendNotification_OneUser_PersistsThenPushes()
    {
        using var source = new CancellationTokenSource();

        await Service().SendNotification(Alice, "x", source.Token);

        Assert.Equal(["insert-message", "insert-user", "save", "push"], _journal);
        _unitOfWork.Verify(u => u.SaveChangesAsync(source.Token), Times.Once);
        _push.Verify(p => p.PushToUserAsync(Alice, It.IsAny<WebStreamMessage>(), source.Token), Times.Once);
    }

    [Fact]
    public async Task SendNotification_NullUser_DoesNothing()
    {
        await Service().SendNotification((UserIdData)null!, "x");

        Assert.Empty(_journal);
    }

    [Fact]
    public async Task SendNotification_UsesTheInjectedClock()
    {
        var now = new DateTimeOffset(2026, 12, 17, 9, 30, 0, TimeSpan.Zero);
        var service = new SendNotificationService(_push.Object, _unitOfWork.Object, _notifications.Object, _users.Object, new Microsoft.Extensions.Time.Testing.FakeTimeProvider(now));

        await service.SendNotification([Alice, Bob], "x");
        await service.SendNotification(Alice, "y");

        Assert.All(_recipients, r => Assert.Equal(now.UtcDateTime, r.NotifiedDateTime));
        var dto = Assert.IsType<NotificationMessageDto>(_pushed[0].Data);
        Assert.Equal(now.UtcDateTime, dto.NotifiedDateTime);
    }
}
