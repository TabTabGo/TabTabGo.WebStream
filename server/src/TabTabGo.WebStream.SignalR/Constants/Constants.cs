namespace TabTabGo.WebStream.SignalR
{
    /// <summary>
    /// Names shared by the SignalR transport.
    /// </summary>
    public static class Constants
    {
        /// <summary>
        /// The event name of the optional handshake message sent to a client that has just connected.
        /// </summary>
        public const string HandShakeMessage = "HandShake";

        /// <summary>The transport name SignalR connections carry in <c>WebStreamConnection.Transport</c>.</summary>
        public const string TransportName = "signalr";
    }
}
