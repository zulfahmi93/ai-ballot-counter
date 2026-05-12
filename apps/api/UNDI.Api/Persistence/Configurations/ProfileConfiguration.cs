using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Persistence.Configurations;

internal sealed class ProfileConfiguration : IEntityTypeConfiguration<Profile>
{
    public void Configure(EntityTypeBuilder<Profile> b)
    {
        b.HasKey(p => p.Id);
        b.Property(p => p.Id).HasColumnName("id");
        b.Property(p => p.OrgId).HasColumnName("org_id");
        b.Property(p => p.Role).HasColumnName("role");
        b.HasOne(p => p.Organisation)
         .WithMany()
         .HasForeignKey(p => p.OrgId)
         .OnDelete(DeleteBehavior.SetNull);
    }
}
