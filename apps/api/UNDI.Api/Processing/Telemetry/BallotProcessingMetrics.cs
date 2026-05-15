using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace UNDI.Api.Processing.Telemetry;

/// <summary>
/// Outcome tag values emitted to OpenTelemetry metrics. Mapped to snake_case
/// strings for the <c>outcome</c> tag. Architect §9 — Cycle 3.9 (locked).
/// </summary>
public enum BallotProcessingOutcome
{
    Success,
    QuotaExceeded,
    NetworkError,
    ParseError,
    Unexpected,
}

/// <summary>
/// OpenTelemetry metrics singleton for the ballot processing pipeline.
/// Emits two instruments:
/// <list type="bullet">
///   <item><c>undi_ballot_jobs_total</c> — Counter&lt;long&gt;</item>
///   <item><c>undi_ballot_processing_duration_seconds</c> — Histogram&lt;double&gt;</item>
/// </list>
/// Tags: <c>election_id</c> (string), <c>outcome</c> (snake_case string).
/// Architect §9 — Cycle 3.9 (locked).
/// </summary>
public sealed class BallotProcessingMetrics
{
    private static readonly string[] OutcomeNames =
    {
        "success",
        "quota_exceeded",
        "network_error",
        "parse_error",
        "unexpected",
    };

    private readonly Counter<long> _jobsTotal;
    private readonly Histogram<double> _duration;

    public BallotProcessingMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create("UNDI.Api.Processing", "1.0");
        _jobsTotal = meter.CreateCounter<long>("undi_ballot_jobs_total");
        _duration = meter.CreateHistogram<double>(
            "undi_ballot_processing_duration_seconds",
            unit: "s");
    }

    /// <summary>
    /// No-op constructor for tests that use the 2-arg
    /// <see cref="BallotProcessingService"/> convenience ctor.
    /// </summary>
    internal BallotProcessingMetrics()
    {
        var meter = new Meter("UNDI.Api.Processing.NoOp", "1.0");
        _jobsTotal = meter.CreateCounter<long>("undi_ballot_jobs_total_noop");
        _duration = meter.CreateHistogram<double>("undi_ballot_processing_duration_seconds_noop", unit: "s");
    }

    /// <summary>
    /// Records a completed (success or failed) ballot job.
    /// </summary>
    public void RecordJobCompleted(Guid electionId, BallotProcessingOutcome outcome, TimeSpan duration)
    {
        var tags = new TagList
        {
            { "election_id", electionId.ToString() },
            { "outcome", OutcomeNames[(int)outcome] },
        };

        _jobsTotal.Add(1, tags);
        _duration.Record(duration.TotalSeconds, tags);
    }
}
