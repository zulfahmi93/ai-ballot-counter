using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UNDI.Api.Persistence.Entities;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Persistence.Configurations;

internal sealed class ElectionConfiguration : IEntityTypeConfiguration<Election>
{
    public void Configure(EntityTypeBuilder<Election> b)
    {
        b.HasKey(e => e.Id);
        b.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        b.Property(e => e.OrgId).HasColumnName("org_id").IsRequired();
        b.Property(e => e.TemplateId).HasColumnName("template_id").IsRequired();
        b.Property(e => e.Name).HasColumnName("name").IsRequired();
        b.Property(e => e.Status).HasColumnName("status").HasDefaultValue(ElectionStatus.Draft);
        b.Property(e => e.GroupPolicy).HasColumnName("group_policy").HasDefaultValue(GroupPolicy.Strict);
        b.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        b.Property(e => e.UpdatedAt)
         .HasColumnName("updated_at")
         .HasDefaultValueSql("now()")
         .ValueGeneratedOnAddOrUpdate();
        b.HasOne(e => e.Organisation)
         .WithMany()
         .HasForeignKey(e => e.OrgId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(e => e.Template)
         .WithMany()
         .HasForeignKey(e => e.TemplateId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}
