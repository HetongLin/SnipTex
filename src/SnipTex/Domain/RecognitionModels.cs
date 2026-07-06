namespace SnipTex.Domain;

public enum RecognitionErrorKind
{
    None,
    Busy,
    NoImage,
    MissingCredential,
    CostLimit,
    Network,
    Timeout,
    Authentication,
    Quota,
    RateLimit,
    Provider,
    EmptyResponse,
    Truncated,
    Clipboard,
    Cancelled,
    Unknown
}

public sealed record PreparedImage(byte[] PngBytes, int Width, int Height)
{
    public string DataUrl => $"data:image/png;base64,{Convert.ToBase64String(PngBytes)}";
}

public sealed record RecognitionResult(
    bool IsSuccess,
    string Markdown,
    RecognitionErrorKind ErrorKind,
    string ErrorMessage,
    int InputTokens,
    int OutputTokens,
    decimal EstimatedCostCny,
    TimeSpan Latency,
    string? ProviderRequestId = null)
{
    public static RecognitionResult Failure(RecognitionErrorKind kind, string message, TimeSpan latency = default) =>
        new(false, string.Empty, kind, message, 0, 0, 0m, latency);
}

public sealed record UsageRecord(
    DateTimeOffset TimestampUtc,
    string Model,
    int ImageWidth,
    int ImageHeight,
    bool Success,
    RecognitionErrorKind ErrorKind,
    long LatencyMilliseconds,
    int InputTokens,
    int OutputTokens,
    decimal EstimatedCostCny);
