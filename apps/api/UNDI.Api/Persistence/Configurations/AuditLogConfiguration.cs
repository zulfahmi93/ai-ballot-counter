using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Persistence.Configurations;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.HasKey(al => al.Id);
        b.Property(al => al.Id).HasColumnName("id").ValueGeneratedOnAdd();
        b.Property(al => al.CellId).HasColumnName("cell_id").IsRequired();
        b.Property(al => al.ActorId).HasColumnName("actor_id");
        b.Property(al => al.Action).HasColumnName("action").IsRequired();
        b.Property(al => al.FromCandidateId).HasColumnName("from_candidate_id");
        b.Property(al => al.ToCandidateId).HasColumnName("to_candidate_id");
        b.Property(al => al.Notes).HasColumnName("notes");
        b.Property(al => al.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");

        b.HasOne(al => al.Cell)
         .WithMany()
         .HasForeignKey(al => al.CellId)
         .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(al => al.Actor)
         .WithMany()
         .HasForeignKey(al => al.ActorId)
         .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(al => al.FromCandidate)
         .WithMany()
         .HasForeignKey(al => al.FromCandidateId)
         .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(al => al.ToCandidate)
         .WithMany()
         .HasForeignKey(al => al.ToCandidateId)
         .OnDelete(DeleteBehavior.SetNull);
    }
}
