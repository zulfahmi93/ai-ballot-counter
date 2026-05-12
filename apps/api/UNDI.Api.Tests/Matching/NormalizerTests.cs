using FluentAssertions;
using UNDI.Api.Matching;

namespace UNDI.Api.Tests.Matching;

/// <summary>
/// Unit tests for <see cref="Normalizer.Prepare"/> (Cycle 3.1).
/// Pins the 3.1 minimum contract so that Cycle 3.2 can extend without regression.
/// All tests are pure in-memory — no I/O.
/// </summary>
public sealed class NormalizerTests
{
    // -------------------------------------------------------------------------
    // Null guard
    // -------------------------------------------------------------------------

    [Fact]
    public void Prepare_Null_Throws()
    {
        // A null input is a programming error; the normalizer must reject it
        // explicitly rather than NPE somewhere deeper in the pipeline.
        Action act = () => Normalizer.Prepare(null!);

        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("input");
    }

    // -------------------------------------------------------------------------
    // Empty string passthrough
    // -------------------------------------------------------------------------

    [Fact]
    public void Prepare_EmptyString_ReturnsEmpty()
    {
        // An empty written cell is legitimate (voter left the field blank).
        // The normalizer must not crash or mutate it.
        Normalizer.Prepare("").Should().Be("");
    }

    // -------------------------------------------------------------------------
    // Trim + lowercase (3.1 minimum behavior)
    // -------------------------------------------------------------------------

    [Fact]
    public void Prepare_TrimAndLowercase()
    {
        // Locks the minimum normalization so the exact-match tests in MatcherTests
        // work correctly. Cycle 3.2 will add honorific strip + diacritic removal on
        // top — this test must stay green through that cycle.
        Normalizer.Prepare("  Alice  ").Should().Be("alice");
    }

    // -------------------------------------------------------------------------
    // Idempotence — hard contract for the whole pipeline
    // -------------------------------------------------------------------------

    [Fact]
    public void Prepare_IsIdempotent()
    {
        // Any downstream code that calls Prepare twice must get the same answer.
        // This is a hard invariant: once normalized, re-normalizing changes nothing.
        var once = Normalizer.Prepare("  Alice  ");
        var twice = Normalizer.Prepare(once);

        twice.Should().Be(once);
    }
}
