using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TabTabGo.Data.EF.Extensions;
using TabTabGo.WebStream.EFCore.Shared;
using TabTabGo.WebStream.MessageStorage.Entites;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Mappers
{
    /// <summary>
    /// Maps <see cref="WebStreamStorageMessage"/> to its table.
    /// </summary>
    public class WebStreamStorageMessageMapper : IEntityTypeConfiguration<WebStreamStorageMessage>
    {
        /// <inheritdoc/>
        public void Configure(EntityTypeBuilder<WebStreamStorageMessage> builder)
        {
            builder.ToTable("stream_messages");
            builder.HasKey(m => m.Id);
            builder.HasQueryFilter(x => x.IsEnabled);
            builder.Property(s => s.CreatedBy).IsRequired(false);
            builder.Property(s => s.UpdatedBy).IsRequired(false);
            builder.EntityBuilder<WebStreamStorageMessage>();
            builder.UseExtraPropertiesComparer();
            builder.Property(m => m.Message).HasConversion(JsonObjectValueConverter.Converter, JsonObjectValueConverter.Comparer);
        }
    }
}
