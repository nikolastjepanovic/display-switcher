using System.Runtime.InteropServices;
using DisplaySwitcher.Core.Edid;
using DisplaySwitcher.Core.Hardware;
using DisplaySwitcher.Core.Identification;
using DisplaySwitcher.Core.Localization;
using DisplaySwitcher.Core.Models;
using DisplaySwitcher.Core.Switching;
using DisplaySwitcher.Windows.DisplayConfig;
using DisplaySwitcher.Windows.Interop;
using static DisplaySwitcher.Windows.Interop.DisplayConfigNative;

namespace DisplaySwitcher.Windows.Detection;

/// <summary>
/// Builds a <see cref="DisplayInventory"/> from Windows-native sources only:
/// QueryDisplayConfig (source of truth for the desktop), DisplayConfigGetDeviceInfo,
/// the EDID cached in the registry, EnumDisplaySettingsEx and DXGI.
/// Works the same for NVIDIA, AMD, Intel, Qualcomm, virtual and USB display adapters.
/// </summary>
public sealed class WindowsDisplayDetector : IDisplayDetector
{
    public DisplayInventory Detect()
    {
        var warnings = new List<string>();
        var all = DisplayConfigSnapshot.QueryAll();
        var active = DisplayConfigSnapshot.QueryActive();

        var activePaths = new Dictionary<(ulong Luid, uint Target), DISPLAYCONFIG_PATH_INFO>();
        foreach (var p in active.Paths)
        {
            if ((p.flags & DISPLAYCONFIG_PATH_ACTIVE) != 0)
            {
                activePaths.TryAdd((p.targetInfo.adapterId.Value, p.targetInfo.id), p);
            }
        }

        // Every target (connector) the drivers report, connected or not.
        var targets = new Dictionary<(ulong Luid, uint Target), TargetSummary>();
        foreach (var p in all.Paths.Concat(active.Paths))
        {
            var key = (p.targetInfo.adapterId.Value, p.targetInfo.id);
            if (!targets.TryGetValue(key, out var t))
            {
                t = new TargetSummary(p.targetInfo.adapterId, p.targetInfo.id, p.targetInfo.outputTechnology);
                targets[key] = t;
            }

            t.Available |= p.targetInfo.targetAvailable != 0;
            t.Sources.Add(p.sourceInfo.id);
        }

        var adapterPaths = new Dictionary<ulong, string?>();
        string? AdapterPath(LUID luid)
        {
            if (!adapterPaths.TryGetValue(luid.Value, out var path))
            {
                path = DeviceInfo.GetAdapterPath(luid);
                adapterPaths[luid.Value] = path;
            }

            return path;
        }

        var dxgi = DxgiAdapterEnumerator.Enumerate(warnings);
        var dxgiByLuid = dxgi.GroupBy(a => a.Luid).ToDictionary(g => g.Key, g => g.First());

        var displays = new List<DisplayInfo>();
        var displayKeyByTarget = new Dictionary<(ulong, uint), DisplayInfo>();
        foreach (var (key, t) in targets)
        {
            bool isActive = activePaths.TryGetValue(key, out var activePath);
            if (!t.Available && !isActive)
            {
                continue;
            }

            try
            {
                var display = BuildDisplay(t, isActive ? activePath : null, active, AdapterPath(t.Adapter), dxgiByLuid);
                displays.Add(display);
                displayKeyByTarget[key] = display;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                warnings.Add($"Could not read display on target {t.TargetId}: {ex.Message}");
            }
        }

        // Two displays can legitimately produce the same key only if the hardware reports
        // identical everything; make keys unique so the UI and profiles stay consistent.
        displays = DeduplicateKeys(displays);
        displayKeyByTarget = displays.ToDictionary(d => (d.AdapterLuid, d.Identity.TargetId));

        var gpus = BuildGpus(targets, displayKeyByTarget, activePaths, dxgi, AdapterPath);

        var ordered = displays
            .OrderByDescending(d => d.IsActive)
            .ThenBy(d => d.CurrentMode?.PositionX ?? int.MaxValue)
            .ThenBy(d => d.CurrentMode?.PositionY ?? int.MaxValue)
            .ThenBy(d => d.FriendlyName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new DisplayInventory { Gpus = gpus, Displays = ordered, Warnings = warnings };
    }

    private static DisplayInfo BuildDisplay(
        TargetSummary t,
        DISPLAYCONFIG_PATH_INFO? activePath,
        DisplayConfigSnapshot active,
        string? adapterPath,
        Dictionary<ulong, DxgiAdapter> dxgiByLuid)
    {
        var name = DeviceInfo.GetTargetName(t.Adapter, t.TargetId);
        var connection = DeviceInfo.MapConnection(name?.outputTechnology ?? t.Technology);
        EdidInfo? edid = EdidRegistryReader.TryRead(name?.monitorDevicePath);

        string? mfg = edid?.ManufacturerId;
        ushort? product = edid?.ProductCode;
        if (name is { EdidIdsValid: true } n)
        {
            mfg ??= EdidParser.DecodeManufacturerIdFromApi(n.edidManufactureId);
            product ??= n.edidProductCodeId;
        }

        var identity = new DisplayIdentity
        {
            EdidManufacturerId = mfg,
            EdidProductCode = product,
            EdidSerialNumber = edid?.SerialNumber,
            EdidSerialString = edid?.SerialString,
            MonitorDevicePath = NullIfEmpty(name?.monitorDevicePath),
            AdapterDevicePath = adapterPath,
            TargetId = t.TargetId,
            ConnectorInstance = name?.connectorInstance ?? 0,
            Connection = connection,
        };

        string friendly = NullIfEmpty(name?.monitorFriendlyDeviceName)
            ?? edid?.MonitorName
            ?? (connection.IsBuiltIn() ? Loc.T("Display.BuiltIn") : null)
            ?? (mfg is not null ? Loc.F("Display.Generic", VendorNames.MonitorVendor(mfg)) : null)
            ?? Loc.F("Display.Generic", connection.ToDisplayString());

        SavedDisplayMode? current = null;
        string? gdi = null;
        uint? sourceId = null;
        if (activePath is { } ap)
        {
            current = ModeConverter.ToSaved(ap, active.SourceModeOf(ap), active.TargetModeOf(ap));
            sourceId = ap.sourceInfo.id;
            gdi = DeviceInfo.GetSourceGdiName(ap.sourceInfo.adapterId, ap.sourceInfo.id);
        }

        var preferred = DeviceInfo.GetPreferredMode(t.Adapter, t.TargetId);
        (int, int)? native = preferred is { width: > 0 } pm ? ((int)pm.width, (int)pm.height) : null;
        double? nativeHz = null;
        if (preferred is { } pv && pv.targetMode.targetVideoSignalInfo.vSyncFreq.Denominator != 0)
        {
            var vs = pv.targetMode.targetVideoSignalInfo.vSyncFreq;
            nativeHz = (double)vs.Numerator / vs.Denominator;
        }

        string? adapterName = dxgiByLuid.TryGetValue(t.Adapter.Value, out var dx) ? dx.Description : null;

        return new DisplayInfo
        {
            Key = DisplayKey.Compute(identity),
            Identity = identity,
            FriendlyName = friendly,
            Manufacturer = VendorNames.MonitorVendor(mfg),
            Model = edid?.MonitorName,
            ManufactureYear = edid?.ManufactureYear,
            PhysicalSizeCm = edid is { WidthCm: > 0, HeightCm: > 0 } ? (edid.WidthCm, edid.HeightCm) : null,
            EdidMaxRefreshHz = edid?.MaxVerticalHz,
            AdapterLuid = t.Adapter.Value,
            AdapterName = adapterName,
            IsConnected = t.Available,
            IsActive = activePath.HasValue,
            IsPrimary = current is { PositionX: 0, PositionY: 0 },
            GdiDeviceName = gdi,
            SourceId = sourceId,
            CurrentMode = current,
            NativeResolution = native,
            NativeRefreshHz = nativeHz,
            Hdr = DeviceInfo.GetHdr(t.Adapter, t.TargetId),
            // Windows lists modes only for a display that is on; for one that is off use the
            // modes its EDID announces, so for example a TV's 120 Hz can be chosen in a profile.
            SupportedModes = gdi is null ? edid?.Modes ?? [] : EnumerateModes(gdi),
        };
    }

    private static List<GpuInfo> BuildGpus(
        Dictionary<(ulong Luid, uint Target), TargetSummary> targets,
        Dictionary<(ulong, uint), DisplayInfo> displays,
        Dictionary<(ulong Luid, uint Target), DISPLAYCONFIG_PATH_INFO> activePaths,
        IReadOnlyList<DxgiAdapter> dxgi,
        Func<LUID, string?> adapterPath)
    {
        var gpus = new List<GpuInfo>();
        var byLuid = targets.Values.GroupBy(t => t.Adapter.Value).ToDictionary(g => g.Key, g => g.ToList());

        IReadOnlyList<PortInfo> PortsFor(ulong luid) =>
            byLuid.TryGetValue(luid, out var list)
                ? list.OrderBy(t => t.TargetId).Select(t =>
                {
                    displays.TryGetValue((luid, t.TargetId), out var d);
                    return new PortInfo
                    {
                        TargetId = t.TargetId,
                        Connection = d?.Identity.Connection ?? DeviceInfo.MapConnection(t.Technology),
                        ConnectorInstance = d?.Identity.ConnectorInstance ?? 0,
                        IsConnected = t.Available,
                        IsActive = activePaths.ContainsKey((luid, t.TargetId)),
                        DisplayKey = d?.Key,
                        DisplayName = d?.FriendlyName,
                    };
                }).ToList()
                : [];

        int? MaxSources(ulong luid) =>
            byLuid.TryGetValue(luid, out var list) ? list.SelectMany(t => t.Sources).Distinct().Count() : null;

        foreach (var a in dxgi.Where(a => !a.IsSoftware))
        {
            var luid = LUID.FromValue(a.Luid);
            gpus.Add(new GpuInfo
            {
                Name = a.Description,
                Vendor = VendorNames.PciVendor(a.VendorId),
                VendorId = a.VendorId,
                DeviceId = a.DeviceId,
                SubSystemId = a.SubSysId,
                Revision = a.Revision,
                Luid = a.Luid,
                DedicatedVideoMemoryBytes = a.DedicatedVideoMemory,
                DriverVersion = a.DriverVersion,
                AdapterDevicePath = byLuid.ContainsKey(a.Luid) ? adapterPath(luid) : null,
                MaxSimultaneousDisplays = MaxSources(a.Luid),
                Ports = PortsFor(a.Luid),
            });
        }

        // Display-only adapters DXGI does not list (for example some USB / indirect display drivers).
        foreach (ulong luid in byLuid.Keys.Where(l => gpus.All(g => g.Luid != l)))
        {
            string? path = adapterPath(LUID.FromValue(luid));
            var (ven, dev) = VendorNames.ParsePciIds(path);
            gpus.Add(new GpuInfo
            {
                Name = ven != 0 ? $"{VendorNames.PciVendor(ven)} display adapter" : "Display adapter",
                Vendor = VendorNames.PciVendor(ven),
                VendorId = ven,
                DeviceId = dev,
                Luid = luid,
                AdapterDevicePath = path,
                MaxSimultaneousDisplays = MaxSources(luid),
                Ports = PortsFor(luid),
            });
        }

        return gpus
            .OrderByDescending(g => g.ActivePortCount)
            .ThenByDescending(g => g.ConnectedPortCount)
            .ThenByDescending(g => g.DedicatedVideoMemoryBytes)
            .ToList();
    }

    private static List<DisplayInfo> DeduplicateKeys(List<DisplayInfo> displays)
    {
        var seen = new Dictionary<string, int>();
        var result = new List<DisplayInfo>(displays.Count);
        foreach (var d in displays)
        {
            if (seen.TryGetValue(d.Key, out int count))
            {
                seen[d.Key] = count + 1;
                result.Add(d with { Key = $"{d.Key}#{count + 1}" });
            }
            else
            {
                seen[d.Key] = 1;
                result.Add(d);
            }
        }

        return result;
    }

    private static IReadOnlyList<DisplayModeInfo> EnumerateModes(string gdiDeviceName)
    {
        var modes = new HashSet<DisplayModeInfo>();
        var dm = new DEVMODE { dmSize = (ushort)Marshal.SizeOf<DEVMODE>(), dmDeviceName = string.Empty, dmFormName = string.Empty };
        for (int i = 0; i < 4096 && User32Native.EnumDisplaySettingsEx(gdiDeviceName, i, ref dm, 0); i++)
        {
            if (dm.dmPelsWidth > 0 && dm.dmBitsPerPel >= 24)
            {
                modes.Add(new DisplayModeInfo((int)dm.dmPelsWidth, (int)dm.dmPelsHeight, (int)dm.dmDisplayFrequency, (int)dm.dmBitsPerPel));
            }
        }

        return modes
            .GroupBy(m => (m.Width, m.Height, m.RefreshHz))
            .Select(g => g.OrderByDescending(m => m.BitsPerPixel).First())
            .OrderByDescending(m => (long)m.Width * m.Height)
            .ThenByDescending(m => m.RefreshHz)
            .ToList();
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private sealed class TargetSummary(LUID adapter, uint targetId, DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY technology)
    {
        public LUID Adapter { get; } = adapter;
        public uint TargetId { get; } = targetId;
        public DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY Technology { get; } = technology;
        public bool Available { get; set; }
        public HashSet<uint> Sources { get; } = [];
    }
}
