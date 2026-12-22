using Microsoft.EntityFrameworkCore;
using TabTabGo.WebStream.MessageStorage.Entites;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Tests;

public class ModelTests
{
    [Fact]
    public void MessageStorageModel_Builds_OnSqlite()
    {
        using var database = new SqliteFixture();
        using var context = database.CreateContext();

        Assert.Equal(0, context.Set<UserConnection>().Count());
        Assert.Equal(0, context.Set<WebStreamStorageMessage>().Count());
        Assert.Equal(0, context.Set<UserWebStreamStorageMessage>().Count());
    }

    [Fact]
    public void Model_UsesTheDocumentedTableNames()
    {
        using var database = new SqliteFixture();
        using var context = database.CreateContext();

        Assert.Equal("user_connections", context.Model.FindEntityType(typeof(UserConnection))!.GetTableName());
        Assert.Equal("stream_messages", context.Model.FindEntityType(typeof(WebStreamStorageMessage))!.GetTableName());
        Assert.Equal("user_stream_messages", context.Model.FindEntityType(typeof(UserWebStreamStorageMessage))!.GetTableName());
    }

    [Fact]
    public void Model_KeepsTheIndexesAndAddsNoneToUserConnections()
    {
        using var database = new SqliteFixture();
        using var context = database.CreateContext();

        var connection = context.Model.FindEntityType(typeof(UserConnection))!;
        var indexes = connection.GetIndexes().Select(i => string.Join(',', i.Properties.Select(p => p.Name))).Order().ToList();
        Assert.Equal(["ConnectionId", "UserId,TenantId"], indexes);
        Assert.All(connection.GetIndexes(), i => Assert.False(i.IsUnique)); // owner Q3: 3a / 3b not adopted
        var recipients = context.Model.FindEntityType(typeof(UserWebStreamStorageMessage))!;
        Assert.Contains(recipients.GetIndexes(), i => string.Join(',', i.Properties.Select(p => p.Name)) == "UserId,SentDate");
        Assert.Contains(recipients.GetIndexes(), i => string.Join(',', i.Properties.Select(p => p.Name)) == "UserId,TenantId");
    }

    [Fact]
    public void Model_HasAnExplicitForeignKeyAndEnabledFilters()
    {
        using var database = new SqliteFixture();
        using var context = database.CreateContext();

        var recipients = context.Model.FindEntityType(typeof(UserWebStreamStorageMessage))!;
        var key = Assert.Single(recipients.GetForeignKeys());
        Assert.Equal(typeof(WebStreamStorageMessage), key.PrincipalEntityType.ClrType);
        Assert.Equal("MessageId", Assert.Single(key.Properties).Name);
        foreach (var type in new[] { typeof(UserConnection), typeof(WebStreamStorageMessage), typeof(UserWebStreamStorageMessage) })
        {
            Assert.NotNull(context.Model.FindEntityType(type)!.GetQueryFilter());
        }
    }

    [Fact]
    public void QueryFilter_HidesDisabledRows()
    {
        using var database = new SqliteFixture();
        using (var writer = database.CreateContext())
        {
            writer.Add(StorageHost.Connection("c1", TabTabGo.WebStream.Model.UserIdData.From("u", "t"), DateTimeOffset.UtcNow));
            var hidden = StorageHost.Connection("c2", TabTabGo.WebStream.Model.UserIdData.From("u", "t"), DateTimeOffset.UtcNow);
            hidden.IsEnabled = false;
            writer.Add(hidden);
            writer.SaveChanges();
        }

        using var reader = database.CreateContext();
        Assert.Equal(["c1"], reader.Set<UserConnection>().Select(c => c.ConnectionId).ToList());
        Assert.Equal(2, reader.Set<UserConnection>().IgnoreQueryFilters().Count());
    }

