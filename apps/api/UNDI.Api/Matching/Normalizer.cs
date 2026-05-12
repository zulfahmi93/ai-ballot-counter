using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace UNDI.Api.Matching;

/// <summary>
/// Prepares a raw written name for comparison by the matcher pipeline.
/// Cycle 3.1: trim + lowercase (invariant culture).
/// Cycle 3.2: honorific strip + NFD diacritic removal; honorific list is
/// configurable via <see cref="MatchingOptions.HonorificsPattern"/>.
/// </summary>
public static partial class Normalizer
{
    /// <summary>
    /// Source-generated regex that strips the default Malay honorific token and the
    /// whitespace that follows it. Anchored at the start of the (already-lowered)
    /// input so a middle-of-name token is never stripped (e.g. <c>"Carl Asna"</c>
    /// keeps its leading <c>c</c>). The optional dot variants cover <c>"dr."</c>,
    /// <c>"pn."</c>, etc.
    ///
    /// Kept identical to <see cref="MatchingOptions.HonorificsPattern"/>'s default
    /// so the default <see cref="Prepare(string)"/> path uses the source-generated
    /// (no per-call allocation) regex.
    /// </summary>
    [GeneratedRegex(
        @"^(cikgu|pn\.?|c\.?|pak|puan|tuan|dr\.?|prof\.?|en\.?)\s+",
        RegexOptions.CultureInvariant)]
    private static partial Regex DefaultHonorificRegex();

    /// <summary>
    /// Cache of compiled regexes keyed by pattern, for the
    /// <see cref="Prepare(string, MatchingOptions)"/> overload. Bounded in practice
    /// by the (small) number of distinct election-specific patterns an instance
    /// will see — typically 1.
    /// </summary>
    private static readonly ConcurrentDictionary<string, Regex> CompiledRegexCache = new();

    /// <summary>
    /// Normalizes <paramref name="input"/> for matching using the default honorific
    /// set (see <see cref="MatchingOptions.HonorificsPattern"/>'s default value).
    ///
    /// Contract (locked in Cycle 3.1 architect verdict §4):
    ///   - null  → <see cref="ArgumentNullException"/>
    ///   - ""    → ""
    ///   - Idempotent: Prepare(Prepare(x)) == Prepare(x) for all valid x
    ///
    /// Pipeline order (chosen so the operation is idempotent and so honorific
    /// stripping sees post-diacritic text — a future "Cïkgu" stays catchable):
    ///   1. lowercase (invariant culture)
    ///   2. NFD decompose → drop NonSpacingMark code points → recompose
    ///   3. strip leading honorific token + trailing whitespace
    ///   4. trim leftover whitespace
    /// </summary>
    /// <exception cref="ArgumentNullException">When <paramref name="input"/> is null.</exception>
    public static string Prepare(string input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (input.Length == 0)
        {
            return string.Empty;
        }

        var lowered = input.ToLowerInvariant();
        var stripped = StripDiacritics(lowered);
        var withoutHonorific = DefaultHonorificRegex().Replace(stripped, string.Empty);
        return withoutHonorific.Trim();
    }

    /// <summary>
    /// Normalizes <paramref name="input"/> using an election-specific honorific
    /// pattern supplied by <paramref name="options"/>. Same idempotence + null
    /// contract as <see cref="Prepare(string)"/>; the override applies only when
    /// the pattern differs from the locked default.
    /// </summary>
    /// <exception cref="ArgumentNullException">
    /// When <paramref name="input"/> or <paramref name="options"/> is null.
    /// </exception>
    public static string Prepare(string input, MatchingOptions options)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(options);

        if (input.Length == 0)
        {
            return string.Empty;
        }

        var lowered = input.ToLowerInvariant();
        var stripped = StripDiacritics(lowered);
        var honorificRegex = CompiledRegexCache.GetOrAdd(
            options.HonorificsPattern,
            static pattern => new Regex(pattern, RegexOptions.CultureInvariant | RegexOptions.Compiled));
        var withoutHonorific = honorificRegex.Replace(stripped, string.Empty);
        return withoutHonorific.Trim();
    }

    /// <summary>
    /// Removes combining diacritic marks via Unicode NFD decomposition.
    /// Filters out <see cref="UnicodeCategory.NonSpacingMark"/> code points, then
    /// recomposes to NFC so the result is a canonical, idempotent string.
    /// </summary>
    private static string StripDiacritics(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(ch);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
