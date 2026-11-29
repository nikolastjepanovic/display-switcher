using System.Windows.Input;
using DisplaySwitcher.App.Interop;
using DisplaySwitcher.Core.Hotkeys;

namespace DisplaySwitcher.App.Services;

/// <summary>Registers global hotkeys with RegisterHotKey. They work while the app is minimised or in the tray.</summary>
public sealed class HotkeyService : IDisposable
{
    private readonly NativeMessageWindow _window;
    private readonly Dictionary<int, Action> _actions = [];
    private int _nextId = 0x5100;

    public HotkeyService(NativeMessageWindow window)
    {
        _window = window;
        _window.HotkeyPressed += OnHotkey;
    }

    /// <summary>Hotkeys that could not be registered (usually already taken by another app).</summary>
    public List<string> Failed { get; } = [];

    public void Clear()
    {
        foreach (int id in _actions.Keys)
        {
            NativeMethods.UnregisterHotKey(_window.Handle, id);
        }

        _actions.Clear();
        Failed.Clear();
    }

    public bool Register(string? text, Action action)
    {
        if (!HotkeyGesture.TryParse(text, out var gesture) || !TryGetVirtualKey(gesture!.Key, out uint vk))
        {
            if (!string.IsNullOrWhiteSpace(text))
            {
                Failed.Add(text!);
            }

            return false;
        }

        uint mods = NativeMethods.MOD_NOREPEAT;
        if (gesture.Modifiers.HasFlag(HotkeyModifiers.Alt)) mods |= NativeMethods.MOD_ALT;
        if (gesture.Modifiers.HasFlag(HotkeyModifiers.Ctrl)) mods |= NativeMethods.MOD_CONTROL;
        if (gesture.Modifiers.HasFlag(HotkeyModifiers.Shift)) mods |= NativeMethods.MOD_SHIFT;
        if (gesture.Modifiers.HasFlag(HotkeyModifiers.Win)) mods |= NativeMethods.MOD_WIN;

        int id = _nextId++;
        if (!NativeMethods.RegisterHotKey(_window.Handle, id, mods, vk))
        {
            Failed.Add(gesture.ToString());
            return false;
        }

        _actions[id] = action;
        return true;
    }

    /// <summary>Converts the text key of a gesture ("1", "F5", "T") to a Win32 virtual-key code.</summary>
    public static bool TryGetVirtualKey(string keyName, out uint vk)
    {
        vk = 0;
        string name = keyName.Length == 1 && char.IsDigit(keyName[0]) ? "D" + keyName : keyName;
        if (!Enum.TryParse<Key>(name, ignoreCase: true, out var key) || key == Key.None)
        {
            return false;
        }

        vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        return vk != 0;
    }

    /// <summary>Builds gesture text from a WPF key event, or null when only modifiers are pressed.</summary>
    public static string? GestureFromKeyEvent(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin or Key.None or Key.ImeProcessed)
        {
            return null;
        }

        var mods = HotkeyModifiers.None;
        var m = Keyboard.Modifiers;
        if (m.HasFlag(ModifierKeys.Control)) mods |= HotkeyModifiers.Ctrl;
        if (m.HasFlag(ModifierKeys.Alt)) mods |= HotkeyModifiers.Alt;
        if (m.HasFlag(ModifierKeys.Shift)) mods |= HotkeyModifiers.Shift;
        if (m.HasFlag(ModifierKeys.Windows)) mods |= HotkeyModifiers.Win;

        string keyText = key is >= Key.D0 and <= Key.D9 ? ((int)(key - Key.D0)).ToString() : key.ToString();
        string text = new HotkeyGesture(mods, keyText).ToString();
        return HotkeyGesture.TryParse(text, out var g) ? g!.ToString() : null;
    }

    private void OnHotkey(object? sender, int id)
    {
        if (_actions.TryGetValue(id, out var action))
        {
            action();
        }
    }

    public void Dispose()
    {
        Clear();
        _window.HotkeyPressed -= OnHotkey;
    }
}
