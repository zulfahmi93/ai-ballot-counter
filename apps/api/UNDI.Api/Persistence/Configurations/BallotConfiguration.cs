using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UNDI.Api.Persistence.Entities;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Persistence.Configurations;

internal sealed class BallotConfiguration : IEntityTypeConfiguration<Ballot>
{
    public void Configure(EntityTypeBuilder<Ballot> b)
    {
        b.HasKey(bl => bl.Id);
        b.Property(bl => bl.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        b.Property(bl => bl.ElectionId).HasColumnName("election_id").IsRequired();
        b.Property(bl => bl.ImageUrl).HasColumnName("image_url").IsRequired();
        b.Property(bl => bl.Status).HasColumnName("status").HasDefaultValue(BallotStatus.Queued);
        b.Property(bl => bl.ErrorMessage).HasColumnName("error_message");
        b.Property(bl => bl.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        b.Property(bl => bl.UpdatedAt)
         .HasColumnName("updated_at")
         .HasDefaultValueSql("now()")
         .ValueGeneratedOnAddOrUpdate();
        b.HasOne(bl => bl.Election)
         .WithMany()
         .HasForeignKey(bl => bl.ElectionId)
         .OnDelete(DeleteBehavior.Cascade);
    }
}
