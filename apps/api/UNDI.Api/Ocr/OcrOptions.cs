namespace UNDI.Api.Ocr;

/// <summary>
/// Configuration for the OCR service HTTP client.
/// Bound from the <c>"Ocr"</c> section of appsettings.json.
/// Architect §— Cycle 3.9 (locked).
/// </summary>
public sealed class OcrOptions
{
    /// <summary>Configuration section key used in <c>appsettings.json</c>.</summary>
    public const string SectionName = "Ocr";

    /// <summary>Base URL of the Python OCR service. Defaults to the Docker Compose service name.</summary>
    public string BaseUrl { get; set; } = "http://ocr:8000";

    /// <summary>Per-request timeout. Defaults to 30 seconds.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
}
