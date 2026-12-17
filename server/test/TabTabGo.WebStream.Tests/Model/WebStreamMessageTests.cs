using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.Tests.Model;

public class WebStreamMessageTests
{
    [Fact]
    public void Ctor_EventNameAndData_GeneratesId()
    {
        var message = new WebStreamMessage("chat", "hello");

        Assert.NotEqual(Guid.Empty, message.Id);
        Assert.Equal("chat", message.EventName);
        Assert.Equal("hello", message.Data);
    }

    [Fact]
    public void Ctor_WithId_KeepsId()
    {
        var id = Guid.NewGuid();

        var message = new WebStreamMessage(id, "chat", null);

        Assert.Equal(id, message.Id);
        Assert.Null(message.Data);
    }

    [Fact]
    public void WebStreamMessage_RoundTrip_KeepsId()
    {
        var original = new WebStreamMessage(Guid.NewGuid(), "chat", "hello");

        var json = JsonSerializer.Serialize(original);
        var copy = JsonSerializer.Deserialize<WebStreamMessage>(json);

        Assert.NotNull(copy);
        Assert.Equal(original.Id, copy.Id);
        Assert.Equal("chat", copy.EventName);
        Assert.Equal("hello", ((JsonElement)copy.Data!).GetString());
    }

    [Fact]
    public void WebStreamMessage_IdNotSettable()
    {
        var setter = typeof(WebStreamMessage).GetProperty(nameof(WebStreamMessage.Id))!.SetMethod;

        // an init-only setter carries the IsExternalInit modifier on its return parameter
        Assert.NotNull(setter);
        Assert.Contains(setter.ReturnParameter.GetRequiredCustomModifiers(), m => m == typeof(IsExternalInit));
    }

    [Fact]
    public void CreateNewEventFromData_NewNameNewIdSameData()
    {
        var message = new WebStreamMessage("a", 1);

        var created = message.CreateNewEventFromData("b");

        Assert.Equal("b", created.EventName);
        Assert.Equal(1, created.Data);
        Assert.NotEqual(message.Id, created.Id);
        Assert.Equal("a", message.EventName);
    }

    [Fact]
    public void CreateMessageWithData_SameNameNewIdNewData()
    {
        var message = new WebStreamMessage("a", 1);

        var created = message.CreateMessageWithData(2);

        Assert.Equal("a", created.EventName);
        Assert.Equal(2, created.Data);
        Assert.NotEqual(message.Id, created.Id);
    }

    [Fact]
    public void Clone_NewId()
    {
        var message = new WebStreamMessage("a", 1);

        var clone = message.Clone();
        var iclone = (WebStreamMessage)((ICloneable)message).Clone();

        Assert.NotEqual(message.Id, clone.Id);
        Assert.NotEqual(message.Id, iclone.Id);
        Assert.Equal(message.EventName, clone.EventName);
        Assert.Equal(message.Data, iclone.Data);
    }

    [Fact]
    public void WebStreamMessage_Deserialise_WithoutId_GetsNewId()
    {
        var first = JsonSerializer.Deserialize<WebStreamMessage>("{\"eventName\":\"chat\",\"data\":1}");
        var second = JsonSerializer.Deserialize<WebStreamMessage>("{\"eventName\":\"chat\",\"data\":1}");

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotEqual(Guid.Empty, first.Id);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void Ctor_EmptyId_GetsNewId()
    {
        Assert.NotEqual(Guid.Empty, new WebStreamMessage(Guid.Empty, "chat", null).Id);
    }
}
