using System.Text.RegularExpressions;

namespace DisplaySwitcher.Core.Hardware;

/// <summary>
/// Lookup tables that turn numeric IDs into readable names. These are only labels:
/// no behaviour in the app depends on the vendor.
/// </summary>
public static partial class VendorNames
{
    private static readonly Dictionary<uint, string> PciVendors = new()
    {
        [0x10DE] = "NVIDIA",
        [0x1002] = "AMD",
        [0x1022] = "AMD",
        [0x8086] = "Intel",
        [0x1414] = "Microsoft",
        [0x5143] = "Qualcomm",
        [0x4D4F4351] = "Qualcomm",
        [0x15AD] = "VMware",
        [0x80EE] = "VirtualBox",
        [0x1AB8] = "Parallels",
        [0x1234] = "QEMU",
        [0x1AF4] = "Red Hat (VirtIO)",
        [0x1A03] = "ASPEED",
        [0x102B] = "Matrox",
        [0x1D17] = "Zhaoxin",
        [0x17CB] = "Qualcomm",
        [0x13B5] = "ARM",
        [0x1010] = "Imagination",
        [0x17E9] = "DisplayLink",
        [0x5333] = "S3",
        [0x18CA] = "XGI",
        [0x1EAE] = "Moore Threads",
    };

    private static readonly Dictionary<string, string> MonitorVendors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ACI"] = "ASUS", ["AUS"] = "ASUS", ["ACR"] = "Acer", ["AOC"] = "AOC", ["APP"] = "Apple",
        ["AUO"] = "AU Optronics", ["BNQ"] = "BenQ", ["BOE"] = "BOE", ["CMN"] = "Innolux",
        ["CMO"] = "Chi Mei", ["DEL"] = "Dell", ["EIZ"] = "EIZO", ["ENC"] = "EIZO", ["GBT"] = "Gigabyte",
        ["GSM"] = "LG", ["LGD"] = "LG Display", ["HPN"] = "HP", ["HWP"] = "HP", ["HKC"] = "HKC",
        ["IVM"] = "iiyama", ["LEN"] = "Lenovo", ["MEI"] = "Panasonic", ["MSI"] = "MSI", ["MSF"] = "Microsoft",
        ["NEC"] = "NEC", ["PHL"] = "Philips", ["SAM"] = "Samsung", ["SEC"] = "Samsung", ["SDC"] = "Samsung Display",
        ["SHP"] = "Sharp", ["SNY"] = "Sony", ["TCL"] = "TCL", ["HEC"] = "Hisense", ["HIS"] = "Hisense",
        ["TSB"] = "Toshiba", ["VSC"] = "ViewSonic", ["VIZ"] = "Vizio", ["XMI"] = "Xiaomi", ["MAX"] = "Belinea",
        ["FUS"] = "Fujitsu", ["HSD"] = "HannStar", ["HSL"] = "Hansol", ["IQT"] = "Hyundai", ["KOS"] = "KOIOS",
        ["PNP"] = "Generic", ["RHT"] = "Red Hat", ["VSN"] = "Virtual", ["MS_"] = "Microsoft",
        ["CSO"] = "CSOT", ["TMX"] = "Tianma", ["IVO"] = "InfoVision", ["SKG"] = "Skyworth", ["PNS"] = "Pixio",
        ["ALI"] = "Alienware", ["MZI"] = "Medion", ["GWD"] = "GreenWorld", ["ONN"] = "onn",
    };

    public static string PciVendor(uint vendorId) =>
        PciVendors.TryGetValue(vendorId, out var name) ? name : vendorId == 0 ? "Unknown" : $"Vendor 0x{vendorId:X4}";

    public static string? MonitorVendor(string? pnpId) =>
        pnpId is null ? null : MonitorVendors.TryGetValue(pnpId, out var name) ? name : pnpId;

    /// <summary>Extracts vendor and device IDs from a PCI device path ("...VEN_10DE&amp;DEV_2C05...").</summary>
    public static (uint VendorId, uint DeviceId) ParsePciIds(string? devicePath)
    {
        if (string.IsNullOrEmpty(devicePath))
        {
            return (0, 0);
        }

        var m = PciIdRegex().Match(devicePath);
        if (!m.Success)
        {
            return (0, 0);
        }

        return (Convert.ToUInt32(m.Groups[1].Value, 16), Convert.ToUInt32(m.Groups[2].Value, 16));
    }

    /// <summary>Formats a DXGI user-mode driver version (packed 4 x 16 bit) as a.b.c.d.</summary>
    public static string FormatDriverVersion(long packed)
    {
        ulong v = unchecked((ulong)packed);
        return $"{(v >> 48) & 0xFFFF}.{(v >> 32) & 0xFFFF}.{(v >> 16) & 0xFFFF}.{v & 0xFFFF}";
    }

    [GeneratedRegex(@"VEN_([0-9A-Fa-f]{4}).*?DEV_([0-9A-Fa-f]{4})", RegexOptions.CultureInvariant)]
    private static partial Regex PciIdRegex();
}
