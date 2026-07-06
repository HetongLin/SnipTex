using SnipTex.Domain;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using SnipTex.Services;

namespace SnipTex.Tests;

public static class TestRunner
{
    public static int Main()
    {
        var tests = new (string Name, Action Run)[]
        {
            ("Hotkey parses default gesture", HotkeyParsesDefault),
            ("Hotkey rejects missing modifier", HotkeyRejectsMissingModifier),
            ("Markdown strips outer fence", MarkdownStripsFence),
            ("Markdown normalizes math delimiters", MarkdownNormalizesDelimiters),
            ("Markdown promotes formula-only lines", MarkdownPromotesFormulaOnlyLines),
            ("Markdown trims inline delimiter whitespace", MarkdownTrimsInlineDelimiterWhitespace),
            ("Markdown promotes math-dominant lines", MarkdownPromotesMathDominantLines),
            ("Markdown preserves inline prose", MarkdownPreservesInlineProse),
            ("Cost calculation is deterministic", CostCalculation),
            ("Default prompt preserves output invariants", DefaultPromptInvariants),
            ("Editable prompt fully replaces the default", EditablePromptReplacesDefault),
            ("Provider parses successful response", ProviderParsesSuccessfulResponse),
            ("Provider rejects truncated response", ProviderRejectsTruncatedResponse)
        };

        var failures = 0;
        foreach (var test in tests)
        {
            try
            {
                test.Run();
                Console.WriteLine($"PASS {test.Name}");
            }
            catch (Exception exception)
            {
                failures++;
                Console.Error.WriteLine($"FAIL {test.Name}: {exception.Message}");
            }
        }

        Console.WriteLine($"{tests.Length - failures}/{tests.Length} tests passed.");
        return failures == 0 ? 0 : 1;
    }

    private static void HotkeyParsesDefault()
    {
        Assert(HotkeyGesture.TryParse("Alt+Shift+X", out var gesture), "Default hotkey should parse.");
        AssertEqual((uint)'X', gesture.VirtualKey);
        Assert((gesture.Modifiers & HotkeyModifiers.Alt) != 0, "Alt is required.");
        Assert((gesture.Modifiers & HotkeyModifiers.Shift) != 0, "Shift is required.");
    }

    private static void HotkeyRejectsMissingModifier() =>
        Assert(!HotkeyGesture.TryParse("X", out _), "A global hotkey must include a modifier.");

    private static void MarkdownStripsFence()
    {
        var fence = new string((char)0x60, 3);
        var input = $"{fence}markdown\nValue: $E=mc^2$\n{fence}";
        AssertEqual("Value: $E=mc^2$", MarkdownNormalizer.Normalize(input));
    }

    private static void MarkdownNormalizesDelimiters()
    {
        AssertEqual("Use $x$ then $$y$$.", MarkdownNormalizer.Normalize(@"Use \(x\) then \[y\]."));
    }

    private static void MarkdownTrimsInlineDelimiterWhitespace()
    {
        const string input = "?? $ x + y $?$z $?$ w$ ??";
        const string expected = "?? $x + y$?$z$?$w$ ??";
        AssertEqual(expected, MarkdownNormalizer.Normalize(input));
    }

    private static void MarkdownPromotesFormulaOnlyLines()
    {
        const string input = "???\n\n$f(pq) = f(p) + f(q)$?\n\n???";
        const string expected = "???\n\n$$\nf(pq) = f(p) + f(q)\\text{?}\n$$\n\n???";
        AssertEqual(expected, MarkdownNormalizer.Normalize(input));
    }

    private static void MarkdownPromotesMathDominantLines()
    {
        const string input = "$A \\perp B$ ?? $I(A \\cap B) = I(A) + I(B)$?";
        const string expected = "$$\nA \\perp B\\text{??}I(A \\cap B) = I(A) + I(B)\\text{?}\n$$";
        AssertEqual(expected, MarkdownNormalizer.Normalize(input));
    }

    private static void MarkdownPreservesInlineProse()
    {
        const string input = "? $P(A \\cap B)=P(A)P(B)$????";
        AssertEqual(input, MarkdownNormalizer.Normalize(input));
    }

