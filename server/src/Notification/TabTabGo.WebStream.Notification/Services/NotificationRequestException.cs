namespace TabTabGo.WebStream.Notification.Services;

/// <summary>
/// The caller asked for something the inbox does not offer: an unknown sort key or a page that does not exist. The
/// notification API answers it with a 400; its message is written by the library and safe to show.
/// </summary>
public class NotificationRequestException : ArgumentException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">What was wrong with the request.</param>
    /// <param name="paramName">The name of the offending parameter.</param>
    public NotificationRequestException(string message, string? paramName = null)
        : base(message, paramName)
    {
    }
}
