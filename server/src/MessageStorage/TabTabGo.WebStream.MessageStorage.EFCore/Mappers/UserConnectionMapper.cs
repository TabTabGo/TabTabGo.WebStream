using Microsoft.EntityFrameworkCore;
using TabTabGo.WebStream.EFCore.Shared;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TabTabGo.Data.EF.Extensions;
using TabTabGo.WebStream.MessageStorage.Entites;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Mappers
{
    /// <summary>
    /// Maps <see cref="UserConnection"/> to its table.
    /// </summary>
    public static class UserConnectionDataMapper
    {
        /// <summary>
        /// Maps the entity to its table.
        /// </summary>
        public static void DataMapperBuilder(this EntityTypeBuilder<UserConnection> builder)
        {
            builder.ToTable("user_connections");
            builder.Property(p => p.Id).ValueGeneratedOnAdd();
            builder.HasKey(p => p.Id);
            builder.HasQueryFilter(x => x.IsEnabled);
            builder.Property(s => s.CreatedBy).IsRequired(false);
            builder.Property(s => s.UpdatedBy).IsRequired(false);
            builder.HasIndex(s => s.ConnectionId);
            builder.HasIndex(s => new { s.UserId, s.TenantId });
            builder.EntityBuilder<UserConnection>();
            builder.UseExtraPropertiesComparer();
        }
    }
}
