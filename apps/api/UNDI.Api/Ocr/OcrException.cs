namespace UNDI.Api.Ocr;

/// <summary>
/// Base class for all OCR service errors. Architect §3 — Cycle 3.9 (locked).
/// Subclasses correspond to distinct HTTP status mappings in <see cref="OcrClient"/>.
/// </summary>
public abstract class OcrException : Exception
{
    protected OcrException(string message) : base(message)
    {
    }

    protected OcrException(string message, Exception? inner) : base(message, inner)
    {
    }
}

/// <summary>
/// Raised when the OCR service responds with HTTP 503 (quota / rate-limit).
/// <see cref="RetryAfter"/> is parsed from the <c>Retry-After</c> response header;
/// null when the header is absent. Architect §3 — Cycle 3.9.
/// </summary>
public sealed class OcrQuotaException : OcrException
{
    /// <summary>
    /// Suggested delay before the caller retries, parsed from the
    /// <c>Retry-After</c> response header. Null when the header is absent.
    /// </summary>
    public TimeSpan? RetryAfter { get; }

    public OcrQuotaException(string message, TimeSpan? retryAfter = null)
        : base(message)
    {
        RetryAfter = retryAfter;
    }

    public OcrQuotaException(string message, TimeSpan? retryAfter, Exception? inner)
        : base(message, inner)
    {
        RetryAfter = retryAfter;
    }
}

/// <summary>
/// Raised on transport-level failures (HTTP 502 after Polly retries exhausted,
/// <see cref="HttpRequestException"/>, or <see cref="TaskCanceledException"/>
/// timeout). Architect §3 — Cycle 3.9.
/// </summary>
public sealed class OcrNetworkException : OcrException
{
    public OcrNetworkException(string message) : base(message)
    {
    }

    public OcrNetworkException(string message, Exception? inner) : base(message, inner)
    {
    }
}

/// <summary>
/// Raised when the OCR service returns HTTP 500 or a response body that
/// cannot be deserialized to <see cref="OcrResponse"/>. Architect §3 — Cycle 3.9.
/// </summary>
public sealed class OcrParseException : OcrException
{
    public OcrParseException(string message) : base(message)
    {
    }

    public OcrParseException(string message, Exception? inner) : base(message, inner)
    {
    }
}
