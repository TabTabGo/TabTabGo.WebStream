using Newtonsoft.Json;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.AMQP.Model;

/// <summary>
/// Reads the Newtonsoft (v1) wire shape of <see cref="QueueMessage"/>. Newtonsoft ignores the System.Text.Json
/// constructor attribute of <see cref="WebStreamMessage"/>, so the message is read into a plain DTO and mapped through
/// its public constructor.
/// </summary>
internal static class QueueMessageSerializer
{
    public static QueueMessage Deserialize(string json)
    {
        var dto = JsonConvert.DeserializeObject<QueueMessageDto>(json)
                  ?? throw new JsonSerializationException("The queue message body is empty.");
        var message = dto.WebStreamMessage
                      ?? throw new JsonSerializationException("The queue message has no WebStreamMessage.");

        // an absent Id is Guid.Empty, which the constructor replaces with a new id (WS-104)
        return new QueueMessage
        {
            ConnectionsId = dto.ConnectionsId,
            UserIdData = dto.UserIdData,
            WebStreamMessage = new WebStreamMessage(message.Id, message.EventName ?? string.Empty, message.Data),
        };
    }

    private sealed class QueueMessageDto
    {
        public IEnumerable<string>? ConnectionsId { get; set; }

        public IEnumerable<UserIdData>? UserIdData { get; set; }

        public MessageDto? WebStreamMessage { get; set; }
    }

    private sealed class MessageDto
    {
        public Guid Id { get; set; }

        public string? EventName { get; set; }

        public object? Data { get; set; }
    }
}
