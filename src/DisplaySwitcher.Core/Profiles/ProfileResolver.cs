using DisplaySwitcher.Core.Identification;
using DisplaySwitcher.Core.Models;
using DisplaySwitcher.Core.Switching;

namespace DisplaySwitcher.Core.Profiles;

/// <summary>Result of matching a profile against the displays that are connected right now.</summary>
public sealed record ResolvedProfile
{
    public required DisplayProfile Profile { get; init; }
    public required IReadOnlyList<DisplayRequest> Requests { get; init; }
    public IReadOnlyList<ProfileDisplay> Missing { get; init; } = [];
    public IReadOnlyList<ProfileDisplay> Ambiguous { get; init; } = [];

    public bool IsComplete => Missing.Count == 0 && Ambiguous.Count == 0;

    /// <summary>True if the result would leave at least one display on.</summary>
    public bool LeavesADisplayOn(DisplayInventory inventory)
    {
        var requested = Requests.ToDictionary(r => r.Display.Key);
        return inventory.Displays.Any(d => requested.TryGetValue(d.Key, out var r) ? r.Enabled : d.IsActive);
    }
}

public static class ProfileResolver
{
    /// <summary>
    /// Matches the profile's displays with live displays. Never guesses: a display that
    /// cannot be found or is ambiguous is reported back instead of being applied blindly.
    /// </summary>
    public static ResolvedProfile Resolve(DisplayProfile profile, DisplayInventory inventory, Func<string, SavedDisplayMode?> rememberedMode)
    {
        if (profile.EnableAllConnected)
        {
            var current = inventory.Primary;
            var all = inventory.Displays.Where(d => d.IsConnected || d.IsActive).Select(d => new DisplayRequest
            {
                Display = d,
                Enabled = true,
                IsPrimary = current is not null ? d.Key == current.Key : d == inventory.Displays[0],
                Mode = d.CurrentMode ?? rememberedMode(d.Key),
            }).ToList();
            return new ResolvedProfile { Profile = profile, Requests = all };
        }

        var matches = DisplayMatcher.MatchAll(profile.Displays.Select(p => p.Identity).ToList(), inventory.Displays);
        var requests = new List<DisplayRequest>();
        var missing = new List<ProfileDisplay>();
        var ambiguous = new List<ProfileDisplay>();

        for (int i = 0; i < profile.Displays.Count; i++)
        {
            var wanted = profile.Displays[i];
            var match = matches[i];
            switch (match.Outcome)
            {
                case MatchOutcome.Matched:
                    requests.Add(new DisplayRequest
                    {
                        Display = match.Display!,
                        Enabled = wanted.Enabled,
                        IsPrimary = wanted.Enabled && wanted.IsPrimary,
                        Mode = wanted.Mode ?? rememberedMode(match.Display!.Key),
                    });
                    break;
                case MatchOutcome.Ambiguous:
                    ambiguous.Add(wanted);
                    break;
                default:
                    // A display the profile wants off that is not connected (unplugged, or
                    // turned off with its power button) is already where the profile wants it.
                    if (wanted.Enabled)
                    {
                        missing.Add(wanted);
                    }

                    break;
            }
        }

        return new ResolvedProfile { Profile = profile, Requests = requests, Missing = missing, Ambiguous = ambiguous };
    }

    /// <summary>Points one entry of a profile at a different live display (manual remap).</summary>
    public static DisplayProfile Remap(DisplayProfile profile, ProfileDisplay entry, DisplayInfo newDisplay)
    {
        var list = profile.Displays.ToList();
        int index = list.IndexOf(entry);
        if (index < 0)
        {
            return profile;
        }

        list[index] = entry with { Identity = newDisplay.Identity, Name = newDisplay.FriendlyName };
        return profile with { Displays = list, UpdatedAt = DateTimeOffset.Now };
    }
}
