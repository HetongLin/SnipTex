using System.Windows.Media.Imaging;
using SnipTex.Domain;
using SnipTex.Windows;

namespace SnipTex.Services;

public sealed class RecognitionCoordinator : IDisposable
{
    private readonly Func<AppSettings> _settings;
    private readonly CredentialStore _credentials;
    private readonly UsageStore _usage;
    private readonly CostGuard _costGuard;
    private readonly IRecognitionProvider _provider;
    private readonly ClipboardService _clipboard;
    private readonly WindowsMessageHost _messageHost;
    private readonly IUserNotifier _notifier;
    private TaskCompletionSource<(BitmapSource Image, uint Sequence)>? _captureCompletion;
    private CancellationTokenSource? _leaseCancellation;
    private BitmapSource? _retryImage;
    private int _busy;

    public RecognitionCoordinator(
        Func<AppSettings> settings,
        CredentialStore credentials,
        UsageStore usage,
        CostGuard costGuard,
        IRecognitionProvider provider,
        ClipboardService clipboard,
        WindowsMessageHost messageHost,
        IUserNotifier notifier)
    {
        _settings = settings;
        _credentials = credentials;
        _usage = usage;
        _costGuard = costGuard;
        _provider = provider;
        _clipboard = clipboard;
        _messageHost = messageHost;
        _notifier = notifier;
        _messageHost.ClipboardUpdated += OnClipboardUpdated;
    }

    public async Task CaptureAsync()
    {
        if (!TryStart()) return;
        try
        {
            var completion = new TaskCompletionSource<(BitmapSource Image, uint Sequence)>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            _captureCompletion = completion;

            if (!SnippingToolLauncher.Launch())
            {
                _notifier.ShowError("Capture failed", "Windows Snipping Tool could not be opened.");
                return;
            }

            try
            {
                var captured = await completion.Task.WaitAsync(TimeSpan.FromSeconds(60));
                await ProcessAsync(captured.Image);
            }
            catch (TimeoutException)
            {
            }
            finally
            {
                Interlocked.CompareExchange(ref _captureCompletion, null, completion);
            }
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    public async Task RecognizeClipboardAsync()
    {
        if (!TryStart()) return;
        try
        {
            var image = _clipboard.TryReadImage();
            if (image is null)
            {
                _notifier.ShowError("No image", "The clipboard does not contain an image.");
                return;
            }

            await ProcessAsync(image);
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    public async Task RetryAsync()
    {
        var image = _retryImage;
        if (image is null)
        {
            _notifier.ShowError("Retry unavailable", "The source image has expired. Capture it again.");
            return;
        }

        if (!TryStart()) return;
        try
        {
            await ProcessAsync(image);
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }


    private bool TryStart()
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) == 0) return true;
        _notifier.ShowInfo("SnipTex", "Recognition already in progress.");
        return false;
    }

    private async Task ProcessAsync(BitmapSource source)
    {
        StartImageLease(source);
        var settings = _settings();
        var apiKey = _credentials.ReadApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _notifier.ShowError("API key required", "Open Settings and configure an Alibaba Cloud Model Studio API key.");
            return;
        }

        PreparedImage image;
        try
        {
            image = ImagePreprocessor.Prepare(source, settings.MaxImageEdge);
        }
        catch
        {
            _notifier.ShowError("Invalid image", "The clipboard image could not be prepared.");
            return;
        }

        var costError = await _costGuard.ValidateAsync(image, settings, CancellationToken.None);
        if (costError is not null)
        {
            _notifier.ShowError("Cost limit", costError);
            return;
        }

        RecognitionResult result;
        using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8)))
        {
            try
            {
                result = await _provider.RecognizeAsync(image, settings, apiKey, timeout.Token);
            }
            catch (OperationCanceledException)
            {
                result = RecognitionResult.Failure(
                    RecognitionErrorKind.Timeout,
                    "Recognition timed out after 8 seconds.",
                    TimeSpan.FromSeconds(8));
            }
        }

        await RecordUsageAsync(result, image, settings.Model);

        if (!result.IsSuccess)
        {
            _notifier.ShowError("Recognition failed", result.ErrorMessage, () => _ = RetryAsync());
            return;
        }

        if (!_clipboard.TryWriteText(result.Markdown))
        {
            _notifier.ShowError("Clipboard unavailable", "Unable to copy the converted content.");
            return;
        }

    }

    private async Task RecordUsageAsync(RecognitionResult result, PreparedImage image, string model)
    {
        try
        {
            await _usage.AppendAsync(new UsageRecord(
                DateTimeOffset.UtcNow,
                model,
                image.Width,
                image.Height,
                result.IsSuccess,
                result.ErrorKind,
                (long)result.Latency.TotalMilliseconds,
                result.InputTokens,
                result.OutputTokens,
                result.EstimatedCostCny));
        }
        catch
        {
        }
    }

    private void StartImageLease(BitmapSource image)
    {
        _leaseCancellation?.Cancel();
        _leaseCancellation?.Dispose();
        _retryImage = image;
        _leaseCancellation = new CancellationTokenSource();
        var token = _leaseCancellation.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(60), token);
                _retryImage = null;
            }
            catch (OperationCanceledException)
            {
            }
        }, token);
    }

    private void OnClipboardUpdated(object? sender, uint sequence)
    {
        var completion = _captureCompletion;
        if (completion is null || completion.Task.IsCompleted) return;
        var image = _clipboard.TryReadImage();
        if (image is not null) completion.TrySetResult((image, sequence));
    }

    public void Dispose()
    {
        _messageHost.ClipboardUpdated -= OnClipboardUpdated;
        _leaseCancellation?.Cancel();
        _leaseCancellation?.Dispose();
        _retryImage = null;
    }
}
