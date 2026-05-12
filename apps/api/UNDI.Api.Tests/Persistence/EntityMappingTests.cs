using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using UNDI.Api.Persistence;
using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Tests.Persistence;

/// <summary>
/// Pure model-metadata tests — no database connection required.
/// Verifies column types, nullability, value converters, computed columns,
/// and navigation configurations are wired correctly in the EF Core model.
/// </summary>
public sealed class EntityMappingTests
{
    // Build the model once for all tests in this class.
    private static readonly ApplicationDbContext _context = CreateContext();

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=undi;Username=postgres;Password=postgres")
            .Options;

        return new ApplicationDbContext(options);
    }

    // -------------------------------------------------------------------------
    // Candidate
    // -------------------------------------------------------------------------

    [Fact]
    public void Candidate_Groups_ColumnType_IsTextArray()
    {
        var columnType = _context.Model
            .FindEntityType(typeof(Candidate))!
            .FindProperty(nameof(Candidate.Groups))!
            .GetColumnType();

        columnType.Should().Be("text[]");
    }

    [Fact]
    public void Candidate_Aliases_ColumnType_IsTextArray()
    {
        var columnType = _context.Model
            .FindEntityType(typeof(Candidate))!
            .FindProperty(nameof(Candidate.Aliases))!
            .GetColumnType();

        columnType.Should().Be("text[]");
    }

    [Fact]
    public void Candidate_UpdatedAt_IsComputed()
    {
        var valueGenerated = _context.Model
            .FindEntityType(typeof(Candidate))!
            .FindProperty(nameof(Candidate.UpdatedAt))!
            .ValueGenerated;

        valueGenerated.Should().Be(ValueGenerated.OnAddOrUpdate);
    }

    [Fact]
    public void Candidate_HasNoNavigation_BackToBallotCells()
    {
        // The architecture decision says Candidate must NOT expose reverse
        // collections for SuggestedInCells or OverrideInCells.
        var properties = typeof(Candidate).GetProperties();

        properties.Should().NotContain(p =>
            p.Name == "SuggestedInCells" || p.Name == "OverrideInCells",
            because: "Candidate must not expose reverse navigation collections to BallotCell");
    }

    // -------------------------------------------------------------------------
    // Category
    // -------------------------------------------------------------------------

    [Fact]
    public void Category_RequiredGroup_IsNullable()
    {
        var isNullable = _context.Model
            .FindEntityType(typeof(Category))!
            .FindProperty(nameof(Category.RequiredGroup))!
            .IsNullable;

        isNullable.Should().BeTrue();
    }

    // -------------------------------------------------------------------------
    // BallotCell — column types and enum converters
    // -------------------------------------------------------------------------

    [Fact]
    public void BallotCell_Confidence_ColumnType_IsNumeric4_3()
    {
        var columnType = _context.Model
            .FindEntityType(typeof(BallotCell))!
            .FindProperty(nameof(BallotCell.Confidence))!
            .GetColumnType();

        columnType.Should().Be("numeric(4,3)");
    }

    [Fact]
    public void BallotCell_Status_StoredAsString()
    {
        var prop = _context.Model
            .FindEntityType(typeof(BallotCell))!
            .FindProperty(nameof(BallotCell.Status))!;

        // Column type should be text (Postgres)
        prop.GetColumnType().Should().BeOneOf("text", "character varying");

        // A value converter must be present — EF must not store the integer ordinal
        prop.GetValueConverter().Should().NotBeNull(
            because: "BallotCellStatus enum must be stored as its snake_case string value");
    }

    [Fact]
    public void BallotCell_RosakReason_StoredAsString()
    {
        var prop = _context.Model
            .FindEntityType(typeof(BallotCell))!
            .FindProperty(nameof(BallotCell.RosakReason))!;

        prop.GetColumnType().Should().BeOneOf("text", "character varying");

        prop.GetValueConverter().Should().NotBeNull(
            because: "RosakReason enum must be stored as its snake_case string value");
    }

    [Fact]
    public void BallotCell_RosakReason_IsNullable()
    {
        var isNullable = _context.Model
            .FindEntityType(typeof(BallotCell))!
            .FindProperty(nameof(BallotCell.RosakReason))!
            .IsNullable;

        isNullable.Should().BeTrue(
            because: "rosak_reason is only set when status = 'rosak'; otherwise it is NULL");
    }

    // -------------------------------------------------------------------------
    // Election
    // -------------------------------------------------------------------------

    [Fact]
    public void Election_Status_StoredAsString()
    {
        var prop = _context.Model
            .FindEntityType(typeof(Election))!
            .FindProperty(nameof(Election.Status))!;

        prop.GetColumnType().Should().BeOneOf("text", "character varying");
        prop.GetValueConverter().Should().NotBeNull(
            because: "ElectionStatus enum must be stored as snake_case string");
    }

    [Fact]
    public void Election_GroupPolicy_StoredAsString()
    {
        var prop = _context.Model
            .FindEntityType(typeof(Election))!
            .FindProperty(nameof(Election.GroupPolicy))!;

        prop.GetColumnType().Should().BeOneOf("text", "character varying");
        prop.GetValueConverter().Should().NotBeNull(
            because: "GroupPolicy enum must be stored as snake_case string");
    }

    // -------------------------------------------------------------------------
    // Ballot
    // -------------------------------------------------------------------------

    [Fact]
    public void Ballot_Status_StoredAsString()
    {
        var prop = _context.Model
            .FindEntityType(typeof(Ballot))!
            .FindProperty(nameof(Ballot.Status))!;

        prop.GetColumnType().Should().BeOneOf("text", "character varying");
        prop.GetValueConverter().Should().NotBeNull(
            because: "BallotStatus enum must be stored as snake_case string");
    }

    // -------------------------------------------------------------------------
    // BallotCell navigations — SuggestedCandidate and OverrideCandidate
    // -------------------------------------------------------------------------

    [Fact]
    public void BallotCell_HasNavigation_SuggestedCandidate()
    {
        var entityType = _context.Model.FindEntityType(typeof(BallotCell))!;
        var nav = entityType.FindNavigation(nameof(BallotCell.SuggestedCandidate));

        nav.Should().NotBeNull(
            because: "BallotCell must have a SuggestedCandidate navigation property");

        nav!.Inverse.Should().BeNull(
            because: "Candidate must not expose a reverse collection back to BallotCell");
    }

    [Fact]
    public void BallotCell_HasNavigation_OverrideCandidate()
    {
        var entityType = _context.Model.FindEntityType(typeof(BallotCell))!;
        var nav = entityType.FindNavigation(nameof(BallotCell.OverrideCandidate));

        nav.Should().NotBeNull(
            because: "BallotCell must have an OverrideCandidate navigation property");

        nav!.Inverse.Should().BeNull(
            because: "Candidate must not expose a reverse collection back to BallotCell");
    }
}
