using System.Diagnostics;

namespace SnipTex.Windows;

public static class SnippingToolLauncher
{
    public static bool Launch()
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-screenclip:")
            {
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }
}
