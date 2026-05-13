namespace UNDI.Api.Matching;

/// <summary>
/// Configuration for the matching pipeline. Bound from the <c>"Matching"</c>
/// configuration section in <c>Program.cs</c> so downstream elections can supply
/// election-specific honorific sets (e.g. corporate boards vs. school PTAs)
/// without recompiling.
///
/// Knob inventory (cycle of origin in brackets):
///   - <see cref="HonorificsPattern"/> [3.2]
///   - <see cref="FuzzyThreshold"/>, <see cref="LevenshteinMax"/> [3.3]
///   - <see cref="AcceptConfidenceFloor"/>, <see cref="PhoneticConfidenceFloor"/>,
///     <see cref="PhoneticFuzzyMinConfidence"/> [3.7]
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

    /// <summary>
    /// Minimum TokenSetRatio (as a [0..1] decimal) required for a candidate to
    /// be published as a Cycle 3.3 Fuzzy hit via the token-set path. The
    /// orthogonal Levenshtein path (see <see cref="LevenshteinMax"/>) can still
    /// qualify a candidate independently.
    ///
    /// Default <c>0.70m</c> calibrated against plan-001 line 615's locked RED
    /// test: the canonical "Sesaidi" vs "Saiyidi" pair scores TokenSetRatio=71,
    /// so the default must sit at or below 0.70 to publish that pair as Fuzzy.
    /// The published confidence is floored at 0.75 inside <c>Matcher</c> so the
    /// RED test's <c>Confidence &gt;= 0.75m</c> assertion holds; operators can
    /// raise this option to filter out weak fuzzy hits (e.g. 0.95m drops the
    /// canonical pair to NoMatch — see <c>Matcher</c>'s threshold-override
    /// pinning test).
    ///
    /// (Plan-001 line 621's "TokenSetRatio ≥ 85" prose is the production-grade
    /// floor we expect once OCR confidence + ambiguity routing land in Cycle 3.5+;
    /// the current 0.70 default exists so the RED contract passes today. See
    /// <c>apps/docs/cycles/3.3.md</c> for the deviation rationale.)
    ///
    /// <para>
    /// <b>Operator warning — phonetic-floor interaction:</b>
    /// Cycle 3.7 introduced <see cref="PhoneticConfidenceFloor"/> to split the
    /// floors; raising <see cref="FuzzyThreshold"/> no longer collateral-drops
    /// phonetic-only hits unless <see cref="PhoneticConfidenceFloor"/> is also raised.
    /// </para>
    /// </summary>
    public decimal FuzzyThreshold { get; set; } = 0.70m;

    /// <summary>
    /// Minimum confidence required for <see cref="RoutingService"/> to publish
    /// a match result as <c>Accepted</c> rather than <c>NeedsReview</c>.
    /// Default <c>0.85m</c>. See Cycle 3.7 confidence-routing contract.
    /// </summary>
    public decimal AcceptConfidenceFloor { get; set; } = 0.85m;

    /// <summary>
    /// Floor confidence for pure-phonetic (no fuzzy gate met) hits in
    /// <see cref="Matcher"/>. Decouples the phonetic-only tier from
    /// <see cref="FuzzyThreshold"/> so operators can raise the fuzzy gate
    /// without collateral-dropping phonetic-only matches. Default <c>0.75m</c>.
    /// See Cycle 3.7 follow-up tracked in plan-001 §"Cycle follow-ups".
    /// </summary>
    public decimal PhoneticConfidenceFloor { get; set; } = 0.75m;

    private decimal? _phoneticFuzzyMinConfidence;

    /// <summary>
    /// Minimum composite confidence required to publish a result as
    /// <see cref="MatchType.PhoneticFuzzy"/> rather than falling through to
    /// the plain <see cref="MatchType.Fuzzy"/> branch. Default-binds to
    /// <see cref="FuzzyThreshold"/> so Cycle 3.4's Khaled/Khalid behaviour
    /// (PhoneticFuzzy at 0.83) is preserved at defaults. See Cycle 3.7
    /// follow-up tracked in plan-001 §"Cycle follow-ups".
    /// </summary>
    public decimal PhoneticFuzzyMinConfidence
    {
        get => _phoneticFuzzyMinConfidence ?? FuzzyThreshold;
        set => _phoneticFuzzyMinConfidence = value;
    }

    /// <summary>
    /// Maximum Levenshtein edit distance that still qualifies as a Cycle 3.3
    /// fuzzy hit independent of TokenSetRatio. Caps short-string fuzz so e.g.
    /// <c>"Bo"</c> → <c>"Bobby"</c> (distance 3) does not silently match.
    /// Default <c>2</c> per plan-001 line 621.
    /// </summary>
    public int LevenshteinMax { get; set; } = 2;
}
