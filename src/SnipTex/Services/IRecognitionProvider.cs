using SnipTex.Domain;

namespace SnipTex.Services;

public interface IRecognitionProvider
{
    Task<RecognitionResult> RecognizeAsync(
        PreparedImage image,
        AppSettings settings,
        string apiKey,
        CancellationToken cancellationToken);
}
