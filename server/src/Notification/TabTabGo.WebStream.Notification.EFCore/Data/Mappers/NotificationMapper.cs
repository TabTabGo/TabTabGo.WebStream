using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Text.Json;
using TabTabGo.Core.Entities;
using TabTabGo.Core.Extensions;
using TabTabGo.Data.EF.Extensions;
using TabTabGo.WebStream.EFCore.Shared;
using TabTabGo.WebStream.Notification.Entities;

namespace TabTabGo.WebStream.Notification.EFCore.Mappers
{
    /// <summary>
    /// Maps <see cref="NotificationMessage"/> to its table.
    /// </summary>
    public static class NotificationDataMapper
    {
        /// <summary>
        /// Maps the entity to its table.
        /// </summary>
        public static void DataMapperBuilder(this EntityTypeBuilder<NotificationMessage> builder)
        {
            builder.ToTable("notifications");
            builder.Property(p => p.Id).ValueGeneratedOnAdd();
            builder.HasKey(p => p.Id);
            builder.Property(s => s.CreatedBy).IsRequired(false);
            builder.Property(s => s.UpdatedBy).IsRequired(false);
            builder.HasQueryFilter(x => x.IsEnabled);
            builder.EntityBuilder<NotificationMessage>();
            builder.UseExtraPropertiesComparer();

            builder.Property(x => x.Message).HasConversion((ValueConverter)JsonObjectValueConverter.Converter, (ValueComparer)JsonObjectValueConverter.Comparer);
        }
    }

}
