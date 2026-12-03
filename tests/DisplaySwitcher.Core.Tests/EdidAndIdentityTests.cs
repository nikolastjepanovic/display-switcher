using DisplaySwitcher.Core.Edid;
using DisplaySwitcher.Core.Hardware;
using DisplaySwitcher.Core.Identification;
using DisplaySwitcher.Core.Models;

namespace DisplaySwitcher.Core.Tests;

public class EdidParserTests
{
    [Fact]
    public void Reads_modes_from_detailed_timings_and_cta_video_codes()
    {
        var edid = new byte[256];
        TestData.Edid().CopyTo(edid, 0);
        edid[126] = 1;

        // Detailed timing in the base block: 2560x1440, total 2720x1525, 497.76 MHz -> 120 Hz.
        int clock = 49776;
        edid[108] = (byte)clock;
        edid[109] = (byte)(clock >> 8);
        edid[110] = 0x00; // h active low (2560 = 0xA00)
        edid[111] = 0xA0; // h blank low (160)
        edid[112] = 0xA0; // h active high nibble A, h blank high 0
        edid[113] = 0xA0; // v active low (1440 = 0x5A0)
        edid[114] = 0x55; // v blank low (85)
        edid[115] = 0x50; // v active high nibble 5, v blank high 0

        // CTA-861 extension with VICs 97 (3840x2160@60) and 118 (3840x2160@120), 16 with the native flag.
        edid[128] = 0x02;
        edid[129] = 0x03;
        edid[130] = 8; // detailed timings start (none here)
        edid[132] = (2 << 5) | 3;
        edid[133] = 97;
        edid[134] = 118;
        edid[135] = 128 + 16;

        var modes = EdidModes.Read(edid);

        Assert.Contains(modes, m => m is { Width: 3840, Height: 2160, RefreshHz: 120 });
        Assert.Contains(modes, m => m is { Width: 3840, Height: 2160, RefreshHz: 60 });
        Assert.Contains(modes, m => m is { Width: 2560, Height: 1440, RefreshHz: 120 });
        Assert.Contains(modes, m => m is { Width: 1920, Height: 1080, RefreshHz: 60 });
        Assert.True(EdidParser.TryParse(edid, out var info));
        Assert.Equal(modes.Count, info!.Modes.Count);
    }

    [Fact]
    public void Base_block_without_timings_has_no_modes()
    {
        Assert.Empty(EdidModes.Read(TestData.Edid()));
    }

    [Fact]
    public void Parses_identity_fields()
    {
        Assert.True(EdidParser.TryParse(TestData.Edid(), out var info));
        Assert.Equal("GSM", info!.ManufacturerId);
        Assert.Equal(0x5B09, info.ProductCode);
        Assert.Equal(0x01234567u, info.SerialNumber);
        Assert.Equal("SN123", info.SerialString);
        Assert.Equal("LG ULTRAGEAR", info.MonitorName);
        Assert.Equal(2023, info.ManufactureYear);
        Assert.Equal(60, info.WidthCm);
        Assert.Equal(165, info.MaxVerticalHz);
    }

    [Fact]
    public void Rejects_invalid_header_and_short_data()
    {
        var bad = TestData.Edid();
        bad[0] = 0x12;
        Assert.False(EdidParser.TryParse(bad, out _));
        Assert.False(EdidParser.TryParse(new byte[64], out _));
    }

    [Fact]
    public void Missing_descriptors_are_null()
    {
        Assert.True(EdidParser.TryParse(TestData.Edid(name: null, serialText: null), out var info));
        Assert.Null(info!.MonitorName);
        Assert.Null(info.SerialString);
    }

    [Fact]
    public void Decodes_api_manufacturer_id_with_swapped_bytes()
    {
        // "GSM" = 0x1E6D in EDID byte order; the API returns it byte-swapped.
        Assert.Equal("GSM", EdidParser.DecodeManufacturerId(0x1E, 0x6D));
        Assert.Equal("GSM", EdidParser.DecodeManufacturerIdFromApi(0x6D1E));
    }
}

public class DisplayKeyTests
{
    [Fact]
    public void Serial_based_key_survives_port_change()
    {
        var a = TestData.Identity(serialText: "ABC123", instance: "5&1&0&UID256", target: 256);
        var b = TestData.Identity(serialText: "ABC123", instance: "5&1&0&UID999", target: 999);
        Assert.Equal(DisplayKey.Compute(a), DisplayKey.Compute(b));
        Assert.StartsWith("edid:GSM-5B09-sn:ABC123", DisplayKey.Compute(a));
    }

    [Fact]
    public void Identical_monitors_without_serial_get_different_keys()
    {
        var a = TestData.Identity(instance: "5&1&0&UID256");
        var b = TestData.Identity(instance: "5&1&0&UID257");
        Assert.NotEqual(DisplayKey.Compute(a), DisplayKey.Compute(b));
    }

    [Fact]
    public void Placeholder_serial_is_ignored()
    {
        var id = TestData.Identity(serial: 0x01010101);
        Assert.False(id.HasSerial);
    }

    [Fact]
    public void Extracts_instance_from_device_path()
    {
        Assert.Equal(@"DISPLAY\GSM5B09\5&2B2C1E7&0&UID4352",
            DisplayKey.MonitorInstanceFromPath(@"\\?\DISPLAY#GSM5B09#5&2b2c1e7&0&UID4352#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}"));
        Assert.Null(DisplayKey.MonitorInstanceFromPath(null));
        Assert.Null(DisplayKey.MonitorInstanceFromPath("garbage"));
    }

