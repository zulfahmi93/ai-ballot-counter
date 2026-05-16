using System.Net;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using UNDI.Api.Persistence.Enums;
using UNDI.Api.Tests.Endpoints;
using UNDI.Api.Tests.Endpoints.Helpers;

namespace UNDI.Api.Tests.Middleware;

/// <summary>
/// Verifies the contract for first-request profile seeding:
/// on the first authenticated request with a given JWT sub,
/// a row is inserted into <c>profiles</c> with role='reviewer' and
/// org_id=null. Subsequent requests with the same sub are no-ops
/// (no overwrite, no duplicate). Concurrent first requests must not
/// produce duplicates.
/// </summary>
[Collection(nameof(EndpointsCollection))]
public sealed class ProfileSeedingMiddlewareTests : IAsyncLifetime
{
    private readonly EndpointsFixture _factory;

    public ProfileSeedingMiddlewareTests(EndpointsFixture factory)
    {
        _factory = factory;
    }

    public async Task InitializeAsync()
    {
        await _factory.ResetDatabaseAsync();
    }

    public async Task DisposeAsync()
    {
        await Task.CompletedTask;
    }

    /// <summary>
    /// Auth.users row must exist before profiles can FK to it. The test
    /// stub schema (PostgresFixture) leaves the auth.users table empty;
    /// each test that exercises profile seeding must insert the parent row.
    /// </summary>
    private async Task EnsureAuthUserAsync(Guid sub)
    {
        await using var ctx = _factory.CreateDbContext();
        await ctx.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO auth.users (id) VALUES ({sub}) ON CONFLICT (id) DO NOTHING");
    }

    [Fact]
    public async Task NewSub_FirstRequest_SeedsProfileWithReviewerRoleAndNullOrg()
    {
        // Arrange — fresh sub the database has never seen
        var sub = Guid.NewGuid();
        await EnsureAuthUserAsync(sub);

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");
        client.DefaultRequestHeaders.Add(TestAuthHandler.SubHeader, sub.ToString());

        // Seed minimal data so we can hit an authenticated 200 route.
        await using var seedCtx = _factory.CreateDbContext();
        var seed = await SeedHelper.SeedElection(seedCtx, 0, 0);

        // Act — any authenticated endpoint will do; ListCandidates returns 200.
        var response = await client.GetAsync($"/api/elections/{seed.ElectionId}/candidates");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // Assert — the middleware inserted the row.
        await using var ctx = _factory.CreateDbContext();
        var profile = await ctx.Profiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == sub);
        profile.Should().NotBeNull();
        profile!.Role.Should().Be(ProfileRole.Reviewer);
        profile.OrgId.Should().BeNull();
    }

    [Fact]
    public async Task RepeatedRequest_DoesNotOverwriteExistingRole()
    {
        // Arrange — pre-seed the profile as an admin attached to an org.
        var sub = Guid.NewGuid();
        await EnsureAuthUserAsync(sub);

        Guid orgId;
        await using (var setupCtx = _factory.CreateDbContext())
        {
            var seed = await SeedHelper.SeedElection(setupCtx, 0, 0);
            orgId = seed.OrganisationId;
            // Use raw SQL to bypass any future entity defaults and lock the
            // assertion to admin/<orgId>.
            await setupCtx.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO profiles (id, org_id, role) VALUES ({sub}, {orgId}, 'admin')");
        }

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");
        client.DefaultRequestHeaders.Add(TestAuthHandler.SubHeader, sub.ToString());

        // Act — drive a second authenticated request. The middleware MUST
        // NOT reset role to 'reviewer' or null org_id.
        await using var ctxForSeed = _factory.CreateDbContext();
        var routeSeed = await ctxForSeed.Elections.Select(e => e.Id).FirstAsync();
        var response = await client.GetAsync($"/api/elections/{routeSeed}/candidates");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // Assert — exactly one row, still admin, still pointing at the org.
        await using var ctx = _factory.CreateDbContext();
        var rows = await ctx.Profiles.AsNoTracking()
            .Where(p => p.Id == sub)
            .ToListAsync();
        rows.Should().HaveCount(1);
        rows[0].Role.Should().Be(ProfileRole.Admin);
        rows[0].OrgId.Should().Be(orgId);
    }

    [Fact]
    public async Task ConcurrentFirstRequests_ProduceExactlyOneRow()
    {
        // Arrange — fresh sub, never seen by the database.
        var sub = Guid.NewGuid();
        await EnsureAuthUserAsync(sub);

        await using (var seedCtx = _factory.CreateDbContext())
        {
            await SeedHelper.SeedElection(seedCtx, 0, 0);
        }

        Guid electionId;
        await using (var lookupCtx = _factory.CreateDbContext())
        {
            electionId = await lookupCtx.Elections.Select(e => e.Id).FirstAsync();
        }

        // Five separate HttpClients so each request travels over its own
        // connection (TestServer pools per-client). A single shared client
        // can serialise requests on a single connection and mask races.
        const int parallelism = 5;
        var clients = new List<HttpClient>(parallelism);
        for (var i = 0; i < parallelism; i++)
        {
            var c = _factory.CreateClient();
            c.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");
            c.DefaultRequestHeaders.Add(TestAuthHandler.SubHeader, sub.ToString());
            clients.Add(c);
        }

        try
        {
            // Act — fire all five concurrently.
            var responses = await Task.WhenAll(
                clients.Select(c => c.GetAsync($"/api/elections/{electionId}/candidates")));

            foreach (var r in responses)
            {
                r.StatusCode.Should().Be(HttpStatusCode.OK);
            }

            // Assert — single row exists.
            await using var ctx = _factory.CreateDbContext();
            var count = await ctx.Profiles.AsNoTracking()
                .CountAsync(p => p.Id == sub);
            count.Should().Be(1);
        }
        finally
        {
            foreach (var c in clients) c.Dispose();
        }
    }
}
