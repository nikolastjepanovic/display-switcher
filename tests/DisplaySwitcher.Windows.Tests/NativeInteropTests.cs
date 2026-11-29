using System.Runtime.InteropServices;
using DisplaySwitcher.Core.Diagnostics;
using DisplaySwitcher.Windows.DisplayConfig;
using DisplaySwitcher.Windows.Detection;
using DisplaySwitcher.Windows.Interop;
using Xunit.Abstractions;

namespace DisplaySwitcher.Windows.Tests;

/// <summary>Struct layouts must match the Windows SDK byte for byte, or SetDisplayConfig corrupts configurations.</summary>
public class StructLayoutTests
{
    [Fact] public void PathInfo_is_72_bytes() => Assert.Equal(72, Marshal.SizeOf<DISPLAYCONFIG_PATH_INFO>());
    [Fact] public void ModeInfo_is_64_bytes() => Assert.Equal(64, Marshal.SizeOf<DISPLAYCONFIG_MODE_INFO>());
    [Fact] public void VideoSignalInfo_is_48_bytes() => Assert.Equal(48, Marshal.SizeOf<DISPLAYCONFIG_VIDEO_SIGNAL_INFO>());
    [Fact] public void SourceMode_is_20_bytes() => Assert.Equal(20, Marshal.SizeOf<DISPLAYCONFIG_SOURCE_MODE>());
    [Fact] public void TargetDeviceName_is_420_bytes() => Assert.Equal(420, Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>());
    [Fact] public void SourceDeviceName_is_84_bytes() => Assert.Equal(84, Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DEVICE_NAME>());
    [Fact] public void AdapterName_is_276_bytes() => Assert.Equal(276, Marshal.SizeOf<DISPLAYCONFIG_ADAPTER_NAME>());
    [Fact] public void PreferredMode_is_80_bytes() => Assert.Equal(80, Marshal.SizeOf<DISPLAYCONFIG_TARGET_PREFERRED_MODE>());
    [Fact] public void AdvancedColorInfo_is_32_bytes() => Assert.Equal(32, Marshal.SizeOf<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO>());
    [Fact] public void DevMode_is_220_bytes() => Assert.Equal(220, Marshal.SizeOf<DEVMODE>());

    [Fact]
    public void Mode_union_offsets_match_sdk()
    {
        Assert.Equal(16, (int)Marshal.OffsetOf<DISPLAYCONFIG_MODE_INFO>(nameof(DISPLAYCONFIG_MODE_INFO.targetMode)));
        Assert.Equal(16, (int)Marshal.OffsetOf<DISPLAYCONFIG_MODE_INFO>(nameof(DISPLAYCONFIG_MODE_INFO.sourceMode)));
        Assert.Equal(20, (int)Marshal.OffsetOf<DISPLAYCONFIG_PATH_INFO>(nameof(DISPLAYCONFIG_PATH_INFO.targetInfo)));
        Assert.Equal(68, (int)Marshal.OffsetOf<DISPLAYCONFIG_PATH_INFO>(nameof(DISPLAYCONFIG_PATH_INFO.flags)));
    }

    [Fact]
    public void Luid_round_trips()
    {
        var luid = LUID.FromValue(0x0000_0001_0000_F00Dul);
        Assert.Equal(0xF00Du, luid.LowPart);
        Assert.Equal(1, luid.HighPart);
        Assert.Equal(0x0000_0001_0000_F00Dul, luid.Value);
    }
}

/// <summary>
/// Read-only tests against the real Windows display stack of the machine running the tests.
/// They never change the display configuration (SetDisplayConfig is only called with SDC_VALIDATE).
/// On machines without a display (some CI runners) they pass without asserting hardware details.
/// </summary>
public class LiveSystemTests(ITestOutputHelper output)
{
    [Fact]
    public void Detects_hardware_and_prints_report()
    {
        Core.Models.DisplayInventory inventory;
        try
        {
            inventory = new WindowsDisplayDetector().Detect();
        }
        catch (DisplayConfigException ex)
        {
            output.WriteLine($"No display stack available on this machine ({ex.Message}); skipping.");
            return;
        }

        output.WriteLine(DiagnosticReport.Build(inventory, "test", RuntimeInformation.OSDescription));

        Assert.NotNull(inventory);
        Assert.Equal(inventory.Displays.Count, inventory.Displays.Select(d => d.Key).Distinct().Count());
        if (inventory.ActiveCount > 0)
        {
            Assert.Single(inventory.Displays, d => d.IsPrimary);
            Assert.All(inventory.Displays.Where(d => d.IsActive), d => Assert.NotNull(d.CurrentMode));
        }
    }

    [Fact]
    public void Current_configuration_backup_round_trips_and_validates()
    {
        DisplayConfigSnapshot snapshot;
        try
        {
            snapshot = DisplayConfigSnapshot.QueryActive();
        }
        catch (DisplayConfigException ex)
        {
            output.WriteLine($"No display stack available on this machine ({ex.Message}); skipping.");
            return;
        }

        var backup = snapshot.ToBackup("test");
        var restored = DisplayConfigSnapshot.FromBackup(backup);
        Assert.Equal(snapshot.Paths.Length, restored.Paths.Length);
        Assert.Equal(snapshot.Modes.Length, restored.Modes.Length);

        if (snapshot.Paths.Length == 0)
        {
            return;
        }

        // Validation only: Windows checks the configuration but nothing is changed.
        int err = DisplayConfigNative.SetDisplayConfig(
            (uint)restored.Paths.Length, restored.Paths, (uint)restored.Modes.Length, restored.Modes,
            SetDisplayConfigFlags.Validate | SetDisplayConfigFlags.UseSuppliedDisplayConfig);
        output.WriteLine($"SDC_VALIDATE of current configuration -> {err}");
        Assert.Equal(DisplayConfigNative.ERROR_SUCCESS, err);
    }
}
