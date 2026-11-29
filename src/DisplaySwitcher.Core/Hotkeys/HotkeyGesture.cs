namespace DisplaySwitcher.Core.Hotkeys;

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Ctrl = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>
/// A global keyboard shortcut such as "Ctrl+Alt+1". The key part is a key name
/// ("1", "F5", "T", "NumPad3"); conversion to a virtual-key code happens in the UI layer.
/// </summary>
public sealed record HotkeyGesture(HotkeyModifiers Modifiers, string Key)
{
    public static bool TryParse(string? text, out HotkeyGesture? gesture)
    {
        gesture = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return false;
        }

        var mods = HotkeyModifiers.None;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            HotkeyModifiers m = parts[i].ToUpperInvariant() switch
            {
                "CTRL" or "CONTROL" => HotkeyModifiers.Ctrl,
                "ALT" => HotkeyModifiers.Alt,
                "SHIFT" => HotkeyModifiers.Shift,
                "WIN" or "WINDOWS" => HotkeyModifiers.Win,
                _ => HotkeyModifiers.None,
            };
            if (m == HotkeyModifiers.None || mods.HasFlag(m))
            {
                return false;
            }

            mods |= m;
        }

        string key = parts[^1];
        if (key.Length == 0 || IsModifierName(key))
        {
            return false;
        }

        // A global hotkey without Ctrl/Alt/Win would steal normal typing.
        if ((mods & (HotkeyModifiers.Ctrl | HotkeyModifiers.Alt | HotkeyModifiers.Win)) == 0)
        {
            return false;
        }

        gesture = new HotkeyGesture(mods, NormalizeKey(key));
        return true;
    }

    public override string ToString()
    {
        var parts = new List<string>(5);
        if (Modifiers.HasFlag(HotkeyModifiers.Ctrl)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        parts.Add(Key);
        return string.Join('+', parts);
    }

    /// <summary>Normalised text form used to detect duplicates, or null if invalid.</summary>
    public static string? Normalize(string? text) => TryParse(text, out var g) ? g!.ToString() : null;

    /// <summary>Returns the hotkeys that are assigned more than once.</summary>
    public static IReadOnlyList<string> FindDuplicates(IEnumerable<string?> hotkeys) =>
        hotkeys.Select(Normalize).OfType<string>().GroupBy(h => h, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1).Select(g => g.Key).ToList();

    private static bool IsModifierName(string key) =>
        key.ToUpperInvariant() is "CTRL" or "CONTROL" or "ALT" or "SHIFT" or "WIN" or "WINDOWS";

    private static string NormalizeKey(string key)
    {
        if (key.Length == 1)
        {
            return key.ToUpperInvariant();
        }

        // D1 -> 1 (WPF key names for the number row).
        if (key.Length == 2 && (key[0] == 'D' || key[0] == 'd') && char.IsDigit(key[1]))
        {
            return key[1].ToString();
        }

        return char.ToUpperInvariant(key[0]) + key[1..];
    }
}
