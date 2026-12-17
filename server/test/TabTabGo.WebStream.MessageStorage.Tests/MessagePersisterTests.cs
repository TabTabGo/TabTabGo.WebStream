using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moq;
using TabTabGo.Core.Data;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.MessageStorage.Repository;
using TabTabGo.WebStream.MessageStorage.Services;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.MessageStorage.Tests;

public class MessagePersisterTests
{
    private static readonly UserIdData Alice = UserIdData.From("alice", "t1");
    private static readonly UserIdData Bob = UserIdData.From("bob", "t1");
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 30, 0, TimeSpan.Zero);

    private readonly Mock<IUserConnections> _connections = new();
    private readonly Mock<IMessageRepository> _messages = new();
    private readonly Mock<IUserStreamStorageMessageRepository> _recipients = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly List<UserWebStreamStorageMessage> _insertedRecipients = [];
    private readonly List<WebStreamStorageMessage> _insertedMessages = [];

    public MessagePersisterTests()
    {
        _recipients.Setup(r => r.InsertAsync(It.IsAny<UserWebStreamStorageMessage>(), It.IsAny<CancellationToken>()))
            .Callback<UserWebStreamStorageMessage, CancellationToken>((u, _) => _insertedRecipients.Add(u))
            .ReturnsAsync((UserWebStreamStorageMessage u, CancellationToken _) => u);
        _messages.Setup(m => m.InsertIfMissingAsync(It.IsAny<WebStreamStorageMessage>(), It.IsAny<CancellationToken>()))
            .Callback<WebStreamStorageMessage, CancellationToken>((m, _) => _insertedMessages.Add(m))
            .Returns(Task.CompletedTask);
    }

    private MessagePersister Persister(bool persist)
    {
        var services = new ServiceCollection();
        services.AddSingleton(_connections.Object);
        services.AddSingleton(_messages.Object);
        services.AddSingleton(_recipients.Object);
        services.AddSingleton(_unitOfWork.Object);
        return new MessagePersister(
            Options.Create(new MessageStorageOptions { PersistMessages = persist }),
            services.BuildServiceProvider(),
            new FakeTimeProvider(Now));
    }

    [Fact]
    public async Task PersistMessagesOff_DoesNothingAndNeedsNoStore()
    {
        var persister = new MessagePersister(
            Options.Create(new MessageStorageOptions()),
            new ServiceCollection().BuildServiceProvider(),
            TimeProvider.System);
        var message = new WebStreamMessage("e", 1);

        await persister.PushAsync("c1", message);
        await persister.PushAsync(["c1"], message);
        await persister.PushToUserAsync(Alice, message);
        await persister.PushToUserAsync([Alice], message);
    }

    [Fact]
    public async Task Persister_PushToUsers_StoresTheMessageOnceAndEachRecipientOnce()
    {
        var message = new WebStreamMessage("invoice.paid", "body");
        using var source = new CancellationTokenSource();

        await Persister(true).PushToUserAsync([Alice, Bob, Alice], message, source.Token);

        var stored = Assert.Single(_insertedMessages);
        Assert.Equal(message.Id, stored.Id);
        Assert.Equal("invoice.paid", stored.EventName);
        Assert.Equal("body", stored.Message);
        Assert.Equal(Direction.Out, stored.MessageDirection);
        Assert.Equal(2, _insertedRecipients.Count);
        Assert.All(_insertedRecipients, r => Assert.Equal(message.Id, r.MessageId));
        Assert.All(_insertedRecipients, r => Assert.Equal(Now.UtcDateTime, r.SentDate));
        Assert.Equal(["alice", "bob"], _insertedRecipients.Select(r => r.UserId));
        _unitOfWork.Verify(u => u.SaveChangesAsync(source.Token), Times.Once);
    }

    [Fact]
    public async Task Persister_PushToOneUser_StoresOneRecipient()
    {
        await Persister(true).PushToUserAsync(Alice, new WebStreamMessage("e", null));

        Assert.Equal("alice", Assert.Single(_insertedRecipients).UserId);
    }

    [Fact]
    public async Task Persister_PushByConnections_ResolvesTheUsersFirst()
    {
        _connections.Setup(c => c.GetUsersIdsByConnectionIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Alice]);
        _connections.Setup(c => c.GetUserIdByConnectionIdAsync("b1", It.IsAny<CancellationToken>())).ReturnsAsync(Bob);
        _connections.Setup(c => c.GetUserIdByConnectionIdAsync("gone", It.IsAny<CancellationToken>())).ReturnsAsync((UserIdData?)null);
        var persister = Persister(true);

        await persister.PushAsync(["a1"], new WebStreamMessage("e", null));
        await persister.PushAsync("b1", new WebStreamMessage("e", null));
        await persister.PushAsync("gone", new WebStreamMessage("e", null));

        Assert.Equal(["alice", "bob"], _insertedRecipients.Select(r => r.UserId));
    }

    [Fact]
    public async Task Persister_NoRecipients_StoresNothing()
    {
        await Persister(true).PushToUserAsync(Array.Empty<UserIdData>(), new WebStreamMessage("e", null));

        Assert.Empty(_insertedMessages);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Persister_PushByConnection_DeliversOnceToThatConnectionOnly()
    {
        // the legacy PushToStorageOnSuccess pushed again to every connection of the user (WS-43); the origin step never delivers
        var services = new ServiceCollection();
        var target = new RecordingTarget();
        var rows = new Mock<IUserConnectionRepository>();
        rows.Setup(r => r.GetByConnectionIdAsync("a1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserConnection { ConnectionId = "a1", UserId = "alice", TenantId = "t1" });
        services.AddSingleton(rows.Object);
        services.AddSingleton(_messages.Object);
        services.AddSingleton(_recipients.Object);
        services.AddSingleton(_unitOfWork.Object);
        services.AddSingleton(target);
        services.AddWebStream().AddPushEvent<RecordingTarget>().AddMessageStorage(o => o.PersistMessages = true);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IPushEvent>().PushAsync("a1", new WebStreamMessage("e", null));

        Assert.Equal(["PushAsync"], target.Calls);
        Assert.Equal("alice", Assert.Single(_insertedRecipients).UserId);
    }

    private sealed class RecordingTarget : IPushEvent
    {
        public List<string> Calls { get; } = [];

        public Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
            Record(nameof(PushAsync));

        public Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
            Record(nameof(PushAsync));

        public Task PushToUserAsync(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
            Record(nameof(PushToUserAsync));

        public Task PushToUserAsync(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
            Record(nameof(PushToUserAsync));

        private Task Record(string call)
        {
            Calls.Add(call);
            return Task.CompletedTask;
        }
    }
}
