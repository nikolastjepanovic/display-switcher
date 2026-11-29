using DisplaySwitcher.Core.Models;

namespace DisplaySwitcher.Core.Switching;

/// <summary>Desired state for one display in a switch operation.</summary>
public sealed record DisplayRequest
{
    public required DisplayInfo Display { get; init; }
    public bool Enabled { get; init; }
    public bool IsPrimary { get; init; }

    /// <summary>Mode to restore when enabling (or to apply to an active display). Null keeps the current mode / lets Windows choose.</summary>
    public SavedDisplayMode? Mode { get; init; }
}

/// <summary>
/// Opaque copy of a complete Windows display configuration, used for rollback.
/// The payload is produced and understood only by the platform layer.
/// </summary>
public sealed record ConfigurationBackup
{
    public required string PathsBase64 { get; init; }
    public required string ModesBase64 { get; init; }
    public int PathCount { get; init; }
    public int ModeCount { get; init; }
    public DateTimeOffset CapturedAt { get; init; } = DateTimeOffset.Now;
    public string? Description { get; init; }
}

public sealed record SwitchResult
{
    public bool Success { get; init; }

    /// <summary>True if anything was actually changed in Windows.</summary>
    public bool Changed { get; init; }

    public string Message { get; init; } = string.Empty;

    /// <summary>Things that worked but not exactly as requested (for example a saved refresh rate could not be restored).</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>Configuration before the change, for rollback / "keep changes?" confirmation.</summary>
    public ConfigurationBackup? Backup { get; init; }

    /// <summary>True when the previous configuration was restored automatically after a failure.</summary>
    public bool RolledBack { get; init; }

    public int? Win32Error { get; init; }

    public static SwitchResult Ok(string message, ConfigurationBackup? backup, IReadOnlyList<string>? warnings = null) =>
        new() { Success = true, Changed = true, Message = message, Backup = backup, Warnings = warnings ?? [] };

    public static SwitchResult NoChange(string message) => new() { Success = true, Changed = false, Message = message };

    public static SwitchResult Fail(string message, int? win32Error = null, bool rolledBack = false, ConfigurationBackup? backup = null) =>
        new() { Success = false, Message = message, Win32Error = win32Error, RolledBack = rolledBack, Backup = backup };
}

/// <summary>Reads the current hardware and display configuration.</summary>
public interface IDisplayDetector
{
    DisplayInventory Detect();
}

/// <summary>
/// Applies display configurations. Every method validates first, applies, verifies the
/// result, and restores the previous configuration if verification fails.
/// </summary>
public interface IDisplaySwitcher
{
    /// <summary>Turns a display on or off logically (the cable stays connected).</summary>
    SwitchResult SetDisplayEnabled(DisplayInfo display, bool enabled, SavedDisplayMode? restoreMode);

    /// <summary>Makes a display the Windows primary display.</summary>
    SwitchResult SetPrimary(DisplayInfo display);

    /// <summary>Applies a set of display requests. Displays not listed keep their current state.</summary>
    SwitchResult Apply(IReadOnlyList<DisplayRequest> requests, string description);

    /// <summary>Turns on every connected display using Windows' extend topology. Emergency recovery.</summary>
    SwitchResult EnableAllExtend();

    ConfigurationBackup CaptureBackup(string? description = null);

    SwitchResult Restore(ConfigurationBackup backup);
}
