using DisplaySwitcher.Core.Hotkeys;
using DisplaySwitcher.Core.Layout;
using DisplaySwitcher.Core.Models;
using DisplaySwitcher.Core.Profiles;
using DisplaySwitcher.Infrastructure;

namespace DisplaySwitcher.Core.Tests;

public class LayoutMathTests
{
    [Fact]
    public void Translates_so_new_primary_is_at_origin()
    {
        DisplayRect[] rects = [new(0, 0, 2560, 1440), new(2560, 0, 3840, 2160)];
        var result = LayoutMath.TranslateToPrimary(rects, 1);
        Assert.Equal(new DisplayRect(-2560, 0, 2560, 1440), result[0]);
        Assert.Equal(new DisplayRect(0, 0, 3840, 2160), result[1]);
    }

    [Fact]
    public void Closes_gap_when_middle_display_is_removed()
    {
        // Left (primary) | [removed middle] | right
        DisplayRect[] rects = [new(0, 0, 2560, 1440), new(5120, 0, 3840, 2160)];
        var result = LayoutMath.CloseHorizontalGaps(rects);
        Assert.Equal(2560, result[1].X);
        Assert.Equal(0, result[0].X);
    }

    [Fact]
    public void Closes_gap_on_the_left_side()
    {
        DisplayRect[] rects = [new(0, 0, 1920, 1080), new(-3840, 0, 1920, 1080)];
        var result = LayoutMath.CloseHorizontalGaps(rects);
        Assert.Equal(-1920, result[1].X);
    }

    [Fact]
    public void Adjacent_layout_is_unchanged()
    {
        DisplayRect[] rects = [new(0, 0, 2560, 1440), new(2560, 0, 2560, 1440), new(-1920, 200, 1920, 1080)];
        Assert.Equal(rects, LayoutMath.CloseHorizontalGaps(rects));
    }

    [Fact]
    public void New_primary_is_closest_to_old_origin()
    {
        DisplayRect[] rects = [new(5120, 0, 3840, 2160), new(2560, 0, 2560, 1440)];
        Assert.Equal(1, LayoutMath.ChooseNewPrimary(rects));
    }

    [Fact]
    public void Resolves_overlaps_by_moving_to_the_right_edge()
    {
        DisplayRect[] rects = [new(0, 0, 2560, 1440), new(1000, 0, 1920, 1080)];
        var result = LayoutMath.ResolveOverlaps(rects);
        Assert.False(LayoutMath.HasOverlaps(result));
        Assert.Equal(2560, result[1].X);
    }
}

public class HotkeyGestureTests
{
    [Theory]
    [InlineData("Ctrl+Alt+1", "Ctrl+Alt+1")]
    [InlineData("alt + ctrl + t", "Ctrl+Alt+T")]
    [InlineData("Ctrl+Shift+F5", "Ctrl+Shift+F5")]
    [InlineData("Win+Alt+D2", "Alt+Win+2")]
    public void Parses_and_normalizes(string input, string expected) => Assert.Equal(expected, HotkeyGesture.Normalize(input));

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("Shift+1")]
    [InlineData("Ctrl+Ctrl+1")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Hyper+1")]
    public void Rejects_invalid(string input) => Assert.Null(HotkeyGesture.Normalize(input));

    [Fact]
    public void Finds_duplicates_regardless_of_order_and_case()
    {
        var dups = HotkeyGesture.FindDuplicates(["Ctrl+Alt+1", "alt+ctrl+1", "Ctrl+Alt+2", null]);
        Assert.Equal(["Ctrl+Alt+1"], dups);
    }
}

public class ProfileTests
{
    private static SavedDisplayMode? NoMemory(string _) => null;

    [Fact]
    public void Defaults_are_two_monitors_one_monitor_and_tv_with_unique_hotkeys()
    {
        var inv = TestData.DualMonitorPlusTv(tvActive: false);
        var defaults = ProfileFactory.CreateDefaults(inv, NoMemory);

        Assert.Equal(3, defaults.Count);
        Assert.Empty(HotkeyGesture.FindDuplicates(defaults.Select(p => p.Hotkey)));
        Assert.All(defaults, p => Assert.False(p.IsEmpty));

        bool[] On(DisplayProfile p) => p.Displays.Select(d => d.Enabled).ToArray();
        Assert.Equal([true, true, false], On(defaults[0]));   // two monitors, TV off
        Assert.Equal([true, false, false], On(defaults[1]));  // only the main monitor
        Assert.Equal([false, false, true], On(defaults[2]));  // only the TV
        Assert.True(defaults[0].Displays[0].IsPrimary);
        Assert.True(defaults[2].Displays[2].IsPrimary);
    }

