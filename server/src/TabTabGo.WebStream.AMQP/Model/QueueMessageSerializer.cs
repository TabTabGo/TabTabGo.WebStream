using Newtonsoft.Json;

namespace TabTabGo.WebStream.AMQP.Model;

/// <summary>Reads the Newtonsoft (v1) wire shape of <see cref="QueueMessage"/>.</summary>
internal static class QueueMessageSerializer
{
    public static QueueMessage Deserialize(string json) =>
        // justified: stub for the failing test; the DTO mapping follows in the fix commit
        JsonConvert.DeserializeObject<QueueMessage>(json)!;
}
