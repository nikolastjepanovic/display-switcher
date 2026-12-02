using System.Text.RegularExpressions;
using DisplaySwitcher.Core.Identification;
using DisplaySwitcher.Core.Models;

namespace DisplaySwitcher.Core.Profiles;

/// <summary>Heuristics about what kind of device a display is.</summary>
public static partial class DisplayRoles
{
    /// <summary>Screens of 40" and more are almost always TVs.</summary>
    private const double TvDiagonalCm = 101.6;

    /// <summary>
    /// True when the display is most likely a television: its EDID name contains "TV"
    /// (LG, Samsung, Sony, Philips… all do this) or it is at least 40 inches.
    /// </summary>
    public static bool IsLikelyTelevision(DisplayInfo display)
    {
        if (TvWord().IsMatch(display.FriendlyName) || (display.Model is { } model && TvWord().IsMatch(model)))
        {
            return true;
        }

        return display.PhysicalSizeCm is { } s && Math.Sqrt((s.WidthCm * s.WidthCm) + (s.HeightCm * s.HeightCm)) >= TvDiagonalCm;
    }

    [GeneratedRegex(@"(^|[^A-Za-z])TV([^A-Za-z]|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TvWord();
}

/// <summary>Compares a profile with the displays as they are right now.</summary>
public static class ProfileState
{
    /// <summary>
    /// True when applying the profile would not change which displays are on, which one is the
    /// main display, or (when the profile asks for one) the resolution and refresh rate.
    /// Positions are not compared: Windows may shift a layout by a few pixels.
    /// With <paramref name="compareModes"/> false only which displays are on and which one is
    /// the main display are compared.
    /// </summary>
    public static bool MatchesCurrent(DisplayProfile profile, DisplayInventory inventory, bool compareModes = true)
    {
        if (profile.EnableAllConnected)
        {
            return inventory.Displays.Count > 0 && inventory.Displays.All(d => d.IsActive || !d.IsConnected);
        }

        if (profile.Displays.Count == 0)
        {
            return false;
        }

        var matches = DisplayMatcher.MatchAll(profile.Displays.Select(p => p.Identity).ToList(), inventory.Displays);
        bool anyMatched = false;
        for (int i = 0; i < profile.Displays.Count; i++)
        {
            var wanted = profile.Displays[i];
            if (matches[i].Outcome != MatchOutcome.Matched)
            {
                if (wanted.Enabled)
                {
                    return false; // a display the profile wants on is missing
                }

                continue;
            }

            anyMatched = true;
            var live = matches[i].Display!;
            if (wanted.Enabled != live.IsActive)
            {
                return false;
            }

            if (wanted.Enabled && wanted.IsPrimary && !live.IsPrimary)
            {
                return false;
            }

            if (compareModes && wanted.Enabled && !SameResolution(wanted.Mode, live.CurrentMode))
            {
                return false;
            }
        }

        return anyMatched;
    }

    /// <summary>The first profile that matches the current layout, or null.</summary>
    public static DisplayProfile? FindMatching(IEnumerable<DisplayProfile> profiles, DisplayInventory inventory) =>
        profiles.FirstOrDefault(p => MatchesCurrent(p, inventory));

    /// <summary>True when the wanted mode (if any) has the live resolution and refresh rate (±1 Hz).</summary>
    public static bool SameResolution(SavedDisplayMode? wanted, SavedDisplayMode? live)
    {
        if (wanted is null || wanted.Width <= 0 || live is null)
        {
            return true;
        }

        if (wanted.Width != live.Width || wanted.Height != live.Height)
        {
            return false;
        }

        return wanted.RefreshRateHz <= 0 || live.RefreshRateHz <= 0 || Math.Abs(wanted.RefreshRateHz - live.RefreshRateHz) < 1.0;
    }
}
