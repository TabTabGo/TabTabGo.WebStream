using System;
using System.Text.Json.Serialization;

namespace TabTabGo.WebStream.Model
{
    /// <summary>
    /// A message pushed to clients or received from them: an id, an event name and a payload.
    /// </summary>
    public class WebStreamMessage : ICloneable
    {

        /// <summary>The message id: the storage key and the de-duplication key. Set at creation only.</summary>
        public Guid Id { get; init; }
        /// <summary>
        /// Creates a message with a new id.
        /// </summary>
        public WebStreamMessage(string eventName, object? data) : this(Guid.NewGuid(), eventName, data)
        {
        }

        /// <summary>
        /// Creates a message with the given id; an empty id is replaced by a new one.
        /// </summary>
        [JsonConstructor]
        public WebStreamMessage(Guid id, string eventName, object? data)
        {
            // a payload without an id (every browser client event) must not share Guid.Empty (WS-104)
            this.Id = id == Guid.Empty ? Guid.NewGuid() : id;
            this.EventName = eventName;
            this.Data = data;
        }
        /// <summary>
        /// The name of the event.
        /// </summary>
        public string EventName { get; private set; }
        /// <summary>
        /// The payload.
        /// </summary>
        public object? Data { get; private set; }

        /// <summary>
        /// clone this message and cjange id and eventName
        /// <br/> this will return new message without change current message
        /// </summary>
        public WebStreamMessage CreateNewEventFromData(string eventName)
        {
            return new WebStreamMessage(eventName, Data);
        }
        /// <summary>
        /// clone this message and change id and data
        /// <br/> this will return new message without change current message
        /// </summary>
        public WebStreamMessage CreateMessageWithData(object? data)
        {
            return new WebStreamMessage(EventName, data);
        }

        /// <summary>
        /// clone  this message with new Id
        /// </summary>
        public WebStreamMessage Clone()
        {
            return new WebStreamMessage(EventName, Data);
        }
        /// <summary>
        /// clone this message with new Id
        /// </summary>
        object ICloneable.Clone()
        {
            return new WebStreamMessage(EventName, Data);
        }
    }
}
