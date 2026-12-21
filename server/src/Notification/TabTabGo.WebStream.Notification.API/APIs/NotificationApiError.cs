namespace TabTabGo.WebStream.Notification.API.APIs;

/// <summary>The body of a rejected notification request.</summary>
/// <param name="Message">What was wrong with the request.</param>
/// <param name="Code">A stable code a client can switch on.</param>
public sealed record NotificationApiError(string Message, string Code);
