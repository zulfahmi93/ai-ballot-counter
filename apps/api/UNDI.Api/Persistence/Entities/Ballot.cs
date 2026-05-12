using System.ComponentModel.DataAnnotations.Schema;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Persistence.Entities;

[Table("ballots")]
public class Ballot
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("election_id")]
    public Guid ElectionId { get; set; }

    [Column("image_url")]
    public string ImageUrl { get; set; } = string.Empty;

    [Column("status")]
    public BallotStatus Status { get; set; }

    [Column("error_message")]
    public string? ErrorMessage { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }

    [Column("updated_at")]
    [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
    public DateTimeOffset UpdatedAt { get; set; }

    public Election? Election { get; set; }
}
