using System.ComponentModel.DataAnnotations.Schema;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Persistence.Entities;

[Table("audit_log")]
public class AuditLog
{
    [Column("id")]
    public long Id { get; set; }

    [Column("cell_id")]
    public Guid CellId { get; set; }

    [Column("actor_id")]
    public Guid? ActorId { get; set; }

    [Column("action")]
    public AuditAction Action { get; set; }

    [Column("from_candidate_id")]
    public Guid? FromCandidateId { get; set; }

    [Column("to_candidate_id")]
    public Guid? ToCandidateId { get; set; }

    [Column("notes")]
    public string? Notes { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }

    public BallotCell? Cell { get; set; }

    public Profile? Actor { get; set; }

    public Candidate? FromCandidate { get; set; }

    public Candidate? ToCandidate { get; set; }
}
