using System.Text;
using System.Text.Json;
using Newtonsoft.Json;
using TabTabGo.WebStream.AMQP.Wire;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.AMQP.Tests;

public class WireCodecTests
{
    private static readonly UserIdData Alice = UserIdData.From("alice", "t1");

    [Fact]
    public void Wire_RoundTrip_DataArrivesAsJsonElement()
    {
        var message = new WebStreamMessage(Guid.NewGuid(), "invoice.paid", new { Amount = 12, Tags = new[] { "a", "b" } });

        var decoded = WireCodec.Decode(WireCodec.Encode("node-a", ["c1", "c2"], null, message));

        Assert.Equal("node-a", decoded.Origin);
        Assert.Equal(["c1", "c2"], decoded.ConnectionIds);
        Assert.Null(decoded.Users);
        Assert.Equal(message.Id, decoded.Message.Id);
        Assert.Equal("invoice.paid", decoded.Message.EventName);
        var data = Assert.IsType<JsonElement>(decoded.Message.Data);
        Assert.Equal(12, data.GetProperty("Amount").GetInt32());
        Assert.Equal("b", data.GetProperty("Tags")[1].GetString());
    }

    [Fact]
    public void Wire_Encode_IsTheV2ContractAndKeepsThePayloadShape()
    {
        var body = Encoding.UTF8.GetString(WireCodec.Encode("node-a", null, [Alice], new WebStreamMessage("evt", new { X = 1 })));

        using var json = JsonDocument.Parse(body);
        Assert.Equal(2, json.RootElement.GetProperty("v").GetInt32());
        Assert.Equal("node-a", json.RootElement.GetProperty("origin").GetString());
        Assert.Equal("alice", json.RootElement.GetProperty("users")[0].GetProperty("userId").GetString());
        Assert.Equal("t1", json.RootElement.GetProperty("users")[0].GetProperty("tenantId").GetString());
        Assert.Equal(1, json.RootElement.GetProperty("message").GetProperty("data").GetProperty("X").GetInt32());
    }

    [Fact]
    public void Wire_UsersAndNullData_RoundTrip()
    {
        var decoded = WireCodec.Decode(WireCodec.Encode("n", null, [Alice, UserIdData.From("bob", string.Empty)], new WebStreamMessage("evt", null)));

        Assert.Equal([Alice, UserIdData.From("bob", string.Empty)], decoded.Users);
        Assert.Null(decoded.ConnectionIds);
        Assert.True(decoded.Message.Data is null || ((JsonElement)decoded.Message.Data).ValueKind == JsonValueKind.Null);
    }

    [Fact]
    public void Wire_SentAt_RoundTripsInTheEnvelope()
    {
        var sentAt = new DateTimeOffset(2026, 12, 18, 9, 30, 0, TimeSpan.Zero);

        var decoded = WireCodec.Decode(WireCodec.Encode("n", ["c1"], null, new WebStreamMessage("evt", 1), sentAt));

        Assert.Equal(sentAt, decoded.SentAt);
        Assert.Contains("\"sentAt\"", Encoding.UTF8.GetString(WireCodec.Encode("n", ["c1"], null, new WebStreamMessage("evt", 1), sentAt)));
    }

    [Fact]
    public void Consumer_V1Message_StillDelivered()
    {
        // the 0.1.x publisher wrote Newtonsoft's default shape
        var id = Guid.NewGuid();
        var v1 = JsonConvert.SerializeObject(new
        {
            ConnectionsId = new[] { "c1" },
            UserIdData = new[] { new { TenantId = "t1", UserId = "alice" } },
            WebStreamMessage = new { Id = id, EventName = "chat", Data = new { Text = "hi" } },
        });

        var decoded = WireCodec.Decode(Encoding.UTF8.GetBytes(v1));

        Assert.Null(decoded.Origin);
        Assert.Equal(["c1"], decoded.ConnectionIds);
        Assert.Equal([Alice], decoded.Users);
        Assert.Equal(id, decoded.Message.Id);
        Assert.Equal("chat", decoded.Message.EventName);
        Assert.Equal("hi", ((JsonElement)decoded.Message.Data!).GetProperty("Text").GetString());
    }

    [Fact]
    public void Consumer_V1MessageWithoutId_GetsNewId()
    {
        var decoded = WireCodec.Decode(Encoding.UTF8.GetBytes("{\"ConnectionsId\":[\"c1\"],\"WebStreamMessage\":{\"EventName\":\"chat\",\"Data\":1}}"));

        Assert.NotEqual(Guid.Empty, decoded.Message.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"v\":2}")]
    [InlineData("{\"v\":2,\"message\":{\"id\":\"00000000-0000-0000-0000-000000000001\",\"eventName\":\"e\"}}")]
    [InlineData("{\"v\":2,\"connectionIds\":[\"c\"],\"message\":{\"id\":\"00000000-0000-0000-0000-000000000001\"}}")]
    [InlineData("{\"v\":3,\"connectionIds\":[\"c\"],\"message\":{\"eventName\":\"e\"}}")]
    [InlineData("{\"ConnectionsId\":[\"c\"]}")]
    // R-29: a null entry is a malformed body, never an exception of another type
    [InlineData("{\"v\":2,\"origin\":\"x\",\"users\":[null],\"message\":{\"eventName\":\"e\"}}")]
    [InlineData("{\"WebStreamMessage\":{\"EventName\":\"e\"},\"UserIdData\":[null]}")]
    [InlineData("{\"v\":2,\"origin\":\"x\",\"connectionIds\":[null],\"message\":{\"eventName\":\"e\"}}")]
    public void Decode_Malformed_Throws(string body)
    {
        Assert.Throws<FormatException>(() => WireCodec.Decode(Encoding.UTF8.GetBytes(body)));
    }
}
