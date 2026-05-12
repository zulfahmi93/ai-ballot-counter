using System.ComponentModel.DataAnnotations.Schema;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Persistence.Entities;

[Table("ballot_cells")]
public class BallotCell
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("ballot_id")]
    public Guid BallotId { get; set; }

    [Column("category_id")]
    public Guid CategoryId { get; set; }

    [Column("raw_ocr_text")]
    public string? RawOcrText { get; set; }

    [Column("suggested_candidate_id")]
    public Guid? SuggestedCandidateId { get; set; }

    [Column("confidence")]
    public decimal? Confidence { get; set; }

    [Column("status")]
    public BallotCellStatus Status { get; set; }

    [Column("rosak_reason")]
    public RosakReason? RosakReason { get; set; }

    [Column("override_candidate_id")]
    public Guid? OverrideCandidateId { get; set; }

    [Column("override_by")]
    public Guid? OverrideBy { get; set; }

    [Column("override_at")]
    public DateTimeOffset? OverrideAt { get; set; }

    [Column("updated_at")]
    [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
    public DateTimeOffset UpdatedAt { get; set; }

    public Ballot? Ballot { get; set; }

    public Category? Category { get; set; }

    public Candidate? SuggestedCandidate { get; set; }

    public Candidate? OverrideCandidate { get; set; }

    public Profile? OverrideByProfile { get; set; }
}
