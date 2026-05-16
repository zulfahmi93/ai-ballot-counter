using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UNDI.Api.Persistence;
using UNDI.Api.Tests.Endpoints.Helpers;

namespace UNDI.Api.Tests.Endpoints;

/// <summary>
/// WebApplicationFactory for testing REST endpoints.
/// Configures the test host to:
/// 1. Use the shared PostgresFixture database
/// 2. Replace BallotProcessor with a no-op
/// 3. Replace JWT authentication with TestAuthHandler
/// 4. Stub Supabase Storage calls (via DI replacement)
/// </summary>
public sealed class EndpointsFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgresFixture _postgresFixture;

    public EndpointsFixture()
    {
        _postgresFixture = new PostgresFixture();
    }

    public async Task InitializeAsync()
    {
        await _postgresFixture.InitializeAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _postgresFixture.DisposeAsync();
        await base.DisposeAsync();
    }

    /// <summary>
    /// Returns a fresh ApplicationDbContext bound to the test Postgres container.
    /// </summary>
    public ApplicationDbContext CreateDbContext()
    {
        return _postgresFixture.CreateDbContext();
    }

    /// <summary>
    /// Resets the test database (clears all tables between tests).
    ///
    /// Also re-seeds the default <see cref="TestAuthHandler.UserId"/> row in
    /// <c>auth.users</c> so that the profile-seeding middleware can satisfy
    /// the <c>profiles.id</c> FK on every authenticated test request without
    /// each test having to pre-insert the auth user itself.
    /// </summary>
    public async Task ResetDatabaseAsync()
    {
        await _postgresFixture.ResetAsync();

        await using var ctx = _postgresFixture.CreateDbContext();
        await ctx.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO auth.users (id) VALUES ({Guid.Parse(TestAuthHandler.UserId)}) ON CONFLICT (id) DO NOTHING");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureServices(services =>
        {
            // Replace DbContext with one pointing to the test container.
            // Remove the primary options descriptor, the context itself, AND any
            // IDbContextOptionsConfiguration<ApplicationDbContext> descriptors that
            // EF Core registers internally to hold the options-builder lambda.
            // All three must be stripped; otherwise the production lambda (which throws
            // when DATABASE_URL is absent) can still fire via the configuration chain.
            var toRemove = services
                .Where(d =>
                    d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>)
                    || d.ServiceType == typeof(ApplicationDbContext)
                    || (d.ServiceType.IsGenericType
                        && d.ServiceType.GetGenericTypeDefinition().FullName ==
                           "Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration`1"
                        && d.ServiceType.GenericTypeArguments[0] == typeof(ApplicationDbContext)))
                .ToList();

            foreach (var d in toRemove)
            {
                services.Remove(d);
            }

            services.AddDbContext<ApplicationDbContext>((sp, options) =>
            {
                options.UseNpgsql(_postgresFixture.ConnectionString);
            });

            // Replace BallotProcessor (BackgroundService) with no-op
            // Tests don't want real OCR calls
            var processorDescriptor = services.FirstOrDefault(d =>
                d.ImplementationType?.Name == "BallotProcessor");

            if (processorDescriptor != null)
            {
                services.Remove(processorDescriptor);
            }

            // Add test auth scheme
            services
                .AddAuthentication(TestAuthHandler.Scheme)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                    TestAuthHandler.Scheme, _ => { });

            // Stub the SupabaseStorage named HttpClient to always return 200 OK
            services.AddHttpClient("SupabaseStorage")
                .ConfigurePrimaryHttpMessageHandler(() => new StubHttpMessageHandler());
        });
    }
}

/// <summary>
/// xUnit collection fixture for endpoint tests.
/// Ensures the fixture is created once per collection and shared across test classes.
/// </summary>
[CollectionDefinition(nameof(EndpointsCollection))]
public class EndpointsCollection : ICollectionFixture<EndpointsFixture> { }

/// <summary>
/// A fake HttpMessageHandler that always returns 200 OK with empty body.
/// Used to stub the SupabaseStorage named client in endpoint tests.
/// </summary>
internal sealed class StubHttpMessageHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}"),
        });
    }
}
