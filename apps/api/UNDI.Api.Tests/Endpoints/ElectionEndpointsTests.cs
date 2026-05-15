using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using UNDI.Api.Tests.Endpoints.Helpers;

namespace UNDI.Api.Tests.Endpoints;

[Collection(nameof(EndpointsCollection))]
public sealed class ElectionEndpointsTests : IAsyncLifetime
{
    private readonly EndpointsFixture _factory;

    public ElectionEndpointsTests(EndpointsFixture factory)
    {
        _factory = factory;
    }

    public async Task InitializeAsync()
    {
        await _factory.ResetDatabaseAsync();
    }

    public async Task DisposeAsync()
    {
        // Fixture cleanup handled by collection
        await Task.CompletedTask;
    }

    [Fact]
    public async Task BulkCreateCategories_Returns201_WithIds()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");

        // Seed: org + template + election
        await using var ctx = _factory.CreateDbContext();
        var seed = await SeedHelper.SeedElection(ctx, 0, 0);

        var request = new
        {
            categories = new[]
            {
                new { title = "President", required_group = (string?)null, display_order = 1, required = true },
                new { title = "Vice President", required_group = (string?)null, display_order = 2, required = true },
            }
        };

        // Act
        var response = await client.PostAsJsonAsync(
            $"/api/elections/{seed.ElectionId}/categories/bulk",
            request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(body);

        // Expect: { "category_ids": [...] }
        json.RootElement.TryGetProperty("category_ids", out var categoryIds).Should().BeTrue();
        categoryIds.GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task BulkCreateCategories_EmptyList_Returns422()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");

        await using var ctx = _factory.CreateDbContext();
        var seed = await SeedHelper.SeedElection(ctx, 0, 0);

        var request = new { categories = Array.Empty<object>() };

        // Act
        var response = await client.PostAsJsonAsync(
            $"/api/elections/{seed.ElectionId}/categories/bulk",
            request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(body);

        // Expect: RFC 9457 ProblemDetails
        json.RootElement.TryGetProperty("type", out var type).Should().BeTrue();
        json.RootElement.TryGetProperty("title", out var title).Should().BeTrue();
        json.RootElement.TryGetProperty("status", out var status).Should().BeTrue();
        status.GetInt32().Should().Be(422);
    }

    [Fact]
    public async Task BulkCreateCategories_DuplicateDisplayOrder_Returns422()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");

        await using var ctx = _factory.CreateDbContext();
        var seed = await SeedHelper.SeedElection(ctx, 0, 0);

        var request = new
        {
            categories = new[]
            {
                new { title = "President", required_group = (string?)null, display_order = 1, required = true },
                new { title = "Vice President", required_group = (string?)null, display_order = 1, required = true }, // Duplicate order
            }
        };

        // Act
        var response = await client.PostAsJsonAsync(
            $"/api/elections/{seed.ElectionId}/categories/bulk",
            request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(body);

        // Expect: { "type": "...", "errors": [...] }
        json.RootElement.TryGetProperty("errors", out var errors).Should().BeTrue();
    }

    [Fact]
    public async Task ListCandidates_Returns200_WithFullPayload()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");

        await using var ctx = _factory.CreateDbContext();
        var seed = await SeedHelper.SeedElection(ctx, 0, 3);

        // Act
        var response = await client.GetAsync(
            $"/api/elections/{seed.ElectionId}/candidates");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);

        json.RootElement.GetArrayLength().Should().Be(3);

        // Each row carries id + full_name + groups + aliases (snake_case)
        var first = json.RootElement[0];
        first.TryGetProperty("candidate_id", out _).Should().BeTrue();
        first.TryGetProperty("full_name", out var fullName).Should().BeTrue();
        fullName.GetString().Should().StartWith("Candidate ");
        first.TryGetProperty("groups", out var groups).Should().BeTrue();
        groups.ValueKind.Should().Be(JsonValueKind.Array);
        first.TryGetProperty("aliases", out var aliases).Should().BeTrue();
        aliases.ValueKind.Should().Be(JsonValueKind.Array);
        aliases.GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task CreateCandidate_Returns201_WithFullPayload()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");

        await using var ctx = _factory.CreateDbContext();
        var seed = await SeedHelper.SeedElection(ctx, 0, 0);

        var request = new
        {
            full_name = "Aiman bin Razak",
            groups = new[] { "M" },
            aliases = new[] { "Aiman" },
        };

        // Act
        var response = await client.PostAsJsonAsync(
            $"/api/elections/{seed.ElectionId}/candidates",
            request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);

        json.RootElement.TryGetProperty("candidate_id", out _).Should().BeTrue();
        json.RootElement.TryGetProperty("full_name", out var fullName).Should().BeTrue();
        fullName.GetString().Should().Be("Aiman bin Razak");
        json.RootElement.TryGetProperty("groups", out var groups).Should().BeTrue();
        groups[0].GetString().Should().Be("M");
        json.RootElement.TryGetProperty("aliases", out var aliases).Should().BeTrue();
        aliases[0].GetString().Should().Be("Aiman");
    }
}
