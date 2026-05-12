namespace UNDI.Api.Matching;

/// <summary>
/// Prepares a raw written name for comparison by the matcher pipeline.
/// Cycle 3.1: trim + lowercase (invariant culture).
/// Cycle 3.2: honorific strip + NFD diacritic removal.
/// </summary>
public static class Normalizer
{
    /// <summary>
    /// Normalizes <paramref name="input"/> for matching.
    /// Contract:
    ///   - null  → <see cref="ArgumentNullException"/>
    ///   - ""    → ""
    ///   - Idempotent: Prepare(Prepare(x)) == Prepare(x) for all valid x
    /// </summary>
    /// <exception cref="ArgumentNullException">When <paramref name="input"/> is null.</exception>
    public static string Prepare(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return input.Trim().ToLowerInvariant();
    }
}
