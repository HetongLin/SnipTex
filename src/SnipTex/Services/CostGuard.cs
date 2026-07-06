using SnipTex.Domain;

namespace SnipTex.Services;

public sealed class CostGuard(UsageStore usageStore)
{
    public decimal EstimateUpperBound(PreparedImage image, AppSettings settings)
    {
        var imageTokens = (int)Math.Ceiling(image.Width * image.Height / 1024m) + 2;
        var promptTokens = (int)Math.Ceiling(settings.EffectivePrompt.Length / 4m);
        return Calculate(imageTokens + promptTokens, settings.MaxOutputTokens, settings);
    }

    public static decimal Calculate(int inputTokens, int outputTokens, AppSettings settings) =>
        decimal.Round(
            inputTokens * settings.InputPricePerMillionTokens / 1_000_000m +
            outputTokens * settings.OutputPricePerMillionTokens / 1_000_000m,
            6,
            MidpointRounding.AwayFromZero);

    public async Task<string?> ValidateAsync(
        PreparedImage image,
        AppSettings settings,
        CancellationToken cancellationToken)
    {
        var upperBound = EstimateUpperBound(image, settings);
        if (upperBound > settings.PerRequestLimitCny)
        {
            return $"Estimated request cost CNY {upperBound:F4} exceeds the CNY {settings.PerRequestLimitCny:F2} limit.";
        }

        var monthly = await usageStore.CurrentMonthCostAsync(DateTimeOffset.UtcNow, cancellationToken);
        if (monthly >= settings.MonthlyLimitCny)
        {
            return $"Estimated monthly cost limit of CNY {settings.MonthlyLimitCny:F2} has been reached.";
        }

        return null;
    }
}
