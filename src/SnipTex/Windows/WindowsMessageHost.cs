using System.Runtime.InteropServices;
using System.Windows.Interop;
using SnipTex.Domain;

namespace SnipTex.Windows;

public sealed class WindowsMessageHost : IDisposable
{
    private const int HotkeyId = 0x534E;
    private const int WmHotkey = 0x0312;
    private const int WmClipboardUpdate = 0x031D;
    private readonly HwndSource _source;
    private bool _hotkeyRegistered;

    public WindowsMessageHost()
    {
        var parameters = new HwndSourceParameters("SnipTex.MessageHost")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
        if (!AddClipboardFormatListener(_source.Handle))
        {
            throw new InvalidOperationException("Unable to listen for clipboard updates.");
        }
    }

    public event EventHandler? HotkeyPressed;
    public event EventHandler<uint>? ClipboardUpdated;

    public bool RegisterHotkey(HotkeyGesture gesture)
    {
        UnregisterHotkey();
        _hotkeyRegistered = RegisterHotKey(
            _source.Handle,
            HotkeyId,
            (uint)gesture.Modifiers,
            gesture.VirtualKey);
        return _hotkeyRegistered;
    }

    public void UnregisterHotkey()
    {
        if (!_hotkeyRegistered) return;
        UnregisterHotKey(_source.Handle, HotkeyId);
        _hotkeyRegistered = false;
    }

    public static uint ClipboardSequenceNumber => GetClipboardSequenceNumber();

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            HotkeyPressed?.Invoke(this, EventArgs.Empty);
        }
        else if (message == WmClipboardUpdate)
        {
            ClipboardUpdated?.Invoke(this, GetClipboardSequenceNumber());
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterHotkey();
        RemoveClipboardFormatListener(_source.Handle);
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();
}
