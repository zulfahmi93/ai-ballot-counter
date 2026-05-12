using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Persistence.Configurations;

internal sealed class BallotTemplateConfiguration : IEntityTypeConfiguration<BallotTemplate>
{
    public void Configure(EntityTypeBuilder<BallotTemplate> b)
    {
        b.HasKey(t => t.Id);
        b.Property(t => t.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        b.Property(t => t.OrgId).HasColumnName("org_id");
        b.Property(t => t.Name).HasColumnName("name").IsRequired();
        b.Property(t => t.Description).HasColumnName("description");
        b.Property(t => t.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        b.HasOne(t => t.Organisation)
         .WithMany()
         .HasForeignKey(t => t.OrgId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}
