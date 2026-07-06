using System.Globalization;

namespace SnipTex.Domain;

[Flags]
public enum HotkeyModifiers : uint
{
    None = 0,
    Alt = 0x0001,
    Control = 0x0002,
    Shift = 0x0004,
    Win = 0x0008,
    NoRepeat = 0x4000
}

public sealed record HotkeyGesture(HotkeyModifiers Modifiers, uint VirtualKey)
{
    public static bool TryParse(string? value, out HotkeyGesture gesture)
    {
        gesture = new HotkeyGesture(HotkeyModifiers.None, 0);
        if (string.IsNullOrWhiteSpace(value)) return false;

        var parts = value.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2) return false;

        var modifiers = HotkeyModifiers.NoRepeat;
        uint key = 0;
        foreach (var part in parts)
        {
            switch (part.ToUpperInvariant())
            {
                case "ALT": modifiers |= HotkeyModifiers.Alt; break;
                case "CTRL":
                case "CONTROL": modifiers |= HotkeyModifiers.Control; break;
                case "SHIFT": modifiers |= HotkeyModifiers.Shift; break;
                case "WIN":
                case "WINDOWS": modifiers |= HotkeyModifiers.Win; break;
                default:
                    if (part.Length == 1 && char.IsLetterOrDigit(part[0]))
                    {
                        key = char.ToUpper(part[0], CultureInfo.InvariantCulture);
                    }
                    else if (part.StartsWith('F') &&
                             int.TryParse(part.AsSpan(1), out var functionKey) &&
                             functionKey is >= 1 and <= 24)
                    {
                        key = (uint)(0x70 + functionKey - 1);
                    }
                    else
                    {
                        return false;
                    }
                    break;
            }
        }

        if (key == 0 || (modifiers & ~HotkeyModifiers.NoRepeat) == HotkeyModifiers.None) return false;
        gesture = new HotkeyGesture(modifiers, key);
        return true;
    }
}
