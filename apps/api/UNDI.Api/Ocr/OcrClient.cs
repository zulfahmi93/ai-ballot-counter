using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UNDI.Api.Ocr;

/// <summary>
/// Typed <see cref="HttpClient"/> implementation for the Python OCR service.
/// Polly resilience (retry on 502 / transport error) is wired externally via
/// <see cref="OcrClientServiceCollectionExtensions.AddOcrResilienceHandler"/>.
/// Architect §1 + §3 — Cycle 3.9 (locked).
/// </summary>
public sealed class OcrClient : IOcrClient
{
    private static readonly JsonSerializerOptions SerializeOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Deserialization options: snake_case policy matching the Python wire format exactly.
    /// Case-insensitive matching removed — architect locked snake_case only (Cycle 3.9 REFACTOR #1).
    /// </summary>
    private static readonly JsonSerializerOptions DeserializeOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    private readonly HttpClient _httpClient;

    public OcrClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <inheritdoc />
    public async Task<OcrResponse> PostAsync(OcrRequest request, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await _httpClient.PostAsJsonAsync("/ocr", request, SerializeOptions, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new OcrNetworkException($"HTTP transport error: {ex.Message}", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new OcrNetworkException("OCR request timed out.", ex);
        }

        return response.StatusCode switch
        {
            HttpStatusCode.OK => await ParseResponseAsync(response, cancellationToken),
            HttpStatusCode.ServiceUnavailable => ThrowQuota(response),
            HttpStatusCode.BadGateway => throw new OcrNetworkException(
                $"OCR service returned 502 Bad Gateway after retries exhausted."),
            HttpStatusCode.InternalServerError => throw new OcrParseException(
                $"OCR service returned 500 Internal Server Error."),
            _ => throw new OcrNetworkException(
                $"OCR service returned unexpected status {(int)response.StatusCode}."),
        };
    }

    private static async Task<OcrResponse> ParseResponseAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await response.Content.ReadFromJsonAsync<OcrResponse>(
                DeserializeOptions, cancellationToken);

            return result ?? throw new OcrParseException("OCR service returned a null response body.");
        }
        catch (JsonException ex)
        {
            throw new OcrParseException($"OCR response could not be parsed: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Parses the <c>Retry-After</c> header (if present) and throws
    /// <see cref="OcrQuotaException"/>. The return type is a never-returning
    /// helper used in a switch expression so the compiler sees all arms return
    /// or throw.
    /// </summary>
    private static OcrResponse ThrowQuota(HttpResponseMessage response)
    {
        TimeSpan? retryAfter = null;
        if (response.Headers.TryGetValues("Retry-After", out var values))
        {
            var raw = values.FirstOrDefault();
            if (int.TryParse(raw, out var seconds))
            {
                retryAfter = TimeSpan.FromSeconds(seconds);
            }
        }

        throw new OcrQuotaException("OCR service is rate-limited (503).", retryAfter);
    }
}
