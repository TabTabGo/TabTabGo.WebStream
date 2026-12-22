namespace TabTabGo.WebStream.SignalR.ReceivedEvent
{
    /// <summary>
    /// An event sent by a client to the hub: its name and its payload.
    /// </summary>
    public class SignalReceiveEvent
    {
        /// <summary>
        /// The name of the event the message was sent on.
        /// </summary>
        public string EventName { get; set; } = string.Empty;
        /// <summary>
        /// The payload sent by the client.
        /// </summary>
        public object? Data { get; set; }
    }
}
