using Microsoft.EntityFrameworkCore;
using TabTabGo.WebStream.Notification.EFCore.Mappers;
using TabTabGo.WebStream.Notification.Entities;

namespace TabTabGo.WebStream.Notification.EFCore;

/// <summary>Registers the notification mappings in the host's model.</summary>
public static class ModelBuilderExtensions
{
    /// <summary>
    /// Maps <c>notifications</c> and <c>user_notifications</c>. The library ships no migration: the host generates its own
    /// and applies it under its own approval.
    /// </summary>
    /// <param name="modelBuilder">The model builder of the host's context.</param>
    public static ModelBuilder ApplyWebStreamNotifications(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.Entity<NotificationMessage>().DataMapperBuilder();
        modelBuilder.Entity<NotificationUser>().DataMapperBuilder();
        return modelBuilder;
    }
}
