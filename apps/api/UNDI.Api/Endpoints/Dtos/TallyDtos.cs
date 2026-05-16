using System.ComponentModel.DataAnnotations.Schema;

namespace UNDI.Api.Endpoints.Dtos;

/// <summary>One category row in GET /api/elections/{id}/tally response.</summary>
public record TallyResponseItem(
    Guid CategoryId,
    string CategoryTitle,
    string? RequiredGroup,
    List<TallyCandidateItem> Candidates);

/// <summary>One candidate+vote-count within a TallyResponseItem.</summary>
public record TallyCandidateItem(
    Guid CandidateId,
    string FullName,
    int Votes);

/// <summary>
/// Internal projection row returned from the tally raw SQL query.
/// Column attributes align with the SQL alias names (snake_case) so that
/// EF Core <c>SqlQueryRaw</c> can map the result set.
/// </summary>
public class TallyRow
{
    [Column("category_id")]
    public Guid CategoryId { get; set; }

    [Column("category_title")]
    public string CategoryTitle { get; set; } = string.Empty;

    [Column("candidate_id")]
    public Guid CandidateId { get; set; }

    [Column("full_name")]
    public string FullName { get; set; } = string.Empty;

    [Column("required_group")]
    public string? RequiredGroup { get; set; }

    [Column("votes")]
    public int Votes { get; set; }
}
