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
}
