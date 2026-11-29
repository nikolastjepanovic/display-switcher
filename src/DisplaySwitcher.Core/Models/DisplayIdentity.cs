namespace DisplaySwitcher.Core.Models;

/// <summary>
/// Everything known about "which physical display is this". Stored inside profiles so the
/// same monitor can be found again after a reboot, a driver update or a cable swap.
/// Display names alone are never used for identification because two identical
/// monitors report the same name.
/// </summary>
public sealed record DisplayIdentity
{
    /// <summary>Three-letter PNP manufacturer ID from EDID (for example "GSM", "SAM", "DEL").</summary>
    public string? EdidManufacturerId { get; init; }

    /// <summary>EDID product code.</summary>
    public ushort? EdidProductCode { get; init; }

    /// <summary>Numeric EDID serial number (bytes 12-15). Zero or missing on many displays.</summary>
    public uint? EdidSerialNumber { get; init; }

    /// <summary>Text serial number from the EDID 0xFF descriptor, if present.</summary>
    public string? EdidSerialString { get; init; }

    /// <summary>Monitor device interface path (\\?\DISPLAY#...#{guid}). Stable per connector.</summary>
    public string? MonitorDevicePath { get; init; }

    /// <summary>Device path of the graphics adapter driving the display. Stable across reboots, unlike the LUID.</summary>
    public string? AdapterDevicePath { get; init; }

    /// <summary>Driver-assigned target (connector) ID on the adapter.</summary>
    public uint TargetId { get; init; }

    /// <summary>Connector instance number reported by the driver.</summary>
    public uint ConnectorInstance { get; init; }

    public ConnectionType Connection { get; init; }

    /// <summary>True when the EDID contains a usable serial number.</summary>
    public bool HasSerial =>
        !string.IsNullOrWhiteSpace(EdidSerialString) || (EdidSerialNumber is { } n && n != 0 && n != 0x01010101);

    public bool HasEdidIds => !string.IsNullOrEmpty(EdidManufacturerId) && EdidProductCode.HasValue;
}
