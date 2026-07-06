using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;

using WpfClipboard = System.Windows.Clipboard;
using WpfTextDataFormat = System.Windows.TextDataFormat;
namespace SnipTex.Windows;

public sealed class ClipboardService
{
    public BitmapSource? TryReadImage()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                if (!WpfClipboard.ContainsImage()) return null;
                var image = WpfClipboard.GetImage();
                image?.Freeze();
                return image;
            }
            catch (COMException) when (attempt < 4)
            {
                Thread.Sleep(25 * (attempt + 1));
            }
        }
        return null;
    }

    public bool TryWriteText(string value)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                WpfClipboard.SetText(value, WpfTextDataFormat.UnicodeText);
                return true;
            }
            catch (COMException) when (attempt < 4)
            {
                Thread.Sleep(25 * (attempt + 1));
            }
        }
        return false;
    }
}
