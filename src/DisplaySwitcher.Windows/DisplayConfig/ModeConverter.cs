using DisplaySwitcher.Core.Models;
using DisplaySwitcher.Windows.Interop;

namespace DisplaySwitcher.Windows.DisplayConfig;

/// <summary>Converts between native DISPLAYCONFIG mode structs and the portable <see cref="SavedDisplayMode"/>.</summary>
internal static class ModeConverter
{
    public static SavedDisplayMode? ToSaved(in DISPLAYCONFIG_PATH_INFO path, DISPLAYCONFIG_MODE_INFO? source, DISPLAYCONFIG_MODE_INFO? target)
    {
        if (source is not { } s)
        {
            return null;
        }

        TargetTiming? timing = null;
        if (target is { } t)
        {
            var v = t.targetMode.targetVideoSignalInfo;
            timing = new TargetTiming
            {
                PixelRate = v.pixelRate,
                HSyncNumerator = v.hSyncFreq.Numerator,
                HSyncDenominator = v.hSyncFreq.Denominator,
                VSyncNumerator = v.vSyncFreq.Numerator,
                VSyncDenominator = v.vSyncFreq.Denominator,
                ActiveWidth = v.activeSize.cx,
                ActiveHeight = v.activeSize.cy,
                TotalWidth = v.totalSize.cx,
                TotalHeight = v.totalSize.cy,
                VideoStandard = v.videoStandard,
                ScanlineOrdering = v.scanLineOrdering,
            };
        }

        var refresh = path.targetInfo.refreshRate;
        if (refresh.Denominator == 0 && timing is not null)
        {
            refresh = new DISPLAYCONFIG_RATIONAL { Numerator = timing.VSyncNumerator, Denominator = timing.VSyncDenominator };
        }

        return new SavedDisplayMode
        {
            Width = (int)s.sourceMode.width,
            Height = (int)s.sourceMode.height,
            PositionX = s.sourceMode.position.x,
            PositionY = s.sourceMode.position.y,
            PixelFormat = s.sourceMode.pixelFormat,
            Rotation = path.targetInfo.rotation,
            Scaling = path.targetInfo.scaling,
            RefreshNumerator = refresh.Numerator,
            RefreshDenominator = refresh.Denominator,
            ScanlineOrdering = path.targetInfo.scanLineOrdering,
            Timing = timing,
        };
    }

    public static DISPLAYCONFIG_MODE_INFO ToSourceMode(SavedDisplayMode mode, LUID adapter, uint sourceId) => new()
    {
        infoType = DISPLAYCONFIG_MODE_INFO_TYPE.Source,
        id = sourceId,
        adapterId = adapter,
        sourceMode = new DISPLAYCONFIG_SOURCE_MODE
        {
            width = (uint)mode.Width,
            height = (uint)mode.Height,
            pixelFormat = mode.PixelFormat == 0 ? 4u /* 32 bpp */ : mode.PixelFormat,
            position = new POINTL { x = mode.PositionX, y = mode.PositionY },
        },
    };

    public static DISPLAYCONFIG_MODE_INFO? ToTargetMode(SavedDisplayMode mode, LUID adapter, uint targetId)
    {
        if (mode.Timing is not { } t || t.PixelRate == 0)
        {
            return null;
        }

        return new DISPLAYCONFIG_MODE_INFO
        {
            infoType = DISPLAYCONFIG_MODE_INFO_TYPE.Target,
            id = targetId,
            adapterId = adapter,
            targetMode = new DISPLAYCONFIG_TARGET_MODE
            {
                targetVideoSignalInfo = new DISPLAYCONFIG_VIDEO_SIGNAL_INFO
                {
                    pixelRate = t.PixelRate,
                    hSyncFreq = new DISPLAYCONFIG_RATIONAL { Numerator = t.HSyncNumerator, Denominator = t.HSyncDenominator },
                    vSyncFreq = new DISPLAYCONFIG_RATIONAL { Numerator = t.VSyncNumerator, Denominator = t.VSyncDenominator },
                    activeSize = new DISPLAYCONFIG_2DREGION { cx = t.ActiveWidth, cy = t.ActiveHeight },
                    totalSize = new DISPLAYCONFIG_2DREGION { cx = t.TotalWidth, cy = t.TotalHeight },
                    videoStandard = t.VideoStandard,
                    scanLineOrdering = t.ScanlineOrdering,
                },
            },
        };
    }
}
