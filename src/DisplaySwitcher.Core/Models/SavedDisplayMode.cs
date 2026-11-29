namespace DisplaySwitcher.Core.Models;

/// <summary>
/// A complete, restorable description of how one display was configured:
/// desktop position, resolution, orientation and the exact signal timing (refresh rate).
/// Storing the exact timing is what lets the app re-enable a 4K 240 Hz monitor at 240 Hz
/// instead of letting Windows fall back to a default mode.
/// </summary>
public sealed record SavedDisplayMode
{
    public int Width { get; init; }
    public int Height { get; init; }
    public int PositionX { get; init; }
    public int PositionY { get; init; }

    /// <summary>DISPLAYCONFIG_PIXELFORMAT value (normally 32 bpp).</summary>
    public uint PixelFormat { get; init; }

    /// <summary>DISPLAYCONFIG_ROTATION value (1 = 0°, 2 = 90°, 3 = 180°, 4 = 270°).</summary>
    public int Rotation { get; init; }

    /// <summary>DISPLAYCONFIG_SCALING value.</summary>
    public int Scaling { get; init; }

    public uint RefreshNumerator { get; init; }
    public uint RefreshDenominator { get; init; }
    public int ScanlineOrdering { get; init; }

    /// <summary>Exact target signal timing. Null when it was not available.</summary>
    public TargetTiming? Timing { get; init; }

    public double RefreshRateHz => RefreshDenominator == 0 ? 0 : (double)RefreshNumerator / RefreshDenominator;

    public SavedDisplayMode WithPosition(int x, int y) => this with { PositionX = x, PositionY = y };
}

/// <summary>Mirror of DISPLAYCONFIG_VIDEO_SIGNAL_INFO kept in a portable, human-readable form.</summary>
public sealed record TargetTiming
{
    public ulong PixelRate { get; init; }
    public uint HSyncNumerator { get; init; }
    public uint HSyncDenominator { get; init; }
    public uint VSyncNumerator { get; init; }
    public uint VSyncDenominator { get; init; }
    public uint ActiveWidth { get; init; }
    public uint ActiveHeight { get; init; }
    public uint TotalWidth { get; init; }
    public uint TotalHeight { get; init; }
    public uint VideoStandard { get; init; }
    public int ScanlineOrdering { get; init; }

    public double VSyncHz => VSyncDenominator == 0 ? 0 : (double)VSyncNumerator / VSyncDenominator;
}
