using Microsoft.EntityFrameworkCore;
using TabTabGo.WebStream.EFCore.Shared;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TabTabGo.Data.EF.Extensions;
using TabTabGo.WebStream.MessageStorage.Entites;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Mappers
{
    /// <summary>
    /// Maps <see cref="UserWebStreamStorageMessage"/> to its table.
    /// </summary>
    public class UserWebStreamStorageMessageMapper : IEntityTypeConfiguration<UserWebStreamStorageMessage>
    {
        /// <inheritdoc/>
        public void Configure(EntityTypeBuilder<UserWebStreamStorageMessage> builder)
        {
            builder.ToTable("user_stream_messages");
            builder.HasKey(m => m.Id);
            builder.HasQueryFilter(x => x.IsEnabled);
            builder.Property(s => s.CreatedBy).IsRequired(false);
            builder.Property(s => s.UpdatedBy).IsRequired(false);
            builder.HasOne(m => m.Message).WithMany().HasForeignKey(m => m.MessageId);
            builder.HasIndex(m => new { m.UserId, m.SentDate });
            builder.HasIndex(s => new { s.UserId, s.TenantId });
            builder.EntityBuilder<UserWebStreamStorageMessage>();
            builder.UseExtraPropertiesComparer();
        }
    }
}
