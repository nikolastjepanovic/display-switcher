using DisplaySwitcher.Core.Localization;

namespace DisplaySwitcher.Core.Models;

/// <summary>
/// Live snapshot of one connected display (monitor, TV, laptop panel or virtual display).
/// </summary>
public sealed record DisplayInfo
{
    /// <summary>Stable key used to remember this display between sessions. See <see cref="Identification.DisplayKey"/>.</summary>
    public required string Key { get; init; }

    public required DisplayIdentity Identity { get; init; }

    /// <summary>Name shown to the user (EDID name, or a generated fallback).</summary>
    public required string FriendlyName { get; init; }

    /// <summary>Human-readable manufacturer name, or the raw PNP ID if unknown.</summary>
    public string? Manufacturer { get; init; }

    /// <summary>Model name from the EDID monitor-name descriptor.</summary>
    public string? Model { get; init; }

    /// <summary>Manufacture year from EDID, if present.</summary>
    public int? ManufactureYear { get; init; }

    /// <summary>Physical size from EDID in centimetres (width, height), if present.</summary>
    public (int WidthCm, int HeightCm)? PhysicalSizeCm { get; init; }

    /// <summary>Maximum vertical refresh rate advertised in the EDID range-limits descriptor.</summary>
    public int? EdidMaxRefreshHz { get; init; }

    /// <summary>Runtime adapter LUID (changes on every boot; never persist it).</summary>
    public ulong AdapterLuid { get; init; }

    public string? AdapterName { get; init; }

    /// <summary>True when Windows reports the cable as connected (the display may still be powered off).</summary>
    public bool IsConnected { get; init; }

    /// <summary>True when the display is part of the Windows desktop right now.</summary>
    public bool IsActive { get; init; }

    public bool IsPrimary { get; init; }

    /// <summary>GDI device name such as \\.\DISPLAY1 (active displays only).</summary>
    public string? GdiDeviceName { get; init; }

    /// <summary>Source ID on the adapter (active displays only).</summary>
    public uint? SourceId { get; init; }

    /// <summary>Current configuration, including exact timing (active displays only).</summary>
    public SavedDisplayMode? CurrentMode { get; init; }

    /// <summary>Preferred (native) resolution reported by the driver.</summary>
    public (int Width, int Height)? NativeResolution { get; init; }

    public double? NativeRefreshHz { get; init; }

    public HdrInfo Hdr { get; init; } = HdrInfo.Unknown;

    /// <summary>Modes Windows reports as available (active displays only).</summary>
    public IReadOnlyList<DisplayModeInfo> SupportedModes { get; init; } = [];

    public string ResolutionText => CurrentMode is { } m ? $"{m.Width} × {m.Height}" : "—";

    public string RefreshText => CurrentMode is { } m && m.RefreshRateHz > 0 ? $"{m.RefreshRateHz:0.##} Hz" : "—";
}

public sealed record DisplayModeInfo(int Width, int Height, int RefreshHz, int BitsPerPixel)
{
    public override string ToString() => $"{Width} × {Height} @ {RefreshHz} Hz";
}

/// <summary>HDR / advanced color state. Read-only: the app reports it but does not change it.</summary>
public sealed record HdrInfo(bool? Supported, bool? Enabled, int? BitsPerColorChannel)
{
    public static HdrInfo Unknown { get; } = new(null, null, null);

    public string ToDisplayString() => Supported switch
    {
        null => Loc.T("Hdr.Unknown"),
        false => Loc.T("Hdr.NotSupported"),
        true => Enabled == true ? Loc.T("Hdr.On") : Loc.T("Hdr.Off"),
    };
}
