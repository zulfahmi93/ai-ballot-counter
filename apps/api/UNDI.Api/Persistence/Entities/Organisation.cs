using System.ComponentModel.DataAnnotations.Schema;

namespace UNDI.Api.Persistence.Entities;

[Table("organisations")]
public class Organisation
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("name")]
    public string Name { get; set; } = string.Empty;

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }
}
