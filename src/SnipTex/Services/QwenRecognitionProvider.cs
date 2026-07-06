using System.Diagnostics;
using System.Net.Http;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SnipTex.Domain;

namespace SnipTex.Services;

public sealed class QwenRecognitionProvider(HttpClient httpClient) : IRecognitionProvider
{
    public async Task<RecognitionResult> RecognizeAsync(
        PreparedImage image,
        AppSettings settings,
        string apiKey,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var payload = new
            {
                model = settings.Model,
                max_tokens = settings.MaxOutputTokens,
                messages = new object[]
                {
                    new
                    {
                        role = "system",
                        content = settings.EffectivePrompt
                    },
                    new
                    {
                        role = "user",
                        content = new object[]
                        {
                            new { type = "image_url", image_url = new { url = image.DataUrl } },
                            new { type = "text", text = "Transcribe this image according to the system conversion rules. Preserve the first source line and visual math layout." }
                        }
                    }
                }
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, settings.ApiEndpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            using var response = await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return RecognitionResult.Failure(
                    MapStatus(response.StatusCode),
                    UserMessage(response.StatusCode),
                    stopwatch.Elapsed);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var root = document.RootElement;

            if (!TryGetContent(root, out var content, out var finishReason))
            {
                return RecognitionResult.Failure(
                    RecognitionErrorKind.EmptyResponse,
                    "The provider returned no recognizable Markdown.",
                    stopwatch.Elapsed);
            }

            if (string.Equals(finishReason, "length", StringComparison.OrdinalIgnoreCase))
            {
                return RecognitionResult.Failure(
                    RecognitionErrorKind.Truncated,
                    "Content too large ? capture a smaller region.",
                    stopwatch.Elapsed);
            }

            var normalized = MarkdownNormalizer.Normalize(content);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return RecognitionResult.Failure(
                    RecognitionErrorKind.EmptyResponse,
                    "The provider returned an empty result.",
                    stopwatch.Elapsed);
            }

            ReadUsage(root, out var inputTokens, out var outputTokens);
            var cost = CostGuard.Calculate(inputTokens, outputTokens, settings);
            var requestId = root.TryGetProperty("id", out var id) ? id.GetString() : null;
            return new RecognitionResult(
                true,
                normalized,
                RecognitionErrorKind.None,
                string.Empty,
                inputTokens,
                outputTokens,
                cost,
                stopwatch.Elapsed,
                requestId);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            return RecognitionResult.Failure(
                RecognitionErrorKind.Network,
                "Unable to reach the recognition service.",
                stopwatch.Elapsed);
        }
        catch (JsonException)
        {
            return RecognitionResult.Failure(
                RecognitionErrorKind.Provider,
                "The provider returned an invalid response.",
                stopwatch.Elapsed);
        }
        catch
        {
            return RecognitionResult.Failure(
                RecognitionErrorKind.Unknown,
                "Recognition failed unexpectedly.",
                stopwatch.Elapsed);
        }
    }

    private static bool TryGetContent(JsonElement root, out string content, out string? finishReason)
    {
        content = string.Empty;
        finishReason = null;
        if (!root.TryGetProperty("choices", out var choices) ||
            choices.ValueKind != JsonValueKind.Array ||
            choices.GetArrayLength() == 0)
        {
            return false;
        }

        var choice = choices[0];
        if (choice.TryGetProperty("finish_reason", out var finish)) finishReason = finish.GetString();
        if (!choice.TryGetProperty("message", out var message) ||
            !message.TryGetProperty("content", out var contentElement))
        {
            return false;
        }

        if (contentElement.ValueKind == JsonValueKind.String)
        {
            content = contentElement.GetString() ?? string.Empty;
            return content.Length > 0;
        }

        if (contentElement.ValueKind == JsonValueKind.Array)
        {
            var parts = contentElement.EnumerateArray()
                .Where(item => item.TryGetProperty("text", out _))
                .Select(item => item.GetProperty("text").GetString())
                .Where(text => !string.IsNullOrWhiteSpace(text));
            content = string.Join(Environment.NewLine, parts);
            return content.Length > 0;
        }

        return false;
    }

    private static void ReadUsage(JsonElement root, out int inputTokens, out int outputTokens)
    {
        inputTokens = 0;
        outputTokens = 0;
        if (!root.TryGetProperty("usage", out var usage)) return;

        if (usage.TryGetProperty("prompt_tokens", out var prompt)) inputTokens = prompt.GetInt32();
        else if (usage.TryGetProperty("input_tokens", out var input)) inputTokens = input.GetInt32();

        if (usage.TryGetProperty("completion_tokens", out var completion)) outputTokens = completion.GetInt32();
        else if (usage.TryGetProperty("output_tokens", out var output)) outputTokens = output.GetInt32();
    }

    private static RecognitionErrorKind MapStatus(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => RecognitionErrorKind.Authentication,
        HttpStatusCode.PaymentRequired => RecognitionErrorKind.Quota,
        HttpStatusCode.TooManyRequests => RecognitionErrorKind.RateLimit,
        _ => RecognitionErrorKind.Provider
    };

    private static string UserMessage(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "The API key or endpoint is invalid.",
        HttpStatusCode.PaymentRequired => "The provider balance or quota is insufficient.",
        HttpStatusCode.TooManyRequests => "The provider rate limit was reached. Try again later.",
        _ => $"The provider returned HTTP {(int)status}."
    };
}