    [Fact]
    public void Tv_mode_puts_the_tv_at_the_origin()
    {
        var tvMode = ProfileFactory.CreateDefaults(TestData.DualMonitorPlusTv(tvActive: true), NoMemory)[2];
        var tv = tvMode.Displays.Single(d => d.Enabled);
        Assert.Equal("Samsung TV", tv.Name);
        Assert.Equal((0, 0), (tv.Mode!.PositionX, tv.Mode.PositionY));
    }

    [Fact]
    public void No_defaults_for_a_single_display()
    {
        var single = TestData.DualMonitorPlusTv();
        var inv = single with { Displays = [single.Displays[0]] };
        Assert.Empty(ProfileFactory.CreateDefaults(inv, NoMemory));
    }

    [Fact]
    public void Tv_is_recognised_by_name_or_size()
    {
        var inv = TestData.DualMonitorPlusTv();
        Assert.True(DisplayRoles.IsLikelyTelevision(inv.Displays[2]));
        Assert.False(DisplayRoles.IsLikelyTelevision(inv.Displays[0]));
        Assert.True(DisplayRoles.IsLikelyTelevision(inv.Displays[0] with { FriendlyName = "Monitor", PhysicalSizeCm = (121, 68) }));
        Assert.False(DisplayRoles.IsLikelyTelevision(inv.Displays[0] with { FriendlyName = "ACTIVE MONITOR" }));
    }

    [Fact]
    public void Matching_profile_is_detected_from_the_live_layout()
    {
        var withoutTv = TestData.DualMonitorPlusTv(tvActive: false);
        var defaults = ProfileFactory.CreateDefaults(withoutTv, NoMemory);

        Assert.Same(defaults[0], ProfileState.FindMatching(defaults, withoutTv));
        Assert.Null(ProfileState.FindMatching(defaults, TestData.DualMonitorPlusTv(tvActive: true)));
        Assert.False(ProfileState.MatchesCurrent(defaults[2], withoutTv));
    }

    [Fact]
    public void Different_resolution_means_the_profile_is_not_active()
    {
        var inv = TestData.DualMonitorPlusTv(tvActive: false);
        var p = ProfileFactory.Capture(new DisplayProfile { Name = "x" }, inv, NoMemory);
        var changed = p with
        {
            Displays = [p.Displays[0] with { Mode = p.Displays[0].Mode! with { Width = 1920, Height = 1080 } }, .. p.Displays.Skip(1)],
        };
        Assert.True(ProfileState.MatchesCurrent(p, inv));
        Assert.False(ProfileState.MatchesCurrent(changed, inv));
    }

    [Fact]
    public void Capture_records_state_and_modes()
    {
        var inv = TestData.DualMonitorPlusTv(tvActive: false);
        var p = ProfileFactory.Capture(new DisplayProfile { Name = "Dual Monitor" }, inv, NoMemory);
        Assert.Equal(3, p.Displays.Count);
        Assert.Equal([true, true, false], p.Displays.Select(d => d.Enabled));
        Assert.True(p.Displays[0].IsPrimary);
        Assert.Equal(144, p.Displays[0].Mode!.RefreshRateHz);
    }

    [Fact]
    public void Resolve_maps_profile_to_live_displays()
    {
        var captured = ProfileFactory.Capture(new DisplayProfile { Name = "Dual" }, TestData.DualMonitorPlusTv(tvActive: false), NoMemory);
        var resolved = ProfileResolver.Resolve(captured, TestData.DualMonitorPlusTv(tvActive: true), NoMemory);
        Assert.True(resolved.IsComplete);
        Assert.False(resolved.Requests.Single(r => r.Display.FriendlyName == "Samsung TV").Enabled);
    }

    [Fact]
    public void Missing_display_is_reported_not_guessed()
    {
        var inv = TestData.DualMonitorPlusTv();
        var profile = new DisplayProfile
        {
            Name = "Office",
            Displays = [new ProfileDisplay { Identity = TestData.Identity("DEL", 0x4321, serialText: "X"), Name = "Dell", Enabled = true }],
        };
        var resolved = ProfileResolver.Resolve(profile, inv, NoMemory);
        Assert.False(resolved.IsComplete);
        Assert.Single(resolved.Missing);
        Assert.Empty(resolved.Requests);
    }

