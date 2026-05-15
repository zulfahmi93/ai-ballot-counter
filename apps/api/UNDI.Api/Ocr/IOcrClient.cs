namespace UNDI.Api.Ocr;

/// <summary>
/// Typed HTTP client abstraction for the Python OCR service.
/// Registered via <c>services.AddHttpClient&lt;IOcrClient, OcrClient&gt;(...)</c>.
/// Architect §1 — Cycle 3.9 (locked).
/// </summary>
public interface IOcrClient
{
    /// <summary>
    /// Sends an OCR extraction request and returns the parsed response.
    /// </summary>
    /// <param name="request">The ballot extraction request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The parsed <see cref="OcrResponse"/>.</returns>
    /// <exception cref="OcrQuotaException">HTTP 503 — quota/rate-limit hit.</exception>
    /// <exception cref="OcrNetworkException">HTTP 502 after Polly retries, transport error, or timeout.</exception>
    /// <exception cref="OcrParseException">HTTP 500 or unreadable response body.</exception>
    Task<OcrResponse> PostAsync(OcrRequest request, CancellationToken cancellationToken);
}
