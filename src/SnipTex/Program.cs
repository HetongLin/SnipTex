using System.Threading;
using System.Net.Http;
using System.Windows;
using SnipTex.Domain;
using SnipTex.Services;
using SnipTex.Windows;

namespace SnipTex;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        var application = new SnipTexApplication
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown
        };
        application.Run();
    }
}

public sealed class SnipTexApplication : System.Windows.Application
{
    private Mutex? _singleInstance;
    private SettingsStore? _settingsStore;
    private CredentialStore? _credentialStore;
    private UsageStore? _usageStore;
    private ClipboardService? _clipboardService;
    private WindowsMessageHost? _messageHost;
    private TrayController? _tray;
    private RecognitionCoordinator? _coordinator;
    private IRecognitionProvider? _provider;
    private AppSettings? _settings;
    private bool _ownsMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _singleInstance = new Mutex(true, @"Local\SnipTex.SingleInstance", out _ownsMutex);
        if (!_ownsMutex)
        {
            Shutdown();
            return;
        }

        _settingsStore = new SettingsStore();
        _credentialStore = new CredentialStore();
        _usageStore = new UsageStore();
        _clipboardService = new ClipboardService();
        _settings = _settingsStore.Load();
        _messageHost = new WindowsMessageHost();
        _tray = new TrayController();

        var httpClient = new HttpClient(new HttpClientHandler { UseProxy = true })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        _provider = new QwenRecognitionProvider(httpClient);
        _coordinator = new RecognitionCoordinator(
            () => _settings,
            _credentialStore,
            _usageStore,
            new CostGuard(_usageStore),
            _provider,
            _clipboardService,
            _messageHost,
            _tray);

        _tray.CaptureRequested += async (_, _) => await _coordinator.CaptureAsync();
        _tray.RecognizeClipboardRequested += async (_, _) => await _coordinator.RecognizeClipboardAsync();
        _tray.SettingsRequested += (_, _) => ShowSettings(false);
        _tray.UsageRequested += async (_, _) => await ShowUsageAsync();
        _tray.ExitRequested += (_, _) => Shutdown();
        _messageHost.HotkeyPressed += async (_, _) => await _coordinator.CaptureAsync();

        RegisterConfiguredHotkey();
        try
        {
            StartupRegistration.SetEnabled(_settings.StartWithWindows);
        }
        catch
        {
            _tray.ShowError("Startup setting", "Unable to update the Windows startup entry.");
        }

        _ = _usageStore.PruneAsync(DateTimeOffset.UtcNow);
        if (!_settings.SetupCompleted) Dispatcher.BeginInvoke(() => ShowSettings(true));
    }

    private void RegisterConfiguredHotkey()
    {
        if (_settings is null || _messageHost is null || _tray is null) return;
        if (!HotkeyGesture.TryParse(_settings.Hotkey, out var gesture) ||
            !_messageHost.RegisterHotkey(gesture))
        {
            _tray.ShowError(
                "Hotkey unavailable",
                $"Could not register {_settings.Hotkey}. Choose another hotkey in Settings.",
                () => ShowSettings(false));
        }
    }

    private void ShowSettings(bool firstRun)
    {
        if (_settings is null || _settingsStore is null || _credentialStore is null) return;
        var window = new SettingsWindow(
            _settings,
            _settingsStore,
            _credentialStore,
            TestProviderAsync,
            ShowUsageAsync,
            firstRun);
        if (window.ShowDialog() == true)
        {
            RegisterConfiguredHotkey();
            _tray?.ShowInfo("SnipTex", $"Ready ? press {_settings.Hotkey} to capture.");
        }
        else if (firstRun)
        {
            _tray?.ShowInfo("Setup incomplete", "Open Settings from the tray menu to enable recognition.");
        }
    }

    private async Task<RecognitionResult> TestProviderAsync(AppSettings settings, string apiKey)
    {
        if (_clipboardService is null || _provider is null)
        {
            return RecognitionResult.Failure(RecognitionErrorKind.Unknown, "Application services are unavailable.");
        }

        var source = _clipboardService.TryReadImage();
        if (source is null)
        {
            return RecognitionResult.Failure(
                RecognitionErrorKind.NoImage,
                "Copy a test image to the clipboard before testing.");
        }

        var image = ImagePreprocessor.Prepare(source, settings.MaxImageEdge);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        try
        {
            return await _provider.RecognizeAsync(image, settings, apiKey, timeout.Token);
        }
        catch (OperationCanceledException)
        {
            return RecognitionResult.Failure(
                RecognitionErrorKind.Timeout,
                "The test timed out after 8 seconds.",
                TimeSpan.FromSeconds(8));
        }
    }

    private async Task ShowUsageAsync()
    {
        if (_usageStore is null) return;
        var records = await _usageStore.ReadAsync();
        new UsageWindow(records).Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _coordinator?.Dispose();
        _tray?.Dispose();
        _messageHost?.Dispose();
        if (_ownsMutex) _singleInstance?.ReleaseMutex();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
