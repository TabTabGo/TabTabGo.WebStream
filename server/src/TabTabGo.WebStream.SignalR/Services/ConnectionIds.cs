namespace TabTabGo.WebStream.SignalR.Services;

/// <summary>
/// Connection ids are opaque and unique across transports. SignalR keeps its own ids (never containing a colon); every
/// other transport uses <c>{scheme}:{nativeId}</c>. This transport acts only on the ids it issued.
/// </summary>
internal static class ConnectionIds
{
    public static bool IsIssuedBySignalR(string? connectionId) =>
        !string.IsNullOrEmpty(connectionId) && !connectionId.Contains(':');
}
