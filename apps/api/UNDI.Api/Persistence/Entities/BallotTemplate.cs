using System.ComponentModel.DataAnnotations.Schema;

namespace UNDI.Api.Persistence.Entities;

[Table("ballot_templates")]
public class BallotTemplate
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("org_id")]
    public Guid? OrgId { get; set; }

    [Column("name")]
    public string Name { get; set; } = string.Empty;

    [Column("description")]
    public string? Description { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }

    public Organisation? Organisation { get; set; }
}
