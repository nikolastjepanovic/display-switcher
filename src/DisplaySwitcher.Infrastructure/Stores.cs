using DisplaySwitcher.Core.Localization;
using DisplaySwitcher.Core.Models;
using DisplaySwitcher.Core.Profiles;
using DisplaySwitcher.Core.Settings;
using DisplaySwitcher.Core.Switching;

namespace DisplaySwitcher.Infrastructure;

/// <summary>File format for profiles.json and for profile import/export.</summary>
public sealed record ProfileDocument
{
    public int SchemaVersion { get; init; } = 1;
    public string App { get; init; } = "Display Switcher";
    public IReadOnlyList<DisplayProfile> Profiles { get; init; } = [];
}

public sealed class ProfileStore(AppPaths paths, Action<string>? log = null)
{
    /// <summary>
    /// Saved profiles, or null on first start (no profiles file yet). Default profiles depend
    /// on the connected hardware, so they are created by the caller after the first detection.
    /// </summary>
    public IReadOnlyList<DisplayProfile>? Load()
    {
        var doc = JsonFile.ReadOrDefault<ProfileDocument?>(paths.ProfilesFile, () => null, log);

        // Profiles without displays were placeholders in early builds; they cannot be applied.
        return doc?.Profiles.Where(p => !p.IsEmpty).ToList();
    }

    public void Save(IReadOnlyList<DisplayProfile> profiles) =>
        JsonFile.Write(paths.ProfilesFile, new ProfileDocument { Profiles = profiles });

    public static void Export(string file, IReadOnlyList<DisplayProfile> profiles) =>
        JsonFile.Write(file, new ProfileDocument { Profiles = profiles });

    /// <summary>Imports profiles; every imported profile gets a new ID so nothing is overwritten.</summary>
    public static IReadOnlyList<DisplayProfile> Import(string file)
    {
        var doc = JsonFile.Read<ProfileDocument>(file) ?? throw new InvalidDataException(Loc.T("Prof.ImportEmpty"));
        if (doc.SchemaVersion > 1)
        {
            throw new InvalidDataException(Loc.T("Prof.ImportNewer"));
        }

        return doc.Profiles.Select(p => p with { Id = Guid.NewGuid().ToString("N"), Hotkey = null }).ToList();
    }
}

public sealed class SettingsStore(AppPaths paths, Action<string>? log = null)
{
    public AppSettings Load() => JsonFile.ReadOrDefault(paths.SettingsFile, () => new AppSettings(), log);

    public void Save(AppSettings settings) => JsonFile.Write(paths.SettingsFile, settings);
}

/// <summary>One remembered display: the last mode it was used with.</summary>
public sealed record RememberedDisplay
{
    public required string Name { get; init; }
    public required SavedDisplayMode Mode { get; init; }
    public DateTimeOffset LastSeen { get; init; } = DateTimeOffset.Now;
}

/// <summary>
/// Remembers the last active mode (position, resolution, exact refresh timing) of every
/// display, so that turning a display back on restores it instead of a default mode.
/// </summary>
public sealed class DisplayMemoryStore
{
    private readonly AppPaths _paths;
    private readonly Action<string>? _log;
    private readonly Dictionary<string, RememberedDisplay> _items;
    private readonly object _gate = new();

    public DisplayMemoryStore(AppPaths paths, Action<string>? log = null)
    {
        _paths = paths;
        _log = log;
        _items = JsonFile.ReadOrDefault(paths.DisplayMemoryFile, () => new Dictionary<string, RememberedDisplay>(), log);
    }

    public SavedDisplayMode? Get(string key)
    {
        lock (_gate)
        {
            return _items.TryGetValue(key, out var item) ? item.Mode : null;
        }
    }

    /// <summary>Records the current mode of every active display. Saves only when something changed.</summary>
    public void Update(DisplayInventory inventory)
    {
        bool changed = false;
        lock (_gate)
        {
            foreach (var d in inventory.Displays)
            {
                if (d.CurrentMode is null)
                {
                    continue;
                }

                if (!_items.TryGetValue(d.Key, out var old) || old.Mode != d.CurrentMode || old.Name != d.FriendlyName)
                {
                    _items[d.Key] = new RememberedDisplay { Name = d.FriendlyName, Mode = d.CurrentMode };
                    changed = true;
                }
            }

            if (changed)
            {
                try
                {
                    JsonFile.Write(_paths.DisplayMemoryFile, _items);
                }
                catch (IOException ex)
                {
                    _log?.Invoke($"Could not save display memory: {ex.Message}");
                }
            }
        }
    }
}

/// <summary>Keeps the last configuration that the user confirmed as working.</summary>
public sealed class LastKnownGoodStore(AppPaths paths, Action<string>? log = null)
{
    public ConfigurationBackup? Load() => JsonFile.ReadOrDefault<ConfigurationBackup?>(paths.LastKnownGoodFile, () => null, log);

    public void Save(ConfigurationBackup backup)
    {
        try
        {
            JsonFile.Write(paths.LastKnownGoodFile, backup);
        }
        catch (IOException ex)
        {
            log?.Invoke($"Could not save last known good configuration: {ex.Message}");
        }
    }
}
