using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Persistence.Configurations;

internal sealed class CandidateConfiguration : IEntityTypeConfiguration<Candidate>
{
    public void Configure(EntityTypeBuilder<Candidate> b)
    {
        b.HasKey(c => c.Id);
        b.Property(c => c.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        b.Property(c => c.ElectionId).HasColumnName("election_id").IsRequired();
        b.Property(c => c.FullName).HasColumnName("full_name").IsRequired();
        b.Property(c => c.Groups).HasColumnName("groups").HasColumnType("text[]").HasDefaultValueSql("'{}'");
        b.Property(c => c.Aliases).HasColumnName("aliases").HasColumnType("text[]").HasDefaultValueSql("'{}'");
        b.Property(c => c.UpdatedAt)
         .HasColumnName("updated_at")
         .HasDefaultValueSql("now()")
         .ValueGeneratedOnAddOrUpdate();
        b.HasOne(c => c.Election)
         .WithMany()
         .HasForeignKey(c => c.ElectionId)
         .OnDelete(DeleteBehavior.Cascade);
    }
}
