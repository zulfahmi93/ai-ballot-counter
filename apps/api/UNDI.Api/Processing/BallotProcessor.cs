using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace UNDI.Api.Processing;

/// <summary>
/// Background service that drains the <see cref="Channel{BallotJob}"/> and
/// dispatches each job to a fresh DI scope containing
/// <see cref="IBallotProcessingService"/>. One scope per job ensures
/// ApplicationDbContext is not shared across concurrent jobs.
/// Architect §6 — Cycle 3.9 (locked).
/// SingleReader = true in the channel options; this service is the sole reader.
/// </summary>
public sealed class BallotProcessor : BackgroundService
{
    private readonly ChannelReader<BallotJob> _reader;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BallotProcessor> _logger;

    public BallotProcessor(
        ChannelReader<BallotJob> reader,
        IServiceScopeFactory scopeFactory,
        ILogger<BallotProcessor> logger)
    {
        _reader = reader;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("BallotProcessor started.");

        await foreach (var job in _reader.ReadAllAsync(stoppingToken))
        {
            _logger.LogInformation("Processing ballot job {BallotId}", job.BallotId);

            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IBallotProcessingService>();

            try
            {
                await service.ProcessAsync(job, stoppingToken);
            }
            catch (Exception ex)
            {
                // ProcessAsync is expected to absorb its own exceptions and persist
                // the Error status. A leak here is a programming bug — log and continue
                // so the channel is not abandoned.
                _logger.LogError(ex, "Unhandled exception escaped BallotProcessingService for ballot {BallotId}", job.BallotId);
            }
        }

        _logger.LogInformation("BallotProcessor stopped.");
    }
}
