using System.Runtime.InteropServices;
using DisplaySwitcher.Core.Localization;

namespace DisplaySwitcher.Windows.Interop;

// Managed definitions of the Windows Display Configuration API (wingdi.h / winuser.h).
// Layouts match the Windows SDK exactly; sizes are verified by unit tests.

[Flags]
internal enum QueryDisplayConfigFlags : uint
{
    AllPaths = 0x00000001,
    OnlyActivePaths = 0x00000002,
    DatabaseCurrent = 0x00000004,
}

[Flags]
internal enum SetDisplayConfigFlags : uint
{
    TopologyInternal = 0x00000001,
    TopologyClone = 0x00000002,
    TopologyExtend = 0x00000004,
    TopologyExternal = 0x00000008,
    TopologySupplied = 0x00000010,
    UseSuppliedDisplayConfig = 0x00000020,
    Validate = 0x00000040,
    Apply = 0x00000080,
    NoOptimization = 0x00000100,
    SaveToDatabase = 0x00000200,
    AllowChanges = 0x00000400,
    PathPersistIfRequired = 0x00000800,
    ForceModeEnumeration = 0x00001000,
    AllowPathOrderChanges = 0x00002000,
    VirtualModeAware = 0x00008000,
}

internal enum DISPLAYCONFIG_MODE_INFO_TYPE : int
{
    Source = 1,
    Target = 2,
    DesktopImage = 3,
}

internal enum DISPLAYCONFIG_DEVICE_INFO_TYPE : int
{
    GetSourceName = 1,
    GetTargetName = 2,
    GetTargetPreferredMode = 3,
    GetAdapterName = 4,
    GetAdvancedColorInfo = 9,
}

internal enum DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY : uint
{
    Other = 0xFFFFFFFF,
    HD15 = 0,
    SVideo = 1,
    CompositeVideo = 2,
    ComponentVideo = 3,
    Dvi = 4,
    Hdmi = 5,
    Lvds = 6,
    DJpn = 8,
    Sdi = 9,
    DisplayPortExternal = 10,
    DisplayPortEmbedded = 11,
    UdiExternal = 12,
    UdiEmbedded = 13,
    SdtvDongle = 14,
    Miracast = 15,
    IndirectWired = 16,
    IndirectVirtual = 17,
    DisplayPortUsbTunnel = 18,
    Internal = 0x80000000,
}

[StructLayout(LayoutKind.Sequential)]
internal struct LUID : IEquatable<LUID>
{
    public uint LowPart;
    public int HighPart;

    public readonly ulong Value => ((ulong)(uint)HighPart << 32) | LowPart;

    public static LUID FromValue(ulong value) => new() { LowPart = (uint)value, HighPart = (int)(value >> 32) };

