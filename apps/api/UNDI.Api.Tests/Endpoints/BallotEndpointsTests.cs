using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using UNDI.Api.Persistence;
using UNDI.Api.Persistence.Entities;
using UNDI.Api.Persistence.Enums;
using UNDI.Api.Tests.Endpoints.Helpers;

namespace UNDI.Api.Tests.Endpoints;

[Collection(nameof(EndpointsCollection))]
public sealed class BallotEndpointsTests : IAsyncLifetime
{
    private readonly EndpointsFixture _factory;

    public BallotEndpointsTests(EndpointsFixture factory)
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
    public async Task UploadBallot_Returns202_WithBallotId()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");

        await using var ctx = _factory.CreateDbContext();
        var seed = await SeedHelper.SeedElection(ctx);

        // Create a multipart form with a fake image.
        // Content-Type is set to image/jpeg to satisfy the endpoint's MIME-type check.
        using var content = new MultipartFormDataContent();
        var imageBytes = new byte[] { 0xFF, 0xD8, 0xFF }; // JPEG magic bytes
        var imagePart = new ByteArrayContent(imageBytes);
        imagePart.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        content.Add(imagePart, "image", "ballot.jpg");

        // Act
        var response = await client.PostAsync(
            $"/api/elections/{seed.ElectionId}/ballots",
            content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);

        // Verify Location header is set
        response.Headers.Location.Should().NotBeNull();
        response.Headers.Location!.ToString().Should().Contain("/api/ballots/");

        // Verify response body contains ballot_id
        var body = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(body);
        json.RootElement.TryGetProperty("ballot_id", out var ballotId).Should().BeTrue();

        // Verify ballot was created in database with Queued status
        var createdBallotId = Guid.Parse(ballotId.GetString()!);
        var ballot = await ctx.Ballots.FindAsync(createdBallotId);
        ballot.Should().NotBeNull();
        ballot!.ElectionId.Should().Be(seed.ElectionId);
        ballot.Status.Should().Be(BallotStatus.Queued);
    }

    [Fact]
    public async Task GetBallot_UnknownId_Returns404()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");

        var unknownId = Guid.NewGuid();

        // Act
        var response = await client.GetAsync($"/api/ballots/{unknownId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var body = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(body);

        // Expect RFC 9457 ProblemDetails
        json.RootElement.TryGetProperty("type", out var type).Should().BeTrue();
        json.RootElement.TryGetProperty("status", out var status).Should().BeTrue();
        status.GetInt32().Should().Be(404);
    }

    [Fact]
    public async Task UploadBallot_Body21MB_Returns413()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");

        await using var ctx = _factory.CreateDbContext();
        var seed = await SeedHelper.SeedElection(ctx);

        // Build a 21MB payload — one byte over the 20MB server cap.
        // Kestrel's MaxRequestBodySize (or the equivalent middleware enforcement)
        // must reject this before the multipart binder reads the body.
        var imageBytes = new byte[21 * 1024 * 1024];
        imageBytes[0] = 0xFF;
        imageBytes[1] = 0xD8;
        imageBytes[2] = 0xFF; // JPEG magic so server-side validation isn't the cause.

        using var content = new MultipartFormDataContent();
        var imagePart = new ByteArrayContent(imageBytes);
        imagePart.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        content.Add(imagePart, "image", "huge.jpg");

        // Act
        var response = await client.PostAsync(
            $"/api/elections/{seed.ElectionId}/ballots",
            content);

        // Assert: server returns 413 Payload Too Large.
        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact]
    public async Task GetCells_Returns200_WithCellsArray()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");

        await using var ctx = _factory.CreateDbContext();
        var seed = await SeedHelper.SeedElectionWithBallot(ctx);

        // Seed 3 ballot cells
        var ballot = await ctx.Ballots.FindAsync(seed.BallotId);
        ballot.Should().NotBeNull();

        var cells = new List<BallotCell>();
        for (int i = 0; i < 3; i++)
        {
            var cell = new BallotCell
            {
                BallotId = ballot!.Id,
                CategoryId = seed.CategoryIds[i],
                RawOcrText = $"Raw text {i}",
                SuggestedCandidateId = seed.CandidateIds[i],
                Confidence = 0.95m,
                Status = BallotCellStatus.NeedsReview,
            };
            ctx.BallotCells.Add(cell);
            cells.Add(cell);
        }
        await ctx.SaveChangesAsync();

        // Act
        var response = await client.GetAsync($"/api/ballots/{seed.BallotId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(body);

        // Expect: { "cells": [...] }
        json.RootElement.TryGetProperty("cells", out var cellsArray).Should().BeTrue();
        cellsArray.GetArrayLength().Should().Be(3);

        // Verify snake_case keys
        var firstCell = cellsArray[0];
        firstCell.TryGetProperty("ballot_id", out _).Should().BeTrue();
        firstCell.TryGetProperty("category_id", out _).Should().BeTrue();
        firstCell.TryGetProperty("raw_ocr_text", out _).Should().BeTrue();
        firstCell.TryGetProperty("suggested_candidate_id", out _).Should().BeTrue();
        firstCell.TryGetProperty("status", out _).Should().BeTrue();
    }
}
