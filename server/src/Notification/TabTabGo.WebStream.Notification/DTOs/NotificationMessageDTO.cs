using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using TabTabGo.WebStream.Notification.Entities.Enums;

namespace TabTabGo.WebStream.Notification.DTOs;

/// <summary>
/// A notification as the API and the push show it to the client.
/// </summary>
public class NotificationMessageDto
{
    
    /// <summary>
    /// Creates the DTO of a message that was just sent to the user, so it is unread.
    /// </summary>
    public static NotificationMessageDto Map(Entities.NotificationMessage message,  DateTime notifiedDateTime ,string? notifiedBy = null)
    {
        return new NotificationMessageDto(message, notifiedDateTime, notifiedBy);
    }
    /// <summary>
    /// Creates the DTO of a stored notification of a user; the message must be loaded.
    /// </summary>
    public static NotificationMessageDto Map(Entities.NotificationUser notificationUser)
    {
        return new NotificationMessageDto(notificationUser);
    }
    /// <summary>
    /// Creates the DTO of a message that was just sent to the user, so it is unread.
    /// </summary>
    public NotificationMessageDto(Entities.NotificationMessage message, DateTime notifiedDateTime ,string? notifiedBy = null) 
    {
        Id = message.Id;
        Status = NotificationUserStatus.Unread;
        NotifiedDateTime = DateTime.SpecifyKind(notifiedDateTime, DateTimeKind.Utc);
        Message = message.Message;
        CreatedBy = notifiedBy;
        CreatedDate = new DateTimeOffset(DateTime.SpecifyKind(notifiedDateTime, DateTimeKind.Utc));
    }
    /// <summary>
    /// Creates the DTO of a stored notification of a user; the message must be loaded.
    /// </summary>
    public NotificationMessageDto(Entities.NotificationUser notificationUser) 
    {
        ArgumentNullException.ThrowIfNull(notificationUser);
        if (notificationUser.NotificationMessage is null)
        {
            throw new ArgumentException("The notification message is not loaded: include it in the query.", nameof(notificationUser));
        }

        Id = notificationUser.NotificationMessage.Id;
        Status = notificationUser.Status;
        // stored as UTC; the column has no kind, so say it, and every date-time serializes with the Z
        NotifiedDateTime = DateTime.SpecifyKind(notificationUser.NotifiedDateTime, DateTimeKind.Utc);
        ReadDateTime = notificationUser.ReadDateTime is { } read ? DateTime.SpecifyKind(read, DateTimeKind.Utc) : null;
        Message = notificationUser.NotificationMessage.Message;
        EventName = notificationUser.NotificationMessage.EventName;
        CreatedBy = notificationUser.NotificationMessage.CreatedBy;
        CreatedDate = notificationUser.NotificationMessage.CreatedDate;
        ExtraProperties = notificationUser.NotificationMessage.ExtraProperties;
        UpdatedBy = notificationUser.NotificationMessage.UpdatedBy;
        UpdatedDate = notificationUser.NotificationMessage.UpdatedDate;
    }

    /// <summary>
    /// The id of the record.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The read state.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    [Newtonsoft.Json.JsonConverter(typeof(Newtonsoft.Json.Converters.StringEnumConverter))]
    public NotificationUserStatus Status { get; set; }

    /// <summary>
    /// When the user was notified (UTC).
    /// </summary>
    public DateTime NotifiedDateTime { get; set; }
    /// <summary>
    /// When the user read the notification (UTC); <c>null</c> while unread.
    /// </summary>
    public DateTime? ReadDateTime { get; set; }
    /// <summary>
    /// The message payload.
    /// </summary>
    public object Message { get; set; }
    /// <summary>
    /// The name of the event the message was sent on.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? EventName { get; set; }
    
    /// <summary>
    /// Who created the record.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? CreatedBy { get; set; }
    
    /// <summary>
    /// When the record was created.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public DateTimeOffset CreatedDate { get; set; }
    
    /// <summary>
    /// Free-form extra data stored with the record as JSON.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public IDictionary<string, object?>? ExtraProperties { get; set; }
    
    /// <summary>
    /// Who last changed the record.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? UpdatedBy { get; set; }
    
    /// <summary>
    /// When the record was last changed.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public DateTimeOffset UpdatedDate { get; set; }
}