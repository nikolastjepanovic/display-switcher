using System.Runtime.InteropServices;
using DisplaySwitcher.Core.Models;
using DisplaySwitcher.Windows.Interop;
using static DisplaySwitcher.Windows.Interop.DisplayConfigNative;

namespace DisplaySwitcher.Windows.DisplayConfig;

/// <summary>Typed wrappers around DisplayConfigGetDeviceInfo. All return null on failure.</summary>
internal static class DeviceInfo
{
    public static DISPLAYCONFIG_TARGET_DEVICE_NAME? GetTargetName(LUID adapter, uint targetId)
    {
        var req = new DISPLAYCONFIG_TARGET_DEVICE_NAME
        {
            header = Header<DISPLAYCONFIG_TARGET_DEVICE_NAME>(DISPLAYCONFIG_DEVICE_INFO_TYPE.GetTargetName, adapter, targetId),
            monitorFriendlyDeviceName = string.Empty,
            monitorDevicePath = string.Empty,
        };
        return DisplayConfigGetDeviceInfo(ref req) == ERROR_SUCCESS ? req : null;
    }

    public static string? GetSourceGdiName(LUID adapter, uint sourceId)
    {
        var req = new DISPLAYCONFIG_SOURCE_DEVICE_NAME
        {
            header = Header<DISPLAYCONFIG_SOURCE_DEVICE_NAME>(DISPLAYCONFIG_DEVICE_INFO_TYPE.GetSourceName, adapter, sourceId),
            viewGdiDeviceName = string.Empty,
        };
        return DisplayConfigGetDeviceInfo(ref req) == ERROR_SUCCESS ? req.viewGdiDeviceName : null;
    }

    public static string? GetAdapterPath(LUID adapter)
    {
        var req = new DISPLAYCONFIG_ADAPTER_NAME
        {
            header = Header<DISPLAYCONFIG_ADAPTER_NAME>(DISPLAYCONFIG_DEVICE_INFO_TYPE.GetAdapterName, adapter, 0),
            adapterDevicePath = string.Empty,
        };
        return DisplayConfigGetDeviceInfo(ref req) == ERROR_SUCCESS ? req.adapterDevicePath : null;
    }

    public static DISPLAYCONFIG_TARGET_PREFERRED_MODE? GetPreferredMode(LUID adapter, uint targetId)
    {
        var req = new DISPLAYCONFIG_TARGET_PREFERRED_MODE
        {
            header = Header<DISPLAYCONFIG_TARGET_PREFERRED_MODE>(DISPLAYCONFIG_DEVICE_INFO_TYPE.GetTargetPreferredMode, adapter, targetId),
        };
        return DisplayConfigGetDeviceInfo(ref req) == ERROR_SUCCESS ? req : null;
    }

    public static HdrInfo GetHdr(LUID adapter, uint targetId)
    {
        var req = new DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO
        {
            header = Header<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO>(DISPLAYCONFIG_DEVICE_INFO_TYPE.GetAdvancedColorInfo, adapter, targetId),
        };
        if (DisplayConfigGetDeviceInfo(ref req) != ERROR_SUCCESS)
        {
            return HdrInfo.Unknown;
        }

        return new HdrInfo(req.AdvancedColorSupported, req.AdvancedColorEnabled, (int)req.bitsPerColorChannel);
    }

    private static DISPLAYCONFIG_DEVICE_INFO_HEADER Header<T>(DISPLAYCONFIG_DEVICE_INFO_TYPE type, LUID adapter, uint id) => new()
    {
        type = type,
        size = (uint)Marshal.SizeOf<T>(),
        adapterId = adapter,
        id = id,
    };

    public static ConnectionType MapConnection(DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY tech) => tech switch
    {
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.HD15 => ConnectionType.Vga,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.SVideo => ConnectionType.SVideo,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.CompositeVideo => ConnectionType.Composite,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.ComponentVideo => ConnectionType.Component,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.Dvi => ConnectionType.Dvi,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.Hdmi => ConnectionType.Hdmi,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.Lvds => ConnectionType.Internal,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DJpn => ConnectionType.DJpn,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.Sdi => ConnectionType.Sdi,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DisplayPortExternal => ConnectionType.DisplayPort,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DisplayPortEmbedded => ConnectionType.DisplayPortEmbedded,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.UdiExternal => ConnectionType.Udi,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.UdiEmbedded => ConnectionType.UdiEmbedded,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.SdtvDongle => ConnectionType.SdtvDongle,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.Miracast => ConnectionType.Miracast,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.IndirectWired => ConnectionType.IndirectWired,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.IndirectVirtual => ConnectionType.IndirectVirtual,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DisplayPortUsbTunnel => ConnectionType.DisplayPortUsbTunnel,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.Internal => ConnectionType.Internal,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.Other => ConnectionType.Other,
        _ => ConnectionType.Unknown,
    };
}