    [Fact]
    public void Unplugged_display_that_should_be_off_is_not_missing()
    {
        // "One monitor" while the left monitor is switched off with its power button
        // (Windows reports it as unplugged): the profile can still be applied.
        var all = TestData.DualMonitorPlusTv(tvActive: false);
        var oneMonitor = ProfileFactory.CreateDefaults(all, NoMemory)[1];
        var withoutRight = all with { Displays = [all.Displays[0], all.Displays[2]] };

        var resolved = ProfileResolver.Resolve(oneMonitor, withoutRight, NoMemory);
        Assert.True(resolved.IsComplete);
        Assert.Equal(2, resolved.Requests.Count);
        Assert.True(resolved.LeavesADisplayOn(withoutRight));
    }

    [Fact]
    public void Profile_that_turns_everything_off_is_detected()
    {
        var inv = TestData.DualMonitorPlusTv();
        var profile = new DisplayProfile
        {
            Name = "Off",
            Displays = inv.Displays.Select(d => new ProfileDisplay { Identity = d.Identity, Name = d.FriendlyName, Enabled = false }).ToList(),
        };
        Assert.False(ProfileResolver.Resolve(profile, inv, NoMemory).LeavesADisplayOn(inv));
    }

    [Fact]
    public void All_displays_profile_enables_everything_and_keeps_primary()
    {
        var inv = TestData.DualMonitorPlusTv(tvActive: false);
        var resolved = ProfileResolver.Resolve(new DisplayProfile { Name = "All", EnableAllConnected = true }, inv, NoMemory);
        Assert.All(resolved.Requests, r => Assert.True(r.Enabled));
        Assert.Single(resolved.Requests, r => r.IsPrimary);
    }

    [Fact]
    public void Remap_points_entry_at_new_display_and_keeps_settings()
    {
        var inv = TestData.DualMonitorPlusTv();
        var entry = new ProfileDisplay { Identity = TestData.Identity("DEL", 1), Name = "Old", Enabled = true, IsPrimary = true };
        var profile = new DisplayProfile { Name = "P", Displays = [entry] };
        var remapped = ProfileResolver.Remap(profile, entry, inv.Displays[2]);
        Assert.Equal("Samsung TV", remapped.Displays[0].Name);
        Assert.True(remapped.Displays[0].IsPrimary);
        Assert.True(ProfileResolver.Resolve(remapped, inv, NoMemory).IsComplete);
    }

    [Fact]
    public void Profiles_round_trip_through_json()
    {
        string dir = Path.Combine(Path.GetTempPath(), "ds-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var paths = new AppPaths(dir, Path.Combine(dir, "logs"), isPortable: true);
            var store = new ProfileStore(paths);
            var captured = ProfileFactory.Capture(new DisplayProfile { Name = "Dual", Hotkey = "Ctrl+Alt+1" }, TestData.DualMonitorPlusTv(), NoMemory);
            store.Save([captured]);
            var loaded = store.Load()!.Single();
            Assert.Equal(captured.Name, loaded.Name);
            Assert.Equal(captured.Displays.Select(d => d.Identity), loaded.Displays.Select(d => d.Identity));
            Assert.Equal(captured.Displays[0].Mode, loaded.Displays[0].Mode);

            string export = Path.Combine(dir, "export.json");
            ProfileStore.Export(export, [captured]);
            var imported = ProfileStore.Import(export).Single();
            Assert.NotEqual(captured.Id, imported.Id);
            Assert.Null(imported.Hotkey);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Corrupt_profile_file_is_treated_as_first_start_and_kept_as_a_copy()
    {
        string dir = Path.Combine(Path.GetTempPath(), "ds-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var paths = new AppPaths(dir, Path.Combine(dir, "logs"), isPortable: true);
            paths.EnsureCreated();
            File.WriteAllText(paths.ProfilesFile, "{ not json");
            var loaded = new ProfileStore(paths).Load();
            Assert.Null(loaded); // defaults are recreated from the connected hardware
            Assert.True(File.Exists(paths.ProfilesFile + ".corrupt"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
