namespace UNDI.Api.Processing;

/// <summary>
/// Represents a queued ballot processing job. Written to the
/// <see cref="System.Threading.Channels.Channel{T}"/> by API producers;
/// consumed by <see cref="BallotProcessor"/> (the background service).
/// Architect §4 — Cycle 3.9 (locked).
/// Marked <c>public</c> so <c>UNDI.Api.Tests</c> can construct it directly
/// (the project has <c>[InternalsVisibleTo("UNDI.Api.Tests")]</c> so internal
/// would also work, but public is simpler and consistent with the test file).
/// </summary>
public sealed record BallotJob(Guid BallotId);
