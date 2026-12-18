using Microsoft.EntityFrameworkCore;
using TabTabGo.WebStream.EFCore.Shared;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TabTabGo.Data.EF.Extensions;
using TabTabGo.WebStream.Notification.Entities;

namespace TabTabGo.WebStream.Notification.EFCore.Mappers
{
    /// <summary>
    /// Maps <see cref="NotificationUser"/> to its table.
    /// </summary>
    public static class NotificationUserDataMapper
    {
        /// <summary>
        /// Maps the entity to its table.
        /// </summary>
        public static void DataMapperBuilder(this EntityTypeBuilder<NotificationUser> builder)
        {
            builder.ToTable("user_notifications");
            builder.Property(p => p.Id).ValueGeneratedOnAdd();
            builder.HasKey(p => p.Id);
            builder.HasQueryFilter(x => x.IsEnabled);
            builder.EntityBuilder<NotificationUser>();
            builder.UseExtraPropertiesComparer();
            builder.Property(s => s.CreatedBy).IsRequired(false);
            builder.Property(s => s.UpdatedBy).IsRequired(false);
            builder.HasIndex(m => new { m.UserId, m.TenantId, m.NotifiedDateTime, m.Status });
            builder.HasIndex(m => new { m.UserId, m.TenantId, m.ReadDateTime });
        }
    }
}
