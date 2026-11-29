using DisplaySwitcher.Core.Identification;
using DisplaySwitcher.Core.Models;

namespace DisplaySwitcher.Core.Tests;

/// <summary>Mock display configurations used across tests (no real hardware needed).</summary>
internal static class TestData
{
    public const string NvidiaAdapter = @"\\?\PCI#VEN_10DE&DEV_2C05&SUBSYS_00000000&REV_A1#4&1234&0&0008#{5b45201d-f2f2-4f3b-85bb-30ff1f953599}";

    public static DisplayIdentity Identity(
        string mfg = "GSM",
        ushort product = 0x5B09,
        uint? serial = null,
        string? serialText = null,
        string instance = "5&2b2c1e7&0&UID4352",
        uint target = 4352,
        ConnectionType connection = ConnectionType.DisplayPort,
        string adapter = NvidiaAdapter) => new()
    {
        EdidManufacturerId = mfg,
        EdidProductCode = product,
        EdidSerialNumber = serial,
        EdidSerialString = serialText,
        MonitorDevicePath = $@"\\?\DISPLAY#{mfg}{product:X4}#{instance}#{{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}}",
        AdapterDevicePath = adapter,
        TargetId = target,
        Connection = connection,
    };

    public static DisplayInfo Display(DisplayIdentity id, string name, bool active = true, bool primary = false, int x = 0, int width = 2560) => new()
    {
        Key = DisplayKey.Compute(id),
        Identity = id,
        FriendlyName = name,
        IsConnected = true,
        IsActive = active,
        IsPrimary = primary,
        AdapterLuid = 0x1234,
        CurrentMode = active ? new SavedDisplayMode { Width = width, Height = 1440, PositionX = x, RefreshNumerator = 144000, RefreshDenominator = 1000 } : null,
    };

    /// <summary>Two identical monitors without serials on DisplayPort plus a TV on HDMI (the classic "mouse escapes to the TV" setup).</summary>
    public static DisplayInventory DualMonitorPlusTv(bool tvActive = true)
    {
        var left = Display(Identity(instance: "5&1&0&UID256", target: 256), "LG ULTRAGEAR", primary: true, x: 0);
        var right = Display(Identity(instance: "5&1&0&UID257", target: 257), "LG ULTRAGEAR", x: 2560);
        var tv = Display(Identity("SAM", 0x7343, instance: "5&1&0&UID258", target: 258, connection: ConnectionType.Hdmi), "Samsung TV", active: tvActive, x: 5120, width: 3840);
        return new DisplayInventory { Gpus = [], Displays = [left, right, tv] };
    }

    /// <summary>Builds a valid 128-byte EDID base block.</summary>
    public static byte[] Edid(string mfg = "GSM", ushort product = 0x5B09, uint serial = 0x01234567, string? name = "LG ULTRAGEAR", string? serialText = "SN123", int maxHz = 165)
    {
        var e = new byte[128];
        byte[] header = [0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00];
        header.CopyTo(e, 0);
        int packed = ((mfg[0] - 'A' + 1) << 10) | ((mfg[1] - 'A' + 1) << 5) | (mfg[2] - 'A' + 1);
        e[8] = (byte)(packed >> 8);
        e[9] = (byte)packed;
        e[10] = (byte)product;
        e[11] = (byte)(product >> 8);
        BitConverter.GetBytes(serial).CopyTo(e, 12);
        e[16] = 12;
        e[17] = 33; // 2023
        e[18] = 1;
        e[19] = 4;
        e[21] = 60;
        e[22] = 34;
        WriteDescriptor(e, 54, 0xFC, name);
        WriteDescriptor(e, 72, 0xFF, serialText);
        e[90 + 3] = 0xFD;
        e[90 + 5] = 48;
        e[90 + 6] = (byte)Math.Min(255, maxHz);
        return e;
    }

    private static void WriteDescriptor(byte[] e, int offset, byte tag, string? text)
    {
        if (text is null)
        {
            e[offset] = 1; // Not a display descriptor.
            return;
        }

        e[offset + 3] = tag;
        for (int i = 0; i < 13; i++)
        {
            e[offset + 5 + i] = i < text.Length ? (byte)text[i] : i == text.Length ? (byte)0x0A : (byte)0x20;
        }
    }
}
