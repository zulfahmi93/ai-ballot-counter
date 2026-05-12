using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Respawn;
using Testcontainers.PostgreSql;
using UNDI.Api.Persistence;

namespace UNDI.Api.Tests.Persistence;

/// <summary>
/// Spins up a postgres:16-alpine container once per test collection.
/// Applies the auth schema stub then 001_init.sql. Provides Respawn-based
/// table reset between test classes so tests are isolated without the cost
/// of a full container restart.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("undi")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    private Respawner? _respawner;

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();

        // Auth schema stub — keeps profiles.id FK to auth.users valid
        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = """
                CREATE SCHEMA IF NOT EXISTS auth;
                CREATE TABLE IF NOT EXISTS auth.users (
                    id uuid PRIMARY KEY
                );
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        // Apply the full domain migration exactly as shipped
        var migrationPath = Path.Combine(
            AppContext.BaseDirectory,
            "migrations",
            "001_init.sql");

        var migrationSql = await File.ReadAllTextAsync(migrationPath);

        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = migrationSql;
            await cmd.ExecuteNonQueryAsync();
        }

        // Build Respawn checkpoint — truncates all public-schema tables
        // leaving the schema, functions, and triggers intact.
        _respawner = await Respawner.CreateAsync(
            connection,
            new RespawnerOptions
            {
                DbAdapter = DbAdapter.Postgres,
                SchemasToInclude = ["public"],
                // auth.users is a stub; we manage it manually in fixtures
                TablesToIgnore = [],
            });
    }

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }

    /// <summary>
    /// Truncates all public-schema tables between test classes.
    /// Call from the test class's own InitializeAsync implementation.
    /// </summary>
    public async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await _respawner!.ResetAsync(connection);
    }

    /// <summary>
    /// Returns a fresh ApplicationDbContext bound to the test container.
    /// Caller is responsible for disposing the context.
    /// </summary>
    public ApplicationDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        return new ApplicationDbContext(options);
    }
}

[CollectionDefinition(nameof(PostgresCollection))]
public class PostgresCollection : ICollectionFixture<PostgresFixture> { }
