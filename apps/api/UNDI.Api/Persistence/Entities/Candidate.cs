using System.ComponentModel.DataAnnotations.Schema;

namespace UNDI.Api.Persistence.Entities;

[Table("candidates")]
public class Candidate
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("election_id")]
    public Guid ElectionId { get; set; }

    [Column("full_name")]
    public string FullName { get; set; } = string.Empty;

    [Column("groups")]
    public string[] Groups { get; set; } = [];

    [Column("aliases")]
    public string[] Aliases { get; set; } = [];

    [Column("updated_at")]
    [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
    public DateTimeOffset UpdatedAt { get; set; }

    public Election? Election { get; set; }
}
