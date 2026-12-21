using Moq;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.MessageStorage.Repository;

namespace TabTabGo.WebStream.MessageStorage.Tests;

public class EntityAndRepositoryDefaultsTests
{
    [Fact]
    public void Entities_StartEnabledWithAnEmptyExtraPropertiesBag()
    {
        var connection = new UserConnection { ConnectionId = "c", UserId = "u", TenantId = "t", ReConnectedDate = DateTimeOffset.UnixEpoch };
        var message = new WebStreamStorageMessage { EventName = "e", Message = 1, MessageDirection = Direction.In };
        var recipient = new UserWebStreamStorageMessage { UserId = "u", TenantId = "t", MessageId = Guid.NewGuid() };

        Assert.True(connection.IsEnabled && message.IsEnabled && recipient.IsEnabled);
        Assert.Empty(connection.ExtraProperties);
        Assert.Empty(message.ExtraProperties);
        Assert.Empty(recipient.ExtraProperties);
        Assert.Equal(Direction.In, message.MessageDirection);
        Assert.Equal(2, (int)Direction.Out);
    }

    [Fact]
    public async Task InsertIfMissingAsync_Default_InsertsOnlyWhenTheIdIsNew()
    {
        var existing = new WebStreamStorageMessage { Id = Guid.NewGuid() };
        var fresh = new WebStreamStorageMessage { Id = Guid.NewGuid() };
        var repository = new Mock<IMessageRepository> { CallBase = true };
        repository.Setup(r => r.GetByKeyAsync(existing.Id, It.IsAny<string[]>(), It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        repository.Setup(r => r.GetByKeyAsync(fresh.Id, It.IsAny<string[]>(), It.IsAny<CancellationToken>())).ReturnsAsync((WebStreamStorageMessage?)null);
        repository.Setup(r => r.InsertAsync(It.IsAny<WebStreamStorageMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WebStreamStorageMessage m, CancellationToken _) => m);

        await repository.Object.InsertIfMissingAsync(existing);
        await repository.Object.InsertIfMissingAsync(fresh);

        repository.Verify(r => r.InsertAsync(existing, It.IsAny<CancellationToken>()), Times.Never);
        repository.Verify(r => r.InsertAsync(fresh, It.IsAny<CancellationToken>()), Times.Once);
    }
}
