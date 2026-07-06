using System.Text;
using System.Text.RegularExpressions;

namespace SnipTex.Services;

public static class MarkdownNormalizer
{
    private const string Fence = "\u0060\u0060\u0060";
    private static readonly Regex InlineMath = new(
        @"(?<!\$)\$(?!\$)(.+?)(?<!\$)\$(?!\$)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Normalize(string input)
    {
        var value = input.Trim();
        if (value.StartsWith(Fence, StringComparison.Ordinal) &&
            value.EndsWith(Fence, StringComparison.Ordinal))
        {
            var firstLineEnd = value.IndexOf('\n');
            if (firstLineEnd >= 0) value = value[(firstLineEnd + 1)..^3].Trim();
        }

        value = value
            .Replace(@"\[", "$$", StringComparison.Ordinal)
            .Replace(@"\]", "$$", StringComparison.Ordinal)
            .Replace(@"\(", "$", StringComparison.Ordinal)
            .Replace(@"\)", "$", StringComparison.Ordinal);

        value = InlineMath.Replace(value, match => $"${match.Groups[1].Value.Trim()}$");
        return PromoteStandaloneInlineMath(value);
    }

    private static string PromoteStandaloneInlineMath(string input)
    {
        var output = new List<string>();
        foreach (var line in input.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            if (TryConvertStandaloneLine(line, out var displayMath))
            {
                AddBlankLine(output);
                output.Add("$$");
                output.Add(displayMath);
                output.Add("$$");
                output.Add(string.Empty);
            }
            else if (string.IsNullOrWhiteSpace(line))
            {
                AddBlankLine(output);
            }
            else
            {
                output.Add(line);
            }
        }

        return string.Join('\n', output).Trim();
    }

    private static bool TryConvertStandaloneLine(string line, out string displayMath)
    {
        displayMath = string.Empty;
        var trimmed = line.Trim();
        if (!trimmed.StartsWith('$') || trimmed.StartsWith("$$", StringComparison.Ordinal)) return false;

        var matches = InlineMath.Matches(trimmed);
        if (matches.Count == 0 || trimmed.Count(character => character == '$') != matches.Count * 2) return false;

        var nonMath = InlineMath.Replace(trimmed, string.Empty);
        var meaningfulTextLength = nonMath.Count(character =>
            !char.IsWhiteSpace(character) && !char.IsPunctuation(character) && !char.IsSymbol(character));

        if (matches.Count == 1 && meaningfulTextLength > 0) return false;
        if (matches.Count > 1 && meaningfulTextLength > 4) return false;

        var builder = new StringBuilder();
        var cursor = 0;
        foreach (Match match in matches)
        {
            AppendText(builder, trimmed[cursor..match.Index]);
            builder.Append(match.Groups[1].Value.Trim());
            cursor = match.Index + match.Length;
        }
        AppendText(builder, trimmed[cursor..]);

        displayMath = builder.ToString();
        return displayMath.Length > 0;
    }

    private static void AppendText(StringBuilder builder, string text)
    {
        var normalized = Regex.Replace(text, @"\s+", " ").Trim();
        if (normalized.Length == 0) return;

        normalized = normalized
            .Replace("\\", @"\textbackslash{}", StringComparison.Ordinal)
            .Replace("{", @"\{", StringComparison.Ordinal)
            .Replace("}", @"\}", StringComparison.Ordinal)
            .Replace("#", @"\#", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("&", @"\&", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);
        builder.Append(@"\text{").Append(normalized).Append('}');
    }

    private static void AddBlankLine(List<string> lines)
    {
        if (lines.Count > 0 && lines[^1].Length > 0) lines.Add(string.Empty);
    }
}
