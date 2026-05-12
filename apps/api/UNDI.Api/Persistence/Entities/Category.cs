using System.ComponentModel.DataAnnotations.Schema;

namespace UNDI.Api.Persistence.Entities;

[Table("categories")]
public class Category
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("template_id")]
    public Guid TemplateId { get; set; }

    [Column("title")]
    public string Title { get; set; } = string.Empty;

    [Column("required_group")]
    public string? RequiredGroup { get; set; }

    [Column("display_order")]
    public int DisplayOrder { get; set; }

    [Column("required")]
    public bool Required { get; set; }

    [Column("updated_at")]
    [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
    public DateTimeOffset UpdatedAt { get; set; }

    public BallotTemplate? Template { get; set; }
}
