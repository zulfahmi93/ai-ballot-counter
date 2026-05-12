using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Persistence.Configurations;

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.HasKey(c => c.Id);
        b.Property(c => c.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        b.Property(c => c.TemplateId).HasColumnName("template_id").IsRequired();
        b.Property(c => c.Title).HasColumnName("title").IsRequired();
        b.Property(c => c.RequiredGroup).HasColumnName("required_group");
        b.Property(c => c.DisplayOrder).HasColumnName("display_order").IsRequired();
        b.Property(c => c.Required).HasColumnName("required").HasDefaultValue(true);
        b.Property(c => c.UpdatedAt)
         .HasColumnName("updated_at")
         .HasDefaultValueSql("now()")
         .ValueGeneratedOnAddOrUpdate();
        b.HasOne(c => c.Template)
         .WithMany()
         .HasForeignKey(c => c.TemplateId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}
