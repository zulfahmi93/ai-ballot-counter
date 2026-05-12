using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Persistence.Configurations;

internal sealed class BallotCellConfiguration : IEntityTypeConfiguration<BallotCell>
{
    public void Configure(EntityTypeBuilder<BallotCell> b)
    {
        b.HasKey(bc => bc.Id);
        b.Property(bc => bc.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        b.Property(bc => bc.BallotId).HasColumnName("ballot_id").IsRequired();
        b.Property(bc => bc.CategoryId).HasColumnName("category_id").IsRequired();
        b.Property(bc => bc.RawOcrText).HasColumnName("raw_ocr_text");
        b.Property(bc => bc.SuggestedCandidateId).HasColumnName("suggested_candidate_id");
        b.Property(bc => bc.Confidence).HasColumnName("confidence").HasColumnType("numeric(4,3)");
        // No HasDefaultValue — DB default 'needs_review' is the single source of truth
        b.Property(bc => bc.Status).HasColumnName("status").IsRequired();
        b.Property(bc => bc.RosakReason).HasColumnName("rosak_reason");
        b.Property(bc => bc.OverrideCandidateId).HasColumnName("override_candidate_id");
        b.Property(bc => bc.OverrideBy).HasColumnName("override_by");
        b.Property(bc => bc.OverrideAt).HasColumnName("override_at");
        b.Property(bc => bc.UpdatedAt)
         .HasColumnName("updated_at")
         .HasDefaultValueSql("now()")
         .ValueGeneratedOnAddOrUpdate();

        // Ballot FK — cascade: deleting a ballot deletes its cells
        b.HasOne(bc => bc.Ballot)
         .WithMany()
         .HasForeignKey(bc => bc.BallotId)
         .OnDelete(DeleteBehavior.Cascade);

        // Category FK — restrict: category cannot be deleted while cells reference it
        b.HasOne(bc => bc.Category)
         .WithMany()
         .HasForeignKey(bc => bc.CategoryId)
         .OnDelete(DeleteBehavior.Restrict);

        // SuggestedCandidate — no reverse collection on Candidate
        b.HasOne(bc => bc.SuggestedCandidate)
         .WithMany()
         .HasForeignKey(bc => bc.SuggestedCandidateId)
         .OnDelete(DeleteBehavior.SetNull);

        // OverrideCandidate — no reverse collection on Candidate
        b.HasOne(bc => bc.OverrideCandidate)
         .WithMany()
         .HasForeignKey(bc => bc.OverrideCandidateId)
         .OnDelete(DeleteBehavior.SetNull);

        // OverrideBy profile FK
        b.HasOne(bc => bc.OverrideByProfile)
         .WithMany()
         .HasForeignKey(bc => bc.OverrideBy)
         .OnDelete(DeleteBehavior.SetNull);
    }
}
