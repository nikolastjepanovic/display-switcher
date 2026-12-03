using System.Text;

namespace DisplaySwitcher.Core.Edid;

/// <summary>Fields decoded from an EDID 1.x base block (128 bytes).</summary>
public sealed record EdidInfo
{
    public required string ManufacturerId { get; init; }
    public ushort ProductCode { get; init; }
    public uint SerialNumber { get; init; }
    public string? SerialString { get; init; }
    public string? MonitorName { get; init; }
    public int? ManufactureWeek { get; init; }
    public int? ManufactureYear { get; init; }
    public byte VersionMajor { get; init; }
    public byte VersionMinor { get; init; }
    public int WidthCm { get; init; }
    public int HeightCm { get; init; }
    public int? MinVerticalHz { get; init; }
    public int? MaxVerticalHz { get; init; }
    public int ExtensionCount { get; init; }

    /// <summary>Resolutions and refresh rates the display announces (see <see cref="EdidModes"/>).</summary>
    public IReadOnlyList<Models.DisplayModeInfo> Modes { get; init; } = [];
}

/// <summary>
/// Minimal, defensive EDID parser. Only reads the fields needed to identify a display.
/// Never writes EDID data anywhere.
/// </summary>
public static class EdidParser
{
    private static readonly byte[] Header = [0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00];

    public static bool TryParse(ReadOnlySpan<byte> edid, out EdidInfo? info)
    {
        info = null;
        if (edid.Length < 128 || !edid[..8].SequenceEqual(Header))
        {
            return false;
        }

        string? serialString = null;
        string? name = null;
        int? minV = null, maxV = null;

        for (int offset = 54; offset <= 108; offset += 18)
        {
            var d = edid.Slice(offset, 18);
            // Display descriptors start with 00 00 00 <tag> 00.
            if (d[0] != 0 || d[1] != 0 || d[2] != 0)
            {
                continue;
            }

            switch (d[3])
            {
                case 0xFF:
                    serialString = DecodeDescriptorText(d[5..]);
                    break;
                case 0xFC:
                    name = DecodeDescriptorText(d[5..]);
                    break;
                case 0xFD:
                    // Range limits. Offsets flags in byte 4 add 255 to the rates (EDID 1.4).
                    int minAdd = (d[4] & 0x01) != 0 ? 255 : 0;
                    int maxAdd = (d[4] & 0x02) != 0 ? 255 : 0;
                    minV = d[5] + minAdd;
                    maxV = d[6] + maxAdd;
                    break;
            }
        }

        int week = edid[16];
        int yearByte = edid[17];

        info = new EdidInfo
        {
            ManufacturerId = DecodeManufacturerId(edid[8], edid[9]),
            ProductCode = (ushort)(edid[10] | (edid[11] << 8)),
            SerialNumber = (uint)(edid[12] | (edid[13] << 8) | (edid[14] << 16) | (edid[15] << 24)),
            SerialString = string.IsNullOrWhiteSpace(serialString) ? null : serialString,
            MonitorName = string.IsNullOrWhiteSpace(name) ? null : name,
            ManufactureWeek = week is > 0 and <= 54 ? week : null,
            ManufactureYear = yearByte > 0 ? 1990 + yearByte : null,
            VersionMajor = edid[18],
            VersionMinor = edid[19],
            WidthCm = edid[21],
            HeightCm = edid[22],
            MinVerticalHz = minV,
            MaxVerticalHz = maxV,
            ExtensionCount = edid[126],
            Modes = EdidModes.Read(edid),
        };
        return true;
    }

    /// <summary>Decodes the packed 3-letter PNP manufacturer ID (big-endian, 5 bits per letter).</summary>
    public static string DecodeManufacturerId(byte high, byte low)
    {
        int value = (high << 8) | low;
        char c1 = (char)('A' - 1 + ((value >> 10) & 0x1F));
        char c2 = (char)('A' - 1 + ((value >> 5) & 0x1F));
        char c3 = (char)('A' - 1 + (value & 0x1F));
        return new string([c1, c2, c3]);
    }

    /// <summary>
    /// The Display Configuration API returns the manufacturer ID as a USHORT with the
    /// EDID bytes swapped. This converts it back to the 3-letter code.
    /// </summary>
    public static string DecodeManufacturerIdFromApi(ushort apiValue) =>
        DecodeManufacturerId((byte)(apiValue & 0xFF), (byte)(apiValue >> 8));

    private static string DecodeDescriptorText(ReadOnlySpan<byte> data)
    {
        var sb = new StringBuilder(13);
        foreach (byte b in data)
        {
            if (b == 0x0A || b == 0x00)
            {
                break;
            }

            sb.Append(b is >= 0x20 and < 0x7F ? (char)b : ' ');
        }

        return sb.ToString().Trim();
    }
}
