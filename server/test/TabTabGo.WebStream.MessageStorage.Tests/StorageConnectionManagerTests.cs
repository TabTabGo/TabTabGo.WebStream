using Microsoft.Extensions.Time.Testing;
using Moq;
using TabTabGo.Core.Data;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.MessageStorage.Services;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.MessageStorage.Tests;

public class StorageConnectionManagerTests
{
    private static readonly UserIdData User = UserIdData.From("u1", "t1");
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 30, 0, TimeSpan.Zero);

    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IUserConnectionRepository> _repository = new();
    private readonly FakeTimeProvider _time = new(Now);

    private StorageConnectionManager Manager() => new(_unitOfWork.Object, _repository.Object, _time);

    [Fact]
    public async Task Register_UsesUtc()
    {
        UserConnection? saved = null;
        _repository.Setup(r => r.InsertAsync(It.IsAny<UserConnection>(), It.IsAny<CancellationToken>()))
            .Callback<UserConnection, CancellationToken>((c, _) => saved = c)
            .ReturnsAsync((UserConnection c, CancellationToken _) => c);
        var parameters = new Dictionary<string, object> { ["Host"] = "h" };

        await Manager().RegisterConnectionAsync("c1", User, parameters);

        Assert.NotNull(saved);
        Assert.Equal(Now, saved.UpdatedDate);
        Assert.Equal("c1", saved.ConnectionId);
        Assert.Equal("u1", saved.UserId);
        Assert.Equal("t1", saved.TenantId);
        Assert.Same(parameters, saved.ExtraProperties);
    }

    [Fact]
    public void Register_Sync_UsesUtc()
    {
        UserConnection? saved = null;
        _repository.Setup(r => r.Insert(It.IsAny<UserConnection>())).Callback<UserConnection>(c => saved = c);

        Manager().RegisterConnection("c1", User);

        Assert.Equal(Now, saved!.UpdatedDate);
        _unitOfWork.Verify(u => u.SaveChanges(), Times.Once);
    }

    [Fact]
    public async Task Register_PassesTheTokenToSave()
    {
        using var source = new CancellationTokenSource();
        _repository.Setup(r => r.InsertAsync(It.IsAny<UserConnection>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserConnection c, CancellationToken _) => c);

        await Manager().RegisterConnectionAsync("c1", User, null, source.Token);

        _unitOfWork.Verify(u => u.SaveChangesAsync(source.Token), Times.Once);
    }

    [Fact]
    public async Task UnRegister_PassesTheTokenToSave()
    {
        using var source = new CancellationTokenSource();

        await Manager().UnRegisterConnectionAsync("c1", User, null, source.Token);

        _unitOfWork.Verify(u => u.SaveChangesAsync(source.Token), Times.Once);
        // R-17: the async path deletes through the async repository member, never the synchronous Delete(filter)
        _repository.Verify(r => r.DeleteByConnectionIdAsync("c1", User, source.Token), Times.Once);
        _repository.Verify(r => r.Delete(It.IsAny<System.Linq.Expressions.Expression<Func<UserConnection, bool>>>()), Times.Never);
    }

    [Fact]
    public void UnRegister_Sync_Deletes()
    {
        Manager().UnRegisterConnection("c1", User);

        _repository.Verify(r => r.Delete(It.IsAny<System.Linq.Expressions.Expression<Func<UserConnection, bool>>>()), Times.Once);
        _unitOfWork.Verify(u => u.SaveChanges(), Times.Once);
    }

    [Fact]
    public async Task ReRegister_StampsTheReconnectTimeInUtcAndSavesWithTheToken()
    {
        var row = new UserConnection { ConnectionId = "c1" };
        _repository.Setup(r => r.FirstOrDefaultAsync(It.IsAny<System.Linq.Expressions.Expression<Func<UserConnection, bool>>>(), It.IsAny<Func<IQueryable<UserConnection>, IOrderedQueryable<UserConnection>>>(), It.IsAny<string[]>(), It.IsAny<int?>(), It.IsAny<TabTabGo.Core.Enums.QueryFlags?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(row);
        using var source = new CancellationTokenSource();

        await Manager().ReRegisterConnectionAsync("c1", User, null, source.Token);

        Assert.Equal(Now, row.ReConnectedDate);
        Assert.Equal(Now, row.UpdatedDate); // R-12: a re-registered connection is live, so purge must see it as new
        Assert.Equal("u1", row.UpdatedBy);
        _unitOfWork.Verify(u => u.SaveChangesAsync(source.Token), Times.Once);
    }

    [Fact]
    public async Task ReRegister_UnknownConnection_SavesNothing()
    {
        await Manager().ReRegisterConnectionAsync("c1", User);

        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void ReRegister_Sync_StampsTheReconnectTimeInUtc()
    {
        var row = new UserConnection { ConnectionId = "c1" };
        _repository.Setup(r => r.FirstOrDefault(It.IsAny<System.Linq.Expressions.Expression<Func<UserConnection, bool>>>(), It.IsAny<Func<IQueryable<UserConnection>, IOrderedQueryable<UserConnection>>>(), It.IsAny<string[]>(), It.IsAny<int?>(), It.IsAny<TabTabGo.Core.Enums.QueryFlags?>()))
            .Returns(row);

        Manager().ReRegisterConnection("c1", User);

        Assert.Equal(Now, row.ReConnectedDate);
        Assert.Equal(Now, row.UpdatedDate);
        Assert.Equal("u1", row.UpdatedBy);
        _unitOfWork.Verify(u => u.SaveChanges(), Times.Once);
    }

    [Fact]
    public void ReRegister_Sync_UnknownConnection_SavesNothing()
    {
        Manager().ReRegisterConnection("c1", User);

        _unitOfWork.Verify(u => u.SaveChanges(), Times.Never);
    }
}
