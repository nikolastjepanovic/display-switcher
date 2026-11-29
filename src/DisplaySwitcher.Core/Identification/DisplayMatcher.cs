using DisplaySwitcher.Core.Models;

namespace DisplaySwitcher.Core.Identification;

public enum MatchOutcome
{
    Matched,
    Missing,
    Ambiguous,
}

public sealed record DisplayMatch(MatchOutcome Outcome, DisplayInfo? Display, int Score);

/// <summary>
/// Finds the live display that corresponds to a saved <see cref="DisplayIdentity"/>.
/// Uses a weighted score instead of a single key so that profiles keep working when one
/// identifier changes (for example the monitor moved to another port, or a driver update
/// changed target IDs).
/// </summary>
public static class DisplayMatcher
{
    /// <summary>Minimum score that counts as a match.</summary>
    public const int Threshold = 40;

    public static int Score(DisplayIdentity saved, DisplayIdentity live)
    {
        int score = 0;
        bool sameModel = saved.HasEdidIds && live.HasEdidIds
            && string.Equals(saved.EdidManufacturerId, live.EdidManufacturerId, StringComparison.OrdinalIgnoreCase)
            && saved.EdidProductCode == live.EdidProductCode;

        if (saved.HasEdidIds && live.HasEdidIds && !sameModel)
        {
            // A different monitor model can never be the same display.
            return 0;
        }

        if (sameModel)
        {
            score += 40;
            if (saved.HasSerial && live.HasSerial)
            {
                bool serialEqual = SerialsEqual(saved, live);
                if (!serialEqual)
                {
                    // Same model, different serial: definitely another unit.
                    return 0;
                }

                score += 100;
            }
        }

        string? savedInstance = DisplayKey.MonitorInstanceFromPath(saved.MonitorDevicePath);
        string? liveInstance = DisplayKey.MonitorInstanceFromPath(live.MonitorDevicePath);
        if (savedInstance is not null && savedInstance == liveInstance)
        {
            score += 50;
        }

        if (saved.AdapterDevicePath is not null
            && string.Equals(saved.AdapterDevicePath, live.AdapterDevicePath, StringComparison.OrdinalIgnoreCase))
        {
            score += 10;
            if (saved.TargetId == live.TargetId)
            {
                score += 20;
            }
        }

        if (saved.Connection == live.Connection && saved.Connection != ConnectionType.Unknown)
        {
            score += 5;
        }

        return score;
    }

    /// <summary>
    /// Matches every saved identity against the live displays. Each live display is used
    /// at most once, best scores are assigned first.
    /// </summary>
    public static IReadOnlyList<DisplayMatch> MatchAll(IReadOnlyList<DisplayIdentity> saved, IReadOnlyList<DisplayInfo> live)
    {
        var results = new DisplayMatch[saved.Count];
        var candidates = new List<(int SavedIndex, DisplayInfo Display, int Score)>();
        for (int i = 0; i < saved.Count; i++)
        {
            foreach (var d in live)
            {
                int s = Score(saved[i], d.Identity);
                if (s >= Threshold)
                {
                    candidates.Add((i, d, s));
                }
            }
        }

        var usedDisplays = new HashSet<string>();
        foreach (var group in candidates.OrderByDescending(c => c.Score).GroupBy(c => c.SavedIndex).OrderByDescending(g => g.Max(c => c.Score)))
        {
            var options = group.Where(c => !usedDisplays.Contains(c.Display.Key)).OrderByDescending(c => c.Score).ToList();
            if (options.Count == 0)
            {
                continue;
            }

            if (options.Count > 1 && options[0].Score == options[1].Score)
            {
                results[group.Key] = new DisplayMatch(MatchOutcome.Ambiguous, null, options[0].Score);
                continue;
            }

            usedDisplays.Add(options[0].Display.Key);
            results[group.Key] = new DisplayMatch(MatchOutcome.Matched, options[0].Display, options[0].Score);
        }

        for (int i = 0; i < results.Length; i++)
        {
            results[i] ??= new DisplayMatch(MatchOutcome.Missing, null, 0);
        }

        return results;
    }

    private static bool SerialsEqual(DisplayIdentity a, DisplayIdentity b)
    {
        if (!string.IsNullOrWhiteSpace(a.EdidSerialString) && !string.IsNullOrWhiteSpace(b.EdidSerialString))
        {
            return string.Equals(a.EdidSerialString.Trim(), b.EdidSerialString.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        return a.EdidSerialNumber == b.EdidSerialNumber;
    }
}