    [Fact]
    public void Message_JsonColumn_RoundTripsStringsNumbersAndObjects()
    {
        using var database = new SqliteFixture();
        var ids = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        using (var writer = database.CreateContext())
        {
            writer.Add(new WebStreamStorageMessage { Id = ids[0], EventName = "a", Message = "text" });
            writer.Add(new WebStreamStorageMessage { Id = ids[1], EventName = "b", Message = 42 });
            writer.Add(new WebStreamStorageMessage { Id = ids[2], EventName = "c", Message = new { Name = "x", Items = new[] { 1, 2 } } });
            writer.SaveChanges();
        }

        using var reader = database.CreateContext();
        var rows = reader.Set<WebStreamStorageMessage>().ToDictionary(m => m.Id);
        Assert.Equal("text", ((System.Text.Json.JsonElement)rows[ids[0]].Message!).GetString());
        Assert.Equal(42, ((System.Text.Json.JsonElement)rows[ids[1]].Message!).GetInt32());
        Assert.Equal("x", ((System.Text.Json.JsonElement)rows[ids[2]].Message!).GetProperty("Name").GetString());
    }

    [Fact]
    public void Message_Null_IsStoredAsNull()
    {
        using var database = new SqliteFixture();
        var id = Guid.NewGuid();
        using (var writer = database.CreateContext())
        {
            writer.Add(new WebStreamStorageMessage { Id = id, EventName = "a", Message = null });
            writer.SaveChanges();
        }

        using var reader = database.CreateContext();
        Assert.Null(reader.Set<WebStreamStorageMessage>().Single(m => m.Id == id).Message);
    }

    [Fact]
    public void ExtraProperties_RoundTrip_OnAllThreeEntities()
    {
        using var database = new SqliteFixture();
        var messageId = Guid.NewGuid();
        using (var writer = database.CreateContext())
        {
            writer.Add(new WebStreamStorageMessage { Id = messageId, EventName = "a", Message = "m", ExtraProperties = new Dictionary<string, object?> { ["k"] = "v" } });
            writer.Add(new UserWebStreamStorageMessage { MessageId = messageId, UserId = "u", TenantId = "t", ExtraProperties = new Dictionary<string, object?> { ["k"] = "v" } });
            var connection = StorageHost.Connection("c1", TabTabGo.WebStream.Model.UserIdData.From("u", "t"), DateTimeOffset.UtcNow);
            connection.ExtraProperties = new Dictionary<string, object?> { ["Host"] = "h" };
            writer.Add(connection);
            writer.SaveChanges();
        }

        using var reader = database.CreateContext();
        Assert.Single(reader.Set<WebStreamStorageMessage>().Single().ExtraProperties);
        Assert.Single(reader.Set<UserWebStreamStorageMessage>().Single().ExtraProperties);
        Assert.Single(reader.Set<UserConnection>().Single().ExtraProperties);
    }

    [Fact]
    public void ApplyWebStreamMessageStorage_ReturnsTheModelBuilder()
    {
        var builder = new ModelBuilder();

        Assert.Same(builder, builder.ApplyWebStreamMessageStorage());
        Assert.Throws<ArgumentNullException>(() => ((ModelBuilder)null!).ApplyWebStreamMessageStorage());
    }

    [Fact]
    public void Model_ExtraPropertiesHaveAComparer_NoWarning10620()
    {
        using var database = new TabTabGo.WebStream.TestKit.SqliteFixture();

        Assert.Empty(database.ModelWarnings(10620));
    }

    [Fact]
    public void ExtraProperties_ChangedInPlace_IsSaved()
    {
        using var database = new TabTabGo.WebStream.TestKit.SqliteFixture();
        var id = Guid.NewGuid();
        using (var writer = database.CreateContext())
        {
            writer.Add(new TabTabGo.WebStream.MessageStorage.Entites.UserConnection
            {
                Id = id, UserId = "u", TenantId = "t", ConnectionId = "c", ExtraProperties = new Dictionary<string, object?> { ["a"] = "1" },
            });
            writer.SaveChanges();
        }

        using (var editor = database.CreateContext())
        {
            var connection = editor.Set<TabTabGo.WebStream.MessageStorage.Entites.UserConnection>().Single(c => c.Id == id);
            connection.ExtraProperties["a"] = "2";
            Assert.Equal(1, editor.SaveChanges());
        }

        using var reader = database.CreateContext();
        Assert.Equal("2", reader.Set<TabTabGo.WebStream.MessageStorage.Entites.UserConnection>().Single(c => c.Id == id).ExtraProperties["a"]?.ToString());
    }
}
