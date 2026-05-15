namespace UNDI.Api.Ocr;

/// <summary>
/// Request sent to the Python OCR service. Serialized as snake_case JSON via
/// <see cref="System.Text.Json.JsonNamingPolicy.SnakeCaseLower"/>.
/// Architect §2 — Cycle 3.9 (locked).
/// </summary>
public record OcrRequest(
    string ImageUrl,
    string ElectionId,
    IReadOnlyList<OcrCategory> Categories,
    IReadOnlyList<OcrBallotValue> BallotValues);

/// <summary>
/// Category descriptor sent to the OCR service so it can label each cell
/// by category. RequiredGroup may be null for unrestricted categories.
/// Architect §2 — Cycle 3.9.
/// </summary>
public record OcrCategory(
    string Id,
    string Title,
    string? RequiredGroup);

/// <summary>
/// A single candidate (ballot value) sent to the OCR service for matching.
/// Architect §2 — Cycle 3.9.
/// </summary>
public record OcrBallotValue(
    string Id,
    string FullName,
    IReadOnlyList<string> Aliases);

/// <summary>
/// Response returned by the Python OCR service. Contains one
/// <see cref="CellResult"/> per voting category on the ballot.
/// Architect §2 — Cycle 3.9.
/// </summary>
public sealed class OcrResponse
{
    public IReadOnlyList<CellResult> Cells { get; init; } = Array.Empty<CellResult>();
}

/// <summary>
/// OCR result for a single ballot cell. Wire format is snake_case JSON matching
/// the Python <c>CellResult</c> Pydantic model. Architect §2 — Cycle 3.9.
/// </summary>
/// <param name="CategoryId">The category this cell belongs to (UUID string).</param>
/// <param name="RawText">Verbatim handwritten text read from the ballot.</param>
/// <param name="MatchedValueId">Python-matched candidate ID, or null when unmatched. Informational — C# Matcher re-matches against RawText.</param>
/// <param name="MatchedValueName">Full name of the Python-matched candidate, or null.</param>
/// <param name="Confidence">Confidence ∈ [0, 1].</param>
/// <param name="Rosak">True when the cell is illegible or spoiled.</param>
/// <param name="MultiName">True when multiple names are written in the cell.</param>
public record CellResult(
    Guid CategoryId,
    string RawText,
    string? MatchedValueId,
    string? MatchedValueName,
    decimal Confidence,
    bool Rosak,
    bool MultiName);
