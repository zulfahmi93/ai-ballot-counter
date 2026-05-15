using System.Text.Json;
using System.Text.Json.Serialization;

namespace UNDI.Api.Tests.Endpoints.Helpers;

/// <summary>
/// Shared JSON serialization options matching the production API (snake_case).
/// Used for deserializing API responses in assertions.
/// </summary>
public static class TestJsonSerializerOptions
{
    public static JsonSerializerOptions SnakeCaseOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}
