namespace UNDI.Api.Matching;

/// <summary>
/// Configuration for the matching pipeline. Bound from the <c>"Matching"</c>
/// configuration section in <c>Program.cs</c> so downstream elections can supply
/// election-specific honorific sets (e.g. corporate boards vs. school PTAs)
/// without recompiling.
///
/// Future cycles will extend this type:
///   - 3.3 fuzzy thresholds (FuzzyThreshold, LevenshteinMax)
///   - 3.7 confidence routing thresholds
/// </summary>
public sealed class MatchingOptions
{
    /// <summary>
    /// Section name used by <see cref="Microsoft.Extensions.Configuration.IConfiguration"/>
    /// when binding via <c>builder.Configuration.GetSection(MatchingOptions.SectionName)</c>.
    /// </summary>
    public const string SectionName = "Matching";

    /// <summary>
    /// Regular expression that matches a leading honorific token plus its trailing
    /// whitespace. The pattern is applied case-insensitively against the already-
    /// lowered input and must be anchored with <c>^</c> so it never strips a
    /// mid-name token (e.g. <c>"Carl Asna"</c>).
    ///
    /// Default covers the Malay honorifics observed in the legacy review.py corpus:
    /// <c>cikgu</c>, <c>pn</c>/<c>pn.</c>, <c>c</c>/<c>c.</c>, <c>pak</c>, <c>puan</c>,
    /// <c>tuan</c>, <c>dr</c>/<c>dr.</c>, <c>prof</c>/<c>prof.</c>, <c>en</c>/<c>en.</c>.
    /// Operators can override per election.
    /// </summary>
    public string HonorificsPattern { get; set; } =
        @"^(cikgu|pn\.?|c\.?|pak|puan|tuan|dr\.?|prof\.?|en\.?)\s+";
}
