using System.ComponentModel.DataAnnotations.Schema;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Persistence.Entities;

[Table("elections")]
public class Election
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("org_id")]
    public Guid OrgId { get; set; }

    [Column("template_id")]
    public Guid TemplateId { get; set; }

    [Column("name")]
    public string Name { get; set; } = string.Empty;

    [Column("status")]
    public ElectionStatus Status { get; set; }

    [Column("group_policy")]
    public GroupPolicy GroupPolicy { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }

    [Column("updated_at")]
    [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
    public DateTimeOffset UpdatedAt { get; set; }

    public Organisation? Organisation { get; set; }

    public BallotTemplate? Template { get; set; }
}
