using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DisplaySwitcher.App.Services;
using DisplaySwitcher.Core.Hotkeys;
using DisplaySwitcher.Core.Localization;
using DisplaySwitcher.Core.Settings;
using DisplaySwitcher.Infrastructure;
using Microsoft.Win32;

namespace DisplaySwitcher.App.ViewModels;

/// <summary>
/// Settings page. Every toggle is saved immediately; there is no separate "Save" step
/// except for the recovery shortcut (which must be validated first).
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly DisplayController _controller;
    private readonly AppUi _ui;
    private bool _loading;
    private IReadOnlyList<string> _failedHotkeys = [];

    public SettingsViewModel(DisplayController controller, AppUi ui)
    {
        _controller = controller;
        _ui = ui;
        Load();
    }

    /// <summary>Selected language code ("en" or "hr").</summary>
    [ObservableProperty] private string _language = Loc.DefaultLanguage;
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _startMinimized;
    [ObservableProperty] private bool _closeToTray;
    [ObservableProperty] private bool _keepAudioDevice;
    [ObservableProperty] private bool _hotkeysEnabled;
    [ObservableProperty] private bool _confirmRiskyChanges;
    [ObservableProperty] private bool _closeGapsOnDisable;
    [ObservableProperty] private bool _keepProfileOnDisplayChange;
    [ObservableProperty] private bool _verboseLogging;
    [ObservableProperty] private int _confirmTimeoutSeconds;
    [ObservableProperty] private AppTheme _theme;
    [ObservableProperty] private string _recoveryHotkey = "";
    [ObservableProperty] private string? _hotkeyStatus;

    public string DataFolder => _controller.Paths.DataDirectory;
    public string ModeText => Loc.T(_controller.Paths.IsPortable ? "Set.Portable" : "Set.Installed");

    public void SetHotkeyStatus(IReadOnlyList<string> failed)
    {
        _failedHotkeys = failed;
        HotkeyStatus = failed.Count == 0 ? null : Loc.F("Set.HotkeyFailed", string.Join(", ", failed));
    }

    /// <summary>Refreshes computed texts after a language change.</summary>
    public void RefreshTexts()
    {
        OnPropertyChanged(nameof(ModeText));
        SetHotkeyStatus(_failedHotkeys);
    }

    private void Load()
    {
        _loading = true;
        var s = _controller.Settings;
        Language = Loc.Normalize(s.Language);
        StartWithWindows = StartupManager.IsEnabled();
        StartMinimized = s.StartMinimized;
        CloseToTray = s.CloseToTray;
        KeepAudioDevice = s.KeepAudioDevice;
        HotkeysEnabled = s.HotkeysEnabled;
        ConfirmRiskyChanges = s.ConfirmRiskyChanges;
        CloseGapsOnDisable = s.CloseGapsOnDisable;
        KeepProfileOnDisplayChange = s.KeepProfileOnDisplayChange;
        VerboseLogging = s.VerboseLogging;
        ConfirmTimeoutSeconds = s.ClampedConfirmTimeout;
        Theme = s.Theme;
        RecoveryHotkey = s.RecoveryHotkey ?? "";
        _loading = false;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_loading || e.PropertyName is nameof(HotkeyStatus) or nameof(RecoveryHotkey) or nameof(ModeText))
        {
            return;
        }

        if (e.PropertyName == nameof(StartWithWindows))
        {
            try
            {
                StartupManager.Set(StartWithWindows);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                _ui.ShowError(Loc.F("Set.StartupFailed", ex.Message));
            }
        }

        // Language and theme are single values (not one bool per radio button), so the
        // order in which WPF checks/unchecks radio buttons can never produce a stale value.
        var theme = Theme;
        var updated = _controller.Settings with
        {
            Language = Loc.Normalize(Language),
            StartWithWindows = StartWithWindows,
            StartMinimized = StartMinimized,
            CloseToTray = CloseToTray,
            KeepAudioDevice = KeepAudioDevice,
            HotkeysEnabled = HotkeysEnabled,
            ConfirmRiskyChanges = ConfirmRiskyChanges,
            CloseGapsOnDisable = CloseGapsOnDisable,
            KeepProfileOnDisplayChange = KeepProfileOnDisplayChange,
            VerboseLogging = VerboseLogging,
            ConfirmTimeoutSeconds = Math.Clamp(ConfirmTimeoutSeconds, 5, 120),
            Theme = theme,
        };

        bool themeChanged = updated.Theme != _controller.Settings.Theme;
        bool languageChanged = updated.Language != _controller.Settings.Language;
        _controller.UpdateSettings(updated);
        if (themeChanged)
        {
            ThemeManager.Apply(theme);
        }

        if (languageChanged)
        {
            Loc.Instance.SetLanguage(updated.Language);
        }
    }

    [RelayCommand]
    private void SaveRecoveryHotkey()
    {
        string? normalized = string.IsNullOrWhiteSpace(RecoveryHotkey) ? null : HotkeyGesture.Normalize(RecoveryHotkey);
        if (!string.IsNullOrWhiteSpace(RecoveryHotkey) && normalized is null)
        {
            _ui.ShowError(Loc.T("Set.HotkeyInvalid"));
            return;
        }

        if (normalized is not null && HotkeyGesture.FindDuplicates(_controller.Profiles.Select(p => p.Hotkey).Append(normalized)).Count > 0)
        {
            _ui.ShowError(Loc.F("Set.HotkeyUsed", normalized));
            return;
        }

        _controller.UpdateSettings(_controller.Settings with { RecoveryHotkey = normalized });
        _ui.ShowStatus(normalized is null ? Loc.T("Set.RecoveryRemoved") : Loc.F("Set.RecoverySet", normalized));
    }

    [RelayCommand]
    private void OpenDataFolder() => Shell.Open(_controller.Paths.DataDirectory);

    [RelayCommand]
    private void OpenLogFolder() => Shell.Open(_controller.Paths.LogDirectory);

    [RelayCommand]
    private void BackupAll()
    {
        var dialog = new SaveFileDialog
        {
            Title = Loc.T("Set.BackupTitle"),
            Filter = Loc.T("Prof.FileFilter"),
            FileName = $"display-switcher-backup-{DateTime.Now:yyyy-MM-dd}.json",
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            ProfileStore.Export(dialog.FileName, _controller.Profiles);
            _ui.ShowStatus(Loc.T("Set.BackupSaved"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _ui.ShowError(Loc.F("Set.BackupFailed", ex.Message));
        }
    }

    [RelayCommand]
    private Task RestoreLastKnownGoodAsync() => _controller.RestoreLastKnownGoodAsync();

    [RelayCommand]
    private Task EmergencyEnableAllAsync() => _controller.EmergencyEnableAllAsync();
}