    [Fact]
    public void Display_without_edid_falls_back_to_adapter_and_target()
    {
        var id = new DisplayIdentity { AdapterDevicePath = TestData.NvidiaAdapter, TargetId = 7 };
        Assert.StartsWith("target:", DisplayKey.Compute(id));
        Assert.EndsWith("-7", DisplayKey.Compute(id));
    }
}

public class DisplayMatcherTests
{
    [Fact]
    public void Matches_same_display_after_reboot()
    {
        var inv = TestData.DualMonitorPlusTv();
        var saved = inv.Displays[2].Identity;
        var match = DisplayMatcher.MatchAll([saved], inv.Displays).Single();
        Assert.Equal(MatchOutcome.Matched, match.Outcome);
        Assert.Equal("Samsung TV", match.Display!.FriendlyName);
    }

    [Fact]
    public void Different_model_never_matches()
    {
        var saved = TestData.Identity("DEL", 0xA0B1);
        var live = TestData.DualMonitorPlusTv().Displays;
        Assert.Equal(MatchOutcome.Missing, DisplayMatcher.MatchAll([saved], live).Single().Outcome);
    }

    [Fact]
    public void Same_model_different_serial_never_matches()
    {
        Assert.Equal(0, DisplayMatcher.Score(TestData.Identity(serialText: "A"), TestData.Identity(serialText: "B")));
    }

    [Fact]
    public void Identical_monitors_are_told_apart_by_connector()
    {
        var inv = TestData.DualMonitorPlusTv();
        var matches = DisplayMatcher.MatchAll([inv.Displays[1].Identity, inv.Displays[0].Identity], inv.Displays);
        Assert.Same(inv.Displays[1], matches[0].Display);
        Assert.Same(inv.Displays[0], matches[1].Display);
    }

    [Fact]
    public void Identical_monitors_on_unknown_connectors_are_ambiguous_not_guessed()
    {
        var inv = TestData.DualMonitorPlusTv();
        // Saved on another PC: same model, no serial, different instance paths and adapter.
        var saved = TestData.Identity(instance: "5&9&0&UID1", target: 1, adapter: "other");
        var match = DisplayMatcher.MatchAll([saved], inv.Displays).Single();
        Assert.Equal(MatchOutcome.Ambiguous, match.Outcome);
    }

    [Fact]
    public void Each_live_display_is_used_once()
    {
        var inv = TestData.DualMonitorPlusTv();
        var id = inv.Displays[0].Identity;
        var matches = DisplayMatcher.MatchAll([id, id], inv.Displays);
        Assert.Equal(MatchOutcome.Matched, matches[0].Outcome);
        Assert.NotSame(matches[0].Display, matches[1].Display);
    }

    [Fact]
    public void Tv_with_a_generic_edid_on_the_same_port_is_still_found()
    {
        // The TV sometimes reports itself as "RTK TV" (generic EDID) on the same HDMI port.
        var inv = TestData.DualMonitorPlusTv();
        var saved = TestData.Identity("GSM", 0x84C5, instance: "5&1&0&UID999", target: 258, connection: ConnectionType.Hdmi);
        var match = DisplayMatcher.MatchAll([saved], inv.Displays).Single();
        Assert.Equal(MatchOutcome.Matched, match.Outcome);
        Assert.Equal("Samsung TV", match.Display!.FriendlyName);
    }

    [Fact]
    public void Same_port_fallback_does_not_take_a_display_the_profile_already_uses()
    {
        var inv = TestData.DualMonitorPlusTv();
        var other = TestData.Identity("GSM", 0x84C5, instance: "5&1&0&UID999", target: 258, connection: ConnectionType.Hdmi);
        var matches = DisplayMatcher.MatchAll([inv.Displays[2].Identity, other], inv.Displays);
        Assert.Same(inv.Displays[2], matches[0].Display);
        Assert.Equal(MatchOutcome.Missing, matches[1].Outcome);
    }

    [Fact]
    public void Same_port_fallback_needs_the_same_port()
    {
        var inv = TestData.DualMonitorPlusTv();
        var saved = TestData.Identity("GSM", 0x84C5, instance: "5&1&0&UID999", target: 300, connection: ConnectionType.Hdmi);
        Assert.Equal(MatchOutcome.Missing, DisplayMatcher.MatchAll([saved], inv.Displays).Single().Outcome);
    }
}

public class VendorNamesTests
{
    [Theory]
    [InlineData(0x10DEu, "NVIDIA")]
    [InlineData(0x1002u, "AMD")]
    [InlineData(0x8086u, "Intel")]
    [InlineData(0x1414u, "Microsoft")]
    public void Known_pci_vendors(uint id, string name) => Assert.Equal(name, VendorNames.PciVendor(id));

    [Fact]
    public void Unknown_vendor_is_shown_as_hex() => Assert.Equal("Vendor 0xABCD", VendorNames.PciVendor(0xABCD));

    [Fact]
    public void Parses_pci_ids_from_device_path()
    {
        var (ven, dev) = VendorNames.ParsePciIds(TestData.NvidiaAdapter);
        Assert.Equal(0x10DEu, ven);
        Assert.Equal(0x2C05u, dev);
    }

    [Fact]
    public void Formats_driver_version()
    {
        long packed = (32L << 48) | (0L << 32) | (15L << 16) | 6094L;
        Assert.Equal("32.0.15.6094", VendorNames.FormatDriverVersion(packed));
    }

    [Fact]
    public void Monitor_vendor_falls_back_to_pnp_id()
    {
        Assert.Equal("LG", VendorNames.MonitorVendor("GSM"));
        Assert.Equal("ZZZ", VendorNames.MonitorVendor("ZZZ"));
    }
}
