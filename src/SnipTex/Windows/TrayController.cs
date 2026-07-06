using System.Drawing;
using System.Windows.Forms;
using SnipTex.Services;

namespace SnipTex.Windows;

public sealed class TrayController : IUserNotifier, IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly Icon _appIcon;
    private Action? _balloonAction;

    public TrayController()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Capture", null, (_, _) => CaptureRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Recognize Clipboard Image", null, (_, _) => RecognizeClipboardRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Settings", null, (_, _) => SettingsRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Usage", null, (_, _) => UsageRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

        _appIcon = Environment.ProcessPath is { } executablePath
            ? Icon.ExtractAssociatedIcon(executablePath) ?? (Icon)SystemIcons.Application.Clone()
            : (Icon)SystemIcons.Application.Clone();

        _icon = new NotifyIcon
        {
            Text = "SnipTex",
            Icon = _appIcon,
            ContextMenuStrip = menu,
            Visible = true
        };
        _icon.DoubleClick += (_, _) => CaptureRequested?.Invoke(this, EventArgs.Empty);
        _icon.BalloonTipClicked += (_, _) =>
        {
            var action = Interlocked.Exchange(ref _balloonAction, null);
            action?.Invoke();
        };
    }

    public event EventHandler? CaptureRequested;
    public event EventHandler? RecognizeClipboardRequested;
    public event EventHandler? SettingsRequested;
    public event EventHandler? UsageRequested;
    public event EventHandler? ExitRequested;

    public void ShowInfo(string title, string message, Action? onClick = null) =>
        Show(title, message, ToolTipIcon.Info, onClick);


    public void ShowError(string title, string message, Action? onClick = null) =>
        Show(title, message, ToolTipIcon.Error, onClick);

    private void Show(string title, string message, ToolTipIcon icon, Action? action)
    {
        _balloonAction = action;
        _icon.BalloonTipTitle = title;
        _icon.BalloonTipText = message;
        _icon.BalloonTipIcon = icon;
        _icon.ShowBalloonTip(icon == ToolTipIcon.Error ? 8000 : 3000);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _appIcon.Dispose();
    }
}
