using System.Runtime.InteropServices;
using DisplaySwitcher.Core.Localization;
using DisplaySwitcher.Core.Switching;
using DisplaySwitcher.Windows.Interop;
using static DisplaySwitcher.Windows.Interop.DisplayConfigNative;

namespace DisplaySwitcher.Windows.DisplayConfig;

/// <summary>Raw result of QueryDisplayConfig: paths and the modes they reference.</summary>
internal sealed class DisplayConfigSnapshot
{
    public DisplayConfigSnapshot(DISPLAYCONFIG_PATH_INFO[] paths, DISPLAYCONFIG_MODE_INFO[] modes)
    {
        Paths = paths;
        Modes = modes;
    }

    public DISPLAYCONFIG_PATH_INFO[] Paths { get; }
    public DISPLAYCONFIG_MODE_INFO[] Modes { get; }

    public static DisplayConfigSnapshot Query(QueryDisplayConfigFlags flags)
    {
        // The configuration can change between the size query and the data query,
        // so retry while Windows reports the buffers are too small. While a display is being
        // switched (by this app, Windows Settings or the driver), Windows can also answer
        // "not supported" or "general failure" for a moment: wait briefly and read again.
        int busyRetries = 0;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            int err = GetDisplayConfigBufferSizes(flags, out uint pathCount, out uint modeCount);
            if (err != ERROR_SUCCESS)
            {
                if (IsBusy(err) && busyRetries++ < BusyRetries)
                {
                    Thread.Sleep(200 * busyRetries);
                    attempt--;
                    continue;
                }

                throw new DisplayConfigException("GetDisplayConfigBufferSizes", err);
            }

            var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
            err = QueryDisplayConfig(flags, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
            if (err == ERROR_INSUFFICIENT_BUFFER)
            {
                continue;
            }

            if (err != ERROR_SUCCESS)
            {
                if (IsBusy(err) && busyRetries++ < BusyRetries)
                {
                    Thread.Sleep(200 * busyRetries);
                    attempt--;
                    continue;
                }

                throw new DisplayConfigException("QueryDisplayConfig", err);
            }

            Array.Resize(ref paths, (int)pathCount);
            Array.Resize(ref modes, (int)modeCount);
            return new DisplayConfigSnapshot(paths, modes);
        }

        throw new DisplayConfigException("QueryDisplayConfig", ERROR_INSUFFICIENT_BUFFER);
    }

    private const int BusyRetries = 5;

    private static bool IsBusy(int err) => err is 31 /* ERROR_GEN_FAILURE */ or 50 /* ERROR_NOT_SUPPORTED */;

    public static DisplayConfigSnapshot QueryActive() => Query(QueryDisplayConfigFlags.OnlyActivePaths);

    public static DisplayConfigSnapshot QueryAll() => Query(QueryDisplayConfigFlags.AllPaths);

    public DISPLAYCONFIG_MODE_INFO? SourceModeOf(in DISPLAYCONFIG_PATH_INFO path) =>
        ModeAt(path.sourceInfo.modeInfoIdx, DISPLAYCONFIG_MODE_INFO_TYPE.Source);

    public DISPLAYCONFIG_MODE_INFO? TargetModeOf(in DISPLAYCONFIG_PATH_INFO path) =>
        ModeAt(path.targetInfo.modeInfoIdx, DISPLAYCONFIG_MODE_INFO_TYPE.Target);

    private DISPLAYCONFIG_MODE_INFO? ModeAt(uint index, DISPLAYCONFIG_MODE_INFO_TYPE type)
    {
        if (index == DISPLAYCONFIG_PATH_MODE_IDX_INVALID || index >= Modes.Length)
        {
            return null;
        }

        var mode = Modes[index];
        return mode.infoType == type ? mode : null;
    }

    public ConfigurationBackup ToBackup(string? description) => new()
    {
        PathsBase64 = Convert.ToBase64String(MemoryMarshal.AsBytes(Paths.AsSpan())),
        ModesBase64 = Convert.ToBase64String(MemoryMarshal.AsBytes(Modes.AsSpan())),
        PathCount = Paths.Length,
        ModeCount = Modes.Length,
        Description = description,
    };

    public static DisplayConfigSnapshot FromBackup(ConfigurationBackup backup)
    {
        byte[] pathBytes = Convert.FromBase64String(backup.PathsBase64);
        byte[] modeBytes = Convert.FromBase64String(backup.ModesBase64);
        if (pathBytes.Length != backup.PathCount * Marshal.SizeOf<DISPLAYCONFIG_PATH_INFO>()
            || modeBytes.Length != backup.ModeCount * Marshal.SizeOf<DISPLAYCONFIG_MODE_INFO>())
        {
            throw new InvalidDataException(Loc.T("Engine.BackupCorrupt"));
        }

        var paths = MemoryMarshal.Cast<byte, DISPLAYCONFIG_PATH_INFO>(pathBytes).ToArray();
        var modes = MemoryMarshal.Cast<byte, DISPLAYCONFIG_MODE_INFO>(modeBytes).ToArray();
        return new DisplayConfigSnapshot(paths, modes);
    }
}

internal sealed class DisplayConfigException : Exception
{
    public DisplayConfigException(string api, int errorCode)
        : base($"{api} failed: {DescribeError(errorCode)} ({errorCode}).")
    {
        Api = api;
        ErrorCode = errorCode;
    }

    public string Api { get; }
    public int ErrorCode { get; }
}
