using System.Text.Json.Serialization;
using DisplaySwitcher.Core.Localization;
using DisplaySwitcher.Core.Models;

namespace DisplaySwitcher.Core.Profiles;

/// <summary>A saved display configuration that can be applied with one click or a hotkey.</summary>
public sealed record DisplayProfile
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    public required string Name { get; init; }

    /// <summary>Global hotkey such as "Ctrl+Alt+1". Null for none.</summary>
    public string? Hotkey { get; init; }

    /// <summary>Displays this profile controls. Connected displays not listed here are left untouched.</summary>
    public IReadOnlyList<ProfileDisplay> Displays { get; init; } = [];

    /// <summary>
    /// Special profile that turns on every connected display instead of using a saved list.
    /// Kept for profiles created by older versions and for the "turn everything on" action.
    /// </summary>
    public bool EnableAllConnected { get; init; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.Now;
    public DateTimeOffset UpdatedAt { get; init; } = DateTimeOffset.Now;

    /// <summary>True when the profile has no displays (and is not dynamic). Such a profile cannot be applied.</summary>
    [JsonIgnore]
    public bool IsEmpty => !EnableAllConnected && Displays.Count == 0;
}

/// <summary>What a profile wants for one display.</summary>
public sealed record ProfileDisplay
{
    public required DisplayIdentity Identity { get; init; }

    /// <summary>Display name at capture time, used in messages when the display is missing.</summary>
    public required string Name { get; init; }

    public bool Enabled { get; init; }
    public bool IsPrimary { get; init; }

    /// <summary>
    /// Position, resolution and refresh rate to use. When <see cref="SavedDisplayMode.Timing"/> is null
    /// only resolution and refresh rate are requested and Windows picks the exact signal timing.
    /// Null lets Windows choose everything.
    /// </summary>
    public SavedDisplayMode? Mode { get; init; }
}

public static class ProfileFactory
{
    public const string AllDisplaysName = "All Displays";

    /// <summary>
    /// Ready-to-use profiles for the displays that are connected right now:
    /// <list type="bullet">
    /// <item>"Two monitors": the two main monitors on, TVs off (needs two monitors)</item>
    /// <item>"One monitor": only the main monitor on (needs a second display to be useful)</item>
    /// <item>"TV mode": only the TV on (needs a display that looks like a TV)</item>
    /// </list>
    /// Returns an empty list when nothing useful can be created (for example a single display).
    /// </summary>
    public static IReadOnlyList<DisplayProfile> CreateDefaults(DisplayInventory inventory, Func<string, SavedDisplayMode?> rememberedMode)
    {
        var connected = inventory.Displays.Where(d => d.IsConnected || d.IsActive).ToList();
        var tvs = connected.Where(DisplayRoles.IsLikelyTelevision).ToList();
        var monitors = connected
            .Except(tvs)
            .OrderByDescending(d => d.IsPrimary)
            .ThenByDescending(d => d.IsActive)
            .ThenBy(d => d.CurrentMode?.PositionX ?? int.MaxValue)
            .ToList();

        var profiles = new List<DisplayProfile>();
        void Add(string nameKey, IReadOnlyList<DisplayInfo> on) =>
            profiles.Add(OnlyThese(Loc.T(nameKey), on, connected, rememberedMode) with { Hotkey = $"Ctrl+Alt+{profiles.Count + 1}" });

        if (monitors.Count >= 2)
        {
            // Main monitor first; the second one keeps its position next to it.
            Add("Prof.DefaultTwo", monitors.Take(2).ToList());
        }

        if (monitors.Count >= 1 && connected.Count >= 2)
        {
            Add("Prof.DefaultOne", [monitors[0]]);
        }

        if (tvs.Count >= 1 && connected.Count >= 2)
        {
            Add("Prof.DefaultTv", [tvs[0]]);
        }

        return profiles;
    }

    /// <summary>
    /// A profile where exactly <paramref name="on"/> are turned on (the first one is the main display)
    /// and every other display in <paramref name="all"/> is turned off.
    /// </summary>
    public static DisplayProfile OnlyThese(string name, IReadOnlyList<DisplayInfo> on, IReadOnlyList<DisplayInfo> all, Func<string, SavedDisplayMode?> rememberedMode)
    {
        var onKeys = on.Select(d => d.Key).ToHashSet();
        var displays = all.Select(d =>
        {
            bool enabled = onKeys.Contains(d.Key);
            var mode = d.CurrentMode ?? rememberedMode(d.Key);
            if (enabled && on.Count == 1 && mode is not null)
            {
                mode = mode.WithPosition(0, 0); // a single display is always at the origin
            }

            return new ProfileDisplay
            {
                Identity = d.Identity,
                Name = d.FriendlyName,
                Enabled = enabled,
                IsPrimary = enabled && d.Key == on[0].Key,
                Mode = mode,
            };
        }).ToList();

        return new DisplayProfile { Name = name, Displays = displays };
    }

    /// <summary>Captures the current state of every connected display into a profile.</summary>
    public static DisplayProfile Capture(DisplayProfile target, DisplayInventory inventory, Func<string, SavedDisplayMode?> rememberedMode)
    {
        var displays = inventory.Displays.Select(d => new ProfileDisplay
        {
            Identity = d.Identity,
            Name = d.FriendlyName,
            Enabled = d.IsActive,
            IsPrimary = d.IsPrimary,
            Mode = d.CurrentMode ?? rememberedMode(d.Key),
        }).ToList();

        return target with
        {
            Displays = displays,
            EnableAllConnected = false,
            UpdatedAt = DateTimeOffset.Now,
        };
    }
}