    public readonly bool Equals(LUID other) => LowPart == other.LowPart && HighPart == other.HighPart;
    public override readonly bool Equals(object? obj) => obj is LUID other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(LowPart, HighPart);
    public static bool operator ==(LUID a, LUID b) => a.Equals(b);
    public static bool operator !=(LUID a, LUID b) => !a.Equals(b);
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_RATIONAL
{
    public uint Numerator;
    public uint Denominator;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_2DREGION
{
    public uint cx;
    public uint cy;
}

[StructLayout(LayoutKind.Sequential)]
internal struct POINTL
{
    public int x;
    public int y;
}

[StructLayout(LayoutKind.Sequential)]
internal struct RECTL
{
    public int left;
    public int top;
    public int right;
    public int bottom;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_PATH_SOURCE_INFO
{
    public LUID adapterId;
    public uint id;
    public uint modeInfoIdx;
    public uint statusFlags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_PATH_TARGET_INFO
{
    public LUID adapterId;
    public uint id;
    public uint modeInfoIdx;
    public DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY outputTechnology;
    public int rotation;
    public int scaling;
    public DISPLAYCONFIG_RATIONAL refreshRate;
    public int scanLineOrdering;
    public int targetAvailable; // BOOL
    public uint statusFlags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_PATH_INFO
{
    public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
    public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
    public uint flags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_VIDEO_SIGNAL_INFO
{
    public ulong pixelRate;
    public DISPLAYCONFIG_RATIONAL hSyncFreq;
    public DISPLAYCONFIG_RATIONAL vSyncFreq;
    public DISPLAYCONFIG_2DREGION activeSize;
    public DISPLAYCONFIG_2DREGION totalSize;
    public uint videoStandard;
    public int scanLineOrdering;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_TARGET_MODE
{
    public DISPLAYCONFIG_VIDEO_SIGNAL_INFO targetVideoSignalInfo;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_SOURCE_MODE
{
    public uint width;
    public uint height;
    public uint pixelFormat;
    public POINTL position;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_DESKTOP_IMAGE_INFO
{
    public POINTL PathSourceSize;
    public RECTL DesktopImageRegion;
    public RECTL DesktopImageClip;
}

[StructLayout(LayoutKind.Explicit, Size = 64)]
internal struct DISPLAYCONFIG_MODE_INFO
{
    [FieldOffset(0)] public DISPLAYCONFIG_MODE_INFO_TYPE infoType;
    [FieldOffset(4)] public uint id;
    [FieldOffset(8)] public LUID adapterId;
    [FieldOffset(16)] public DISPLAYCONFIG_TARGET_MODE targetMode;
    [FieldOffset(16)] public DISPLAYCONFIG_SOURCE_MODE sourceMode;
    [FieldOffset(16)] public DISPLAYCONFIG_DESKTOP_IMAGE_INFO desktopImageInfo;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_DEVICE_INFO_HEADER
{
    public DISPLAYCONFIG_DEVICE_INFO_TYPE type;
    public uint size;
    public LUID adapterId;
    public uint id;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct DISPLAYCONFIG_TARGET_DEVICE_NAME
{
    public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
    public uint flags;
    public DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY outputTechnology;
    public ushort edidManufactureId;
    public ushort edidProductCodeId;
    public uint connectorInstance;

    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
    public string monitorFriendlyDeviceName;

    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
    public string monitorDevicePath;

    public readonly bool FriendlyNameFromEdid => (flags & 0x1) != 0;
    public readonly bool EdidIdsValid => (flags & 0x4) != 0;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
{
    public DISPLAYCONFIG_DEVICE_INFO_HEADER header;

    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
    public string viewGdiDeviceName;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct DISPLAYCONFIG_ADAPTER_NAME
{
    public DISPLAYCONFIG_DEVICE_INFO_HEADER header;

    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
    public string adapterDevicePath;
}

[StructLayout(LayoutKind.Explicit, Size = 80)]
internal struct DISPLAYCONFIG_TARGET_PREFERRED_MODE
{
    [FieldOffset(0)] public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
    [FieldOffset(20)] public uint width;
    [FieldOffset(24)] public uint height;
    [FieldOffset(32)] public DISPLAYCONFIG_TARGET_MODE targetMode;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO
{
    public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
    public uint value;
    public int colorEncoding;
    public uint bitsPerColorChannel;

    public readonly bool AdvancedColorSupported => (value & 0x1) != 0;
    public readonly bool AdvancedColorEnabled => (value & 0x2) != 0;
}

internal static class DisplayConfigNative
{
    public const int ERROR_SUCCESS = 0;
    public const int ERROR_ACCESS_DENIED = 5;
    public const int ERROR_GEN_FAILURE = 31;
    public const int ERROR_NOT_SUPPORTED = 50;
    public const int ERROR_INVALID_PARAMETER = 87;
    public const int ERROR_INSUFFICIENT_BUFFER = 122;
    public const int ERROR_BAD_CONFIGURATION = 1610;

    public const uint DISPLAYCONFIG_PATH_ACTIVE = 0x00000001;
    public const uint DISPLAYCONFIG_PATH_MODE_IDX_INVALID = 0xFFFFFFFF;
    public const uint DISPLAYCONFIG_TARGET_IN_USE = 0x00000001;
    public const uint DISPLAYCONFIG_SOURCE_IN_USE = 0x00000001;

    [DllImport("user32.dll")]
    public static extern int GetDisplayConfigBufferSizes(QueryDisplayConfigFlags flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    public static extern int QueryDisplayConfig(
        QueryDisplayConfigFlags flags,
        ref uint numPathArrayElements,
        [Out] DISPLAYCONFIG_PATH_INFO[] pathArray,
        ref uint numModeInfoArrayElements,
        [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
        IntPtr currentTopologyId);

    [DllImport("user32.dll")]
    public static extern int SetDisplayConfig(
        uint numPathArrayElements,
        [In] DISPLAYCONFIG_PATH_INFO[]? pathArray,
        uint numModeInfoArrayElements,
        [In] DISPLAYCONFIG_MODE_INFO[]? modeInfoArray,
        SetDisplayConfigFlags flags);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_TARGET_DEVICE_NAME requestPacket);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_SOURCE_DEVICE_NAME requestPacket);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_ADAPTER_NAME requestPacket);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_TARGET_PREFERRED_MODE requestPacket);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO requestPacket);

    public static string DescribeError(int code) => code switch
    {
        ERROR_SUCCESS => Loc.T("Error.Success"),
        ERROR_ACCESS_DENIED => Loc.T("Error.AccessDenied"),
        ERROR_GEN_FAILURE => Loc.T("Error.GenFailure"),
        ERROR_NOT_SUPPORTED => Loc.T("Error.NotSupported"),
        ERROR_INVALID_PARAMETER => Loc.T("Error.InvalidParameter"),
        ERROR_BAD_CONFIGURATION => Loc.T("Error.BadConfiguration"),
        _ => Loc.F("Error.Other", code),
    };
}
