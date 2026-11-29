using DisplaySwitcher.Core.Localization;

namespace DisplaySwitcher.Core.Models;

/// <summary>A graphics adapter as seen by Windows (DXGI plus the Display Configuration API).</summary>
public sealed record GpuInfo
{
    public required string Name { get; init; }
    public required string Vendor { get; init; }
    public uint VendorId { get; init; }
    public uint DeviceId { get; init; }
    public uint SubSystemId { get; init; }
    public uint Revision { get; init; }

    /// <summary>Runtime LUID (changes on every boot).</summary>
    public ulong Luid { get; init; }

    public ulong DedicatedVideoMemoryBytes { get; init; }
    public string? DriverVersion { get; init; }
    public string? AdapterDevicePath { get; init; }

    /// <summary>
    /// Maximum number of displays the driver can drive at the same time
    /// (number of distinct display sources reported). Null if the adapter has no display outputs.
    /// </summary>
    public int? MaxSimultaneousDisplays { get; init; }

    /// <summary>Display outputs (targets) the driver reports for this adapter.</summary>
    public IReadOnlyList<PortInfo> Ports { get; init; } = [];

    /// <summary>True for adapters that render but have no display outputs (common on hybrid laptops).</summary>
    public bool IsRenderOnly => Ports.Count == 0;

    public int ConnectedPortCount => Ports.Count(p => p.IsConnected);
    public int ActivePortCount => Ports.Count(p => p.IsActive);

    public string VideoMemoryText => DedicatedVideoMemoryBytes == 0
        ? Loc.T("Gpu.SharedMemory")
        : $"{DedicatedVideoMemoryBytes / (1024.0 * 1024 * 1024):0.#} GB";

    public string PciIdText => VendorId == 0 ? "—" : $"VEN_{VendorId:X4} DEV_{DeviceId:X4}";
}

/// <summary>One display output (connector or virtual target) on a graphics adapter.</summary>
public sealed record PortInfo
{
    public uint TargetId { get; init; }
    public ConnectionType Connection { get; init; }
    public uint ConnectorInstance { get; init; }
    public bool IsConnected { get; init; }
    public bool IsActive { get; init; }

    /// <summary>Key of the connected display, if any.</summary>
    public string? DisplayKey { get; init; }

    public string? DisplayName { get; init; }

    public string StatusText => IsActive ? Loc.T("Port.InUse") : IsConnected ? Loc.T("Port.ConnectedOff") : Loc.T("Port.Empty");
}
