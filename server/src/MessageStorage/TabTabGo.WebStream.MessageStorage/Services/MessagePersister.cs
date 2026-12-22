using Microsoft.Extensions.Options;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.MessageStorage.Repository;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.MessageStorage.Services;

/// <summary>
/// Origin step that stores a pushed message and its recipients before the delivery targets run, so a client never receives
/// a message that was not saved. It never delivers. Does nothing unless <see cref="MessageStorageOptions.PersistMessages"/>
/// is set. One recipient row exists per (message, tenant, user): pushing the same message to the same user again adds none.
/// The message repositories are optional parameters because a host that only stores connections registers none; the startup
/// validator guarantees them when <c>PersistMessages</c> is set.
/// </summary>
internal sealed class MessagePersister(
    IOptions<MessageStorageOptions> options,
    IUserConnections userConnections,
    IMessageStorageUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IMessageRepository? messages = null,
    IUserStreamStorageMessageRepository? recipients = null) : IPushEvent
{
    public async Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default)
    {
        if (!options.Value.PersistMessages)
        {
            return;
        }

        var users = await userConnections.GetUsersIdsByConnectionIdsAsync(connectionIds, cancellationToken);
        await Save(users, message, cancellationToken);
    }

    public async Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default)
    {
        if (!options.Value.PersistMessages)
        {
            return;
        }

        var user = await userConnections.GetUserIdByConnectionIdAsync(connectionId, cancellationToken);
        if (user is not null)
        {
            await Save([user], message, cancellationToken);
        }
    }

    public Task PushToUserAsync(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        options.Value.PersistMessages ? Save(userIds, message, cancellationToken) : Task.CompletedTask;

    public Task PushToUserAsync(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken = default) =>
        options.Value.PersistMessages ? Save([userId], message, cancellationToken) : Task.CompletedTask;

    private async Task Save(IEnumerable<UserIdData> userIds, WebStreamMessage message, CancellationToken cancellationToken)
    {
        var targets = userIds.Distinct().ToList();
        if (targets.Count == 0)
        {
            return;
        }

        var messageStore = messages ?? throw new InvalidOperationException("PersistMessages is set but no IMessageRepository is registered.");
        var recipientStore = recipients ?? throw new InvalidOperationException("PersistMessages is set but no IUserStreamStorageMessageRepository is registered.");
        var sentDate = timeProvider.GetUtcNow().UtcDateTime;

        await messageStore.InsertIfMissingAsync(
            new WebStreamStorageMessage
            {
                Id = message.Id,
                EventName = message.EventName,
                Message = message.Data,
                MessageDirection = Direction.Out,
            },
            cancellationToken);

        // the same message id pushed again (a retry, a forward) adds only the recipients it does not have yet
        var existing = (await recipientStore.GetByMessageAndUsersAsync(message.Id, targets, cancellationToken))
            .Select(row => UserIdData.From(row.UserId, row.TenantId))
            .ToHashSet();
        foreach (var target in targets.Where(target => !existing.Contains(target)))
        {
            await recipientStore.InsertAsync(
                new UserWebStreamStorageMessage
                {
                    SentDate = sentDate,
                    MessageId = message.Id,
                    UserId = target.UserId,
                    TenantId = target.TenantId,
                },
                cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
