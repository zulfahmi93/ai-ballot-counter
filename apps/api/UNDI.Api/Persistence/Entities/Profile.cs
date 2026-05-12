using System.ComponentModel.DataAnnotations.Schema;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Persistence.Entities;

[Table("profiles")]
public class Profile
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("org_id")]
    public Guid? OrgId { get; set; }

    [Column("role")]
    public ProfileRole? Role { get; set; }

    public Organisation? Organisation { get; set; }
}
