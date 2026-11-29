using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using DisplaySwitcher.App.Interop;
using DisplaySwitcher.Core.Localization;
using DisplaySwitcher.Core.Settings;
using Microsoft.Win32;

namespace DisplaySwitcher.App.Services;

/// <summary>"Start with Windows" through the per-user Run key (no admin rights, easy to undo).</summary>
public static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DisplaySwitcher";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
        return key?.GetValue(ValueName) is string;
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
        {
            string exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "DisplaySwitcher.exe");
            key.SetValue(ValueName, $"\"{exe}\" --minimized");
        }
        else if (key.GetValue(ValueName) is not null)
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}

/// <summary>Switches between the light and dark resource dictionaries and themes the title bar.</summary>
public static class ThemeManager
{
    private static AppTheme _current = AppTheme.System;

    public static bool IsDark { get; private set; } = true;

    public static void Apply(AppTheme theme)
    {
        _current = theme;
        IsDark = theme switch
        {
            AppTheme.Dark => true,
            AppTheme.Light => false,
            _ => SystemUsesDarkTheme(),
        };

        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var uri = new Uri(IsDark ? "Themes/Dark.xaml" : "Themes/Light.xaml", UriKind.Relative);
        var palette = new ResourceDictionary { Source = uri };
        if (dictionaries.Count > 0)
        {
            dictionaries[0] = palette;
        }
        else
        {
            dictionaries.Add(palette);
        }

        foreach (Window w in Application.Current.Windows)
        {
            ApplyTitleBar(w);
        }
    }

    public static void Initialize() => SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

    /// <summary>SystemEvents holds static references; always unsubscribe on exit.</summary>
    public static void Shutdown() => SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;

    private static void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (_current == AppTheme.System && e.Category == UserPreferenceCategory.General)
        {
            Application.Current?.Dispatcher.BeginInvoke(() => Apply(AppTheme.System));
        }
    }

    /// <summary>Uses the dark title bar on Windows 10 20H1+ and Windows 11 when the dark theme is active.</summary>
    public static void ApplyTitleBar(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
        {
            window.SourceInitialized += (_, _) => ApplyTitleBar(window);
            return;
        }

        int value = IsDark ? 1 : 0;
        if (NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int)) != 0)
        {
            NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref value, sizeof(int));
        }
    }

    private static bool SystemUsesDarkTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
    }
}

public static class Shell
{
    public static void Open(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or FileNotFoundException)
        {
            MessageBox.Show(Loc.F("Ui.OpenFailed", target, ex.Message), AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
