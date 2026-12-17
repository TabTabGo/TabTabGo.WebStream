using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TabTabGo.Data.EF.Extensions;
using TabTabGo.WebStream.MessageStorage.EFCore.Internal;
using TabTabGo.WebStream.MessageStorage.Entites;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Mappers
{
    public class WebStreamStorageMessageMapper : IEntityTypeConfiguration<WebStreamStorageMessage>
    {
        public void Configure(EntityTypeBuilder<WebStreamStorageMessage> builder)
        {
            builder.ToTable("stream_messages");
            builder.HasKey(m => m.Id);
            builder.HasQueryFilter(x => x.IsEnabled);
            builder.Property(s => s.CreatedBy).IsRequired(false);
            builder.Property(s => s.UpdatedBy).IsRequired(false);
            builder.EntityBuilder<WebStreamStorageMessage>();
            builder.Property(m => m.Message).HasConversion(JsonObjectValueConverter.Converter, JsonObjectValueConverter.Comparer);
        }
    }
}
