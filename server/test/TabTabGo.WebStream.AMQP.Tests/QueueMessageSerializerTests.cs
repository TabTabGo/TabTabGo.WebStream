using Newtonsoft.Json;
using TabTabGo.WebStream.AMQP.Model;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.AMQP.Tests;

public class QueueMessageSerializerTests
{
    [Fact]
    public void Consumer_V1Message_StillDelivered()
    {
        var id = Guid.NewGuid();
        var sent = new QueueMessage
        {
            ConnectionsId = ["c1"],
            UserIdData = [UserIdData.From("u1", "t1")],
            WebStreamMessage = new WebStreamMessage(id, "chat", "hello"),
        };
        var json = JsonConvert.SerializeObject(sent);

        var received = QueueMessageSerializer.Deserialize(json);

        Assert.Equal(id, received.WebStreamMessage.Id);
        Assert.Equal("chat", received.WebStreamMessage.EventName);
        Assert.Equal(["c1"], received.ConnectionsId);
        Assert.Equal(UserIdData.From("u1", "t1"), Assert.Single(received.UserIdData!));
    }

    [Fact]
    public void Consumer_V1MessageWithoutId_GetsNewId()
    {
        var json = "{\"ConnectionsId\":[\"c1\"],\"WebStreamMessage\":{\"EventName\":\"chat\",\"Data\":1}}";

        var received = QueueMessageSerializer.Deserialize(json);

        Assert.NotEqual(Guid.Empty, received.WebStreamMessage.Id);
        Assert.Equal("chat", received.WebStreamMessage.EventName);
    }
}
