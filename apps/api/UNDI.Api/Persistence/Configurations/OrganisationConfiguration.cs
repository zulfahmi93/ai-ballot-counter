using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Persistence.Configurations;

internal sealed class OrganisationConfiguration : IEntityTypeConfiguration<Organisation>
{
    public void Configure(EntityTypeBuilder<Organisation> b)
    {
        b.HasKey(o => o.Id);
        b.Property(o => o.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        b.Property(o => o.Name).HasColumnName("name").IsRequired();
        b.Property(o => o.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
    }
}
