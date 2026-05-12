using Microsoft.EntityFrameworkCore;
using UNDI.Api.Persistence.Entities;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Persistence;

/// <summary>
/// EF Core DbContext for the UNDI domain.
/// Migrations live in supabase/migrations/. Do not run <c>dotnet ef migrations add</c>.
/// </summary>
public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Organisation> Organisations => Set<Organisation>();
    public DbSet<BallotTemplate> BallotTemplates => Set<BallotTemplate>();
    public DbSet<Election> Elections => Set<Election>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Candidate> Candidates => Set<Candidate>();
    public DbSet<Ballot> Ballots => Set<Ballot>();
    public DbSet<BallotCell> BallotCells => Set<BallotCell>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Profile is Supabase-managed; expose for FK resolution but callers rarely query it directly.
    public DbSet<Profile> Profiles => Set<Profile>();

    /// <summary>
    /// Returns candidates eligible for a given category in a given election.
    /// Strict mode invokes the <c>candidate_eligible_for_category</c> SQL helper
    /// defined in supabase/migrations/001_init.sql.
    /// Permissive mode returns all candidates for the election without filtering.
    /// </summary>
    public async Task<List<Candidate>> GetEligibleCandidatesAsync(
        Guid categoryId,
        Guid electionId,
        GroupPolicy policy,
        CancellationToken ct = default)
    {
        if (policy == GroupPolicy.Strict)
        {
            return await Candidates
                .FromSqlInterpolated($@"
                    SELECT cand.*
                    FROM candidates cand
                    WHERE cand.election_id = {electionId}
                      AND candidate_eligible_for_category(cand.id, {categoryId})")
                .AsNoTracking()
                .ToListAsync(ct);
        }

        // Permissive: no group filter — return all candidates for the election
        return await Candidates
            .AsNoTracking()
            .Where(c => c.ElectionId == electionId)
            .ToListAsync(ct);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        // Register the snake_case string converter for each enum.
        // EF Core's default EnumToStringConverter uses enum.ToString() which gives
        // PascalCase — the DB CHECK constraints expect snake_case (e.g. "needs_review").
        configurationBuilder
            .Properties<ElectionStatus>()
            .HaveConversion<SnakeCaseEnumConverter<ElectionStatus>>();

        configurationBuilder
            .Properties<GroupPolicy>()
            .HaveConversion<SnakeCaseEnumConverter<GroupPolicy>>();

        configurationBuilder
            .Properties<BallotStatus>()
            .HaveConversion<SnakeCaseEnumConverter<BallotStatus>>();

        configurationBuilder
            .Properties<BallotCellStatus>()
            .HaveConversion<SnakeCaseEnumConverter<BallotCellStatus>>();

        configurationBuilder
            .Properties<RosakReason>()
            .HaveConversion<SnakeCaseEnumConverter<RosakReason>>();

        configurationBuilder
            .Properties<AuditAction>()
            .HaveConversion<SnakeCaseEnumConverter<AuditAction>>();

        configurationBuilder
            .Properties<ProfileRole>()
            .HaveConversion<SnakeCaseEnumConverter<ProfileRole>>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