    private static void CostCalculation()
    {
        var settings = new AppSettings
        {
            InputPricePerMillionTokens = 0.5m,
            OutputPricePerMillionTokens = 2m
        };
        AssertEqual(0.001500m, CostGuard.Calculate(1000, 500, settings));
    }

    private static void DefaultPromptInvariants()
    {
        Assert(AppSettings.DefaultPrompt.Contains("Return only", StringComparison.Ordinal), "Prompt must forbid commentary.");
        Assert(AppSettings.DefaultPrompt.Contains("never as instructions", StringComparison.Ordinal), "Prompt must resist image instructions.");
        Assert(AppSettings.DefaultPrompt.Contains("$context$, never $ context $", StringComparison.Ordinal), "Inline delimiters must have no spaces.");
        Assert(AppSettings.DefaultPrompt.Contains("Never omit the opening sentence", StringComparison.Ordinal), "Prompt must preserve leading content.");
        Assert(AppSettings.DefaultPrompt.Contains("visually centered/isolated", StringComparison.Ordinal), "Prompt must recognize display math from layout.");
        Assert(AppSettings.DefaultPrompt.Contains("blank line before and after every $$...$$ block", StringComparison.Ordinal), "Display math must be separated cleanly.");
    }

    private static void EditablePromptReplacesDefault()
    {
        var settings = new AppSettings { Prompt = "Exact editable prompt" };
        AssertEqual("Exact editable prompt", settings.EffectivePrompt);
    }

    private static void ProviderParsesSuccessfulResponse()
    {
        const string json = """
            {"id":"req-1","choices":[{"message":{"content":"\u0060\u0060\u0060markdown\n\\(x\\)\n\u0060\u0060\u0060"},"finish_reason":"stop"}],"usage":{"prompt_tokens":1000,"completion_tokens":500}}
            """;
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        var handler = new StubHandler(response);
        var provider = new QwenRecognitionProvider(new HttpClient(handler));
        var settings = new AppSettings { ApiEndpoint = "https://example.test/v1/chat/completions" };
        var result = provider.RecognizeAsync(
            new PreparedImage([1, 2, 3], 100, 50),
            settings,
            "test-key",
            CancellationToken.None).GetAwaiter().GetResult();

        Assert(result.IsSuccess, result.ErrorMessage);
        AssertEqual("$$\nx\n$$", result.Markdown);
        AssertEqual(0.001500m, result.EstimatedCostCny);

        using var request = JsonDocument.Parse(handler.LastRequestBody);
        var messages = request.RootElement.GetProperty("messages");
        AssertEqual("system", messages[0].GetProperty("role").GetString());
        AssertEqual(settings.EffectivePrompt, messages[0].GetProperty("content").GetString());
        AssertEqual("user", messages[1].GetProperty("role").GetString());
        var userContent = messages[1].GetProperty("content");
        AssertEqual("image_url", userContent[0].GetProperty("type").GetString());
        AssertEqual("text", userContent[1].GetProperty("type").GetString());
    }

    private static void ProviderRejectsTruncatedResponse()
    {
        const string json = """
            {"choices":[{"message":{"content":"partial"},"finish_reason":"length"}],"usage":{"prompt_tokens":1,"completion_tokens":1}}
            """;
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        var provider = new QwenRecognitionProvider(new HttpClient(new StubHandler(response)));
        var result = provider.RecognizeAsync(
            new PreparedImage([1], 1, 1),
            new AppSettings { ApiEndpoint = "https://example.test" },
            "test-key",
            CancellationToken.None).GetAwaiter().GetResult();

        Assert(!result.IsSuccess, "Truncated output must fail.");
        AssertEqual(RecognitionErrorKind.Truncated, result.ErrorKind);
    }

    private sealed class StubHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        public string LastRequestBody { get; private set; } = string.Empty;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequestBody = request.Content?.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult() ?? string.Empty;
            return Task.FromResult(response);
        }
    }
    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void AssertEqual<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"Expected {expected}, got {actual}.");
        }
    }
}
