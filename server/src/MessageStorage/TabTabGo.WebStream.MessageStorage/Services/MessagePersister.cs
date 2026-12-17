using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TabTabGo.Core.Data;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.MessageStorage.Repository;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.MessageStorage.Services;

/// <summary>
/// Origin step that stores a pushed message and its recipients before the delivery targets run, so a client never receives
/// a message that was not saved. It never delivers. Does nothing unless <see cref="MessageStorageOptions.PersistMessages"/>
/// is set; the stores are resolved only then, so a host that only stores connections needs no message repositories.
/// </summary>
internal sealed class MessagePersister(
    IOptions<MessageStorageOptions> options,
    IServiceProvider serviceProvider,
    TimeProvider timeProvider) : IPushEvent
{
    public async Task PushAsync(IEnumerable<string> connectionIds, WebStreamMessage message, CancellationToken cancellationToken = default)
    {
        if (!options.Value.PersistMessages)
        {
            return;
        }

        var users = await serviceProvider.GetRequiredService<IUserConnections>()
            .GetUsersIdsByConnectionIdsAsync(connectionIds, cancellationToken);
        await Save(users, message, cancellationToken);
    }

    public async Task PushAsync(string connectionId, WebStreamMessage message, CancellationToken cancellationToken = default)
    {
        if (!options.Value.PersistMessages)
        {
            return;
        }

        var user = await serviceProvider.GetRequiredService<IUserConnections>()
            .GetUserIdByConnectionIdAsync(connectionId, cancellationToken);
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
        var recipients = userIds.Distinct().ToList();
        if (recipients.Count == 0)
        {
            return;
        }

        var messages = serviceProvider.GetRequiredService<IMessageRepository>();
        var users = serviceProvider.GetRequiredService<IUserStreamStorageMessageRepository>();
        var sentDate = timeProvider.GetUtcNow().UtcDateTime;

        await messages.InsertIfMissingAsync(
            new WebStreamStorageMessage
            {
                Id = message.Id,
                EventName = message.EventName,
                Message = message.Data,
                MessageDirection = Direction.Out,
            },
            cancellationToken);
        foreach (var recipient in recipients)
        {
            await users.InsertAsync(
                new UserWebStreamStorageMessage
                {
                    SentDate = sentDate,
                    MessageId = message.Id,
                    UserId = recipient.UserId,
                    TenantId = recipient.TenantId,
                },
                cancellationToken);
        }

        await serviceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(cancellationToken);
    }
}
