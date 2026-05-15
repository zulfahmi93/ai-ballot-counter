using Microsoft.Extensions.Http.Resilience;
using Polly;
using System.Net;

namespace UNDI.Api.Ocr;

/// <summary>
/// Extension methods for configuring the OCR typed HTTP client with Polly resilience.
/// Architect §7 — Cycle 3.9 (locked).
/// </summary>
public static class OcrClientServiceCollectionExtensions
{
    /// <summary>
    /// Adds a Polly retry pipeline to the OCR HTTP client builder.
    /// Retry policy:
    /// <list type="bullet">
    ///   <item>Up to 3 retries after the initial attempt (4 total calls max).</item>
    ///   <item>Exponential back-off from 50 ms base + jitter.</item>
    ///   <item>Handles: <see cref="HttpRequestException"/> (transport) and HTTP 502 Bad Gateway.</item>
    ///   <item>NOT retried: HTTP 503 Quota — callers receive <see cref="OcrQuotaException"/> immediately.</item>
    /// </list>
    /// </summary>
    public static IHttpClientBuilder AddOcrResilienceHandler(this IHttpClientBuilder builder)
    {
        builder.AddResilienceHandler("ocr-retry", pipelineBuilder =>
        {
            pipelineBuilder.AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                BackoffType = DelayBackoffType.Exponential,
                Delay = TimeSpan.FromMilliseconds(50),
                UseJitter = true,
                ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                    .Handle<HttpRequestException>()
                    .Handle<TaskCanceledException>()
                    .HandleResult(r => r.StatusCode == HttpStatusCode.BadGateway),
            });
        });

        return builder;
    }
}
