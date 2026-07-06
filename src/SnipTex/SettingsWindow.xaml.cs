using System.Globalization;
using System.Windows;
using SnipTex.Domain;
using SnipTex.Services;
using SnipTex.Windows;

using WpfButton = System.Windows.Controls.Button;
namespace SnipTex;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly CredentialStore _credentials;
    private readonly Func<AppSettings, string, Task<RecognitionResult>> _test;
    private readonly bool _firstRun;
    private readonly Func<Task> _showUsage;
    private bool _testSucceeded;
    private readonly string _originalApiKey;

    public SettingsWindow(
        AppSettings settings,
        SettingsStore store,
        CredentialStore credentials,
        Func<AppSettings, string, Task<RecognitionResult>> test,
        Func<Task> showUsage,
        bool firstRun)
    {
        InitializeComponent();
        _settings = settings;
        _store = store;
        _credentials = credentials;
        _test = test;
        _showUsage = showUsage;
        _firstRun = firstRun;
        _testSucceeded = !firstRun;
        _originalApiKey = credentials.ReadApiKey() ?? string.Empty;
        DisclosurePanel.Visibility = firstRun ? Visibility.Visible : Visibility.Collapsed;

        HotkeyTextBox.Text = settings.Hotkey;
        EndpointTextBox.Text = settings.ApiEndpoint;
        ModelTextBox.Text = settings.Model;
        ApiKeyBox.Password = _originalApiKey;
        ApiKeyTextBox.Text = _originalApiKey;
        InputPriceTextBox.Text = settings.InputPricePerMillionTokens.ToString(CultureInfo.InvariantCulture);
        OutputPriceTextBox.Text = settings.OutputPricePerMillionTokens.ToString(CultureInfo.InvariantCulture);
        RequestLimitTextBox.Text = settings.PerRequestLimitCny.ToString(CultureInfo.InvariantCulture);
        MonthlyLimitTextBox.Text = settings.MonthlyLimitCny.ToString(CultureInfo.InvariantCulture);
        CustomPromptTextBox.Text = settings.EffectivePrompt;
        StartupCheckBox.IsChecked = settings.StartWithWindows;
    }

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        if (!TryBuildSettings(out var candidate, out var error))
        {
            StatusText.Text = error;
            return;
        }

        var apiKey = CurrentApiKey;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            StatusText.Text = "Enter an API key before testing.";
            return;
        }

        StatusText.Text = "Testing with the current clipboard image...";
        SetButtonsEnabled(false);
        try
        {
            var result = await _test(candidate, apiKey);
            _testSucceeded = result.IsSuccess;
            StatusText.Text = result.IsSuccess
                ? $"Connection succeeded - Estimated CNY {result.EstimatedCostCny:F4} - {result.Latency.TotalSeconds:F1}s"
                : result.ErrorMessage;
        }
        finally
        {
            SetButtonsEnabled(true);
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!TryBuildSettings(out var candidate, out var error))
        {
            StatusText.Text = error;
            return;
        }

        if (_firstRun && !_testSucceeded)
        {
            StatusText.Text = "Test the API successfully before completing first-run setup.";
            return;
        }

        Copy(candidate, _settings);
        var apiKey = CurrentApiKey;
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            _credentials.SaveApiKey(apiKey);
        }
        else if (!string.IsNullOrWhiteSpace(_originalApiKey))
        {
            _credentials.DeleteApiKey();
        }

        _settings.SetupCompleted = true;
        _store.Save(_settings);
        StartupRegistration.SetEnabled(_settings.StartWithWindows);
        DialogResult = true;
    }

    private bool TryBuildSettings(out AppSettings candidate, out string error)
    {
        candidate = new AppSettings();
        error = string.Empty;

        if (!HotkeyGesture.TryParse(HotkeyTextBox.Text, out _))
        {
            error = "Use a hotkey such as Alt+Shift+X.";
            return false;
        }

        if (!Uri.TryCreate(EndpointTextBox.Text.Trim(), UriKind.Absolute, out var endpoint) ||
            endpoint.Scheme != Uri.UriSchemeHttps)
        {
            error = "Enter a valid HTTPS API endpoint.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(ModelTextBox.Text))
        {
            error = "Model is required.";
            return false;
        }

        if (!TryPositiveDecimal(InputPriceTextBox.Text, out var inputPrice) ||
            !TryPositiveDecimal(OutputPriceTextBox.Text, out var outputPrice) ||
            !TryPositiveDecimal(RequestLimitTextBox.Text, out var requestLimit) ||
            !TryPositiveDecimal(MonthlyLimitTextBox.Text, out var monthlyLimit))
        {
            error = "Prices and limits must be positive numbers.";
            return false;
        }

        candidate.SetupCompleted = _settings.SetupCompleted;
        candidate.Hotkey = HotkeyTextBox.Text.Trim();
        candidate.ApiEndpoint = endpoint.ToString();
        candidate.Model = ModelTextBox.Text.Trim();
        candidate.InputPricePerMillionTokens = inputPrice;
        candidate.OutputPricePerMillionTokens = outputPrice;
        candidate.PerRequestLimitCny = requestLimit;
        candidate.MonthlyLimitCny = monthlyLimit;
        candidate.Prompt = CustomPromptTextBox.Text.Trim();
        candidate.StartWithWindows = StartupCheckBox.IsChecked == true;
        candidate.MaxImageEdge = _settings.MaxImageEdge;
        candidate.MaxOutputTokens = _settings.MaxOutputTokens;
        return true;
    }

    private static bool TryPositiveDecimal(string value, out decimal result) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out result) && result > 0;

    private static void Copy(AppSettings source, AppSettings target)
    {
        target.Hotkey = source.Hotkey;
        target.ApiEndpoint = source.ApiEndpoint;
        target.Model = source.Model;
        target.InputPricePerMillionTokens = source.InputPricePerMillionTokens;
        target.OutputPricePerMillionTokens = source.OutputPricePerMillionTokens;
        target.PerRequestLimitCny = source.PerRequestLimitCny;
        target.MonthlyLimitCny = source.MonthlyLimitCny;
        target.Prompt = source.Prompt;
        target.StartWithWindows = source.StartWithWindows;
        target.MaxImageEdge = source.MaxImageEdge;
        target.MaxOutputTokens = source.MaxOutputTokens;
    }

    private void SetButtonsEnabled(bool enabled)
    {
        foreach (var child in ActionButtons.Children)
        {
            if (child is WpfButton button) button.IsEnabled = enabled;
        }
    }
    private string CurrentApiKey =>
        (ApiKeyTextBox.Visibility == Visibility.Visible ? ApiKeyTextBox.Text : ApiKeyBox.Password).Trim();

    private void ToggleApiKeyVisibility_Click(object sender, RoutedEventArgs e)
    {
        if (ApiKeyTextBox.Visibility == Visibility.Visible)
        {
            ApiKeyBox.Password = ApiKeyTextBox.Text;
            ApiKeyTextBox.Visibility = Visibility.Collapsed;
            ApiKeyBox.Visibility = Visibility.Visible;
            ApiKeyVisibilityButton.Content = "Show";
            return;
        }

        ApiKeyTextBox.Text = ApiKeyBox.Password;
        ApiKeyBox.Visibility = Visibility.Collapsed;
        ApiKeyTextBox.Visibility = Visibility.Visible;
        ApiKeyVisibilityButton.Content = "Hide";
    }


    private async void Usage_Click(object sender, RoutedEventArgs e) => await _showUsage();

    private void RestorePrompt_Click(object sender, RoutedEventArgs e) => CustomPromptTextBox.Text = AppSettings.DefaultPrompt;
    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
