namespace TabTabGo.WebStream.Notification.Services;

/// <summary>
/// The caller asked for something the inbox does not offer: an unknown sort key or a page that does not exist. The
/// notification API answers it with a 400; its message is written by the library and safe to show.
/// </summary>
public class NotificationRequestException : ArgumentException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">What was wrong with the request; it is shown to the caller, so it names no internal argument.</param>
    public NotificationRequestException(string message)
        : base(message)
    {
    }
}
