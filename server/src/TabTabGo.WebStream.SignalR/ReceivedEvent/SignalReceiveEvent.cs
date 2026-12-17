namespace TabTabGo.WebStream.SignalR.ReceivedEvent
{
    public class SignalReceiveEvent
    {
        public string EventName { get; set; } = string.Empty;
        public object? Data { get; set; }
    }
}
