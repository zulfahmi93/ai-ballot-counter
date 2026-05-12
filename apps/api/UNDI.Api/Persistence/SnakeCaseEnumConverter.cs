using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace UNDI.Api.Persistence;

/// <summary>
/// Converts a PascalCase enum value to its snake_case database representation.
/// Example: <c>BallotCellStatus.NeedsReview</c> → <c>"needs_review"</c>.
/// The conversion is bijective — reading snake_case back from the DB parses it
/// to the correct enum member before EF materialises the entity.
/// </summary>
internal sealed class SnakeCaseEnumConverter<T> : ValueConverter<T, string>
    where T : struct, Enum
{
    // Compiled once per generic instantiation — no per-call allocation.
    private static readonly Regex PascalToSnakeRegex =
        new(@"([A-Z][a-z]+|[A-Z]+(?=[A-Z]|$))", RegexOptions.Compiled);

    public SnakeCaseEnumConverter()
        : base(
            enumValue => ToSnakeCase(enumValue.ToString()),
            dbValue => (T)Enum.Parse(typeof(T), FromSnakeCase(dbValue), ignoreCase: true))
    {
    }

    private static string ToSnakeCase(string pascalCase)
    {
        // Insert underscore before each capitalised word boundary then lowercase.
        // "NeedsReview" → "needs_review", "GroupViolation" → "group_violation"
        var snake = PascalToSnakeRegex.Replace(pascalCase, "$1_").TrimEnd('_').ToLowerInvariant();
        return snake;
    }

    private static string FromSnakeCase(string snakeCase)
    {
        // "needs_review" → "NeedsReview" — used only by Enum.Parse so casing must match.
        // Split on underscores and Title-case each part.
        return string.Concat(
            snakeCase.Split('_')
                     .Select(part => part.Length == 0
                         ? string.Empty
                         : char.ToUpperInvariant(part[0]) + part[1..]));
    }
}
