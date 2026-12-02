namespace DisplaySwitcher.Core.Settings;

public enum AppTheme
{
    System,
    Light,
    Dark,
}

/// <summary>User preferences, stored as JSON.</summary>
public sealed record AppSettings
{
    /// <summary>UI language code ("en" or "hr"). English is the default.</summary>
    public string Language { get; init; } = "en";

    /// <summary>Put the default sound output back when Windows switches it because a display (TV) was turned on or off.</summary>
    public bool KeepAudioDevice { get; init; } = true;

    public bool StartWithWindows { get; init; }

    /// <summary>Start hidden in the system tray.</summary>
    public bool StartMinimized { get; init; }

    /// <summary>Closing the window keeps the app running in the tray.</summary>
    public bool CloseToTray { get; init; } = true;

    public AppTheme Theme { get; init; } = AppTheme.System;

    public bool HotkeysEnabled { get; init; } = true;

    /// <summary>Global hotkey for the emergency "turn every display on" action.</summary>
    public string? RecoveryHotkey { get; init; } = "Ctrl+Alt+0";

    /// <summary>Ask "Keep these display settings?" after risky changes and revert if there is no answer.</summary>
    public bool ConfirmRiskyChanges { get; init; } = true;

    public int ConfirmTimeoutSeconds { get; init; } = 15;

    /// <summary>Close horizontal gaps when a display in the middle of a row is turned off.</summary>
    public bool CloseGapsOnDisable { get; init; } = true;

    /// <summary>
    /// Put the last applied profile back when Windows changes the layout because a display was
    /// unplugged or turned off with its power button (Windows then applies its own saved layout).
    /// </summary>
    public bool KeepProfileOnDisplayChange { get; init; } = true;

    public bool VerboseLogging { get; init; }

    public string? LastAppliedProfileId { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public int ClampedConfirmTimeout => Math.Clamp(ConfirmTimeoutSeconds, 5, 120);
}
