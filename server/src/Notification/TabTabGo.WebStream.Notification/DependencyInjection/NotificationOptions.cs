namespace TabTabGo.WebStream.Notification;

/// <summary>Settings of the notification inbox, bound from <c>WebStream:Notifications</c> and then from code (code wins).</summary>
public class NotificationOptions
{
    /// <summary>The configuration section, under <c>WebStream</c>, the options are bound from.</summary>
    public const string SectionName = "Notifications";

    /// <summary>The largest page a client can ask for; a larger request is clamped to it.</summary>
    public int MaxPageSize { get; set; } = 100;

    /// <summary>The page size used when the request names none.</summary>
    public int DefaultPageSize { get; set; } = 20;

    /// <summary>The authorization policy of the notification routes; <c>null</c> means the default policy.</summary>
    public string? AuthorizationPolicy { get; set; }
}
