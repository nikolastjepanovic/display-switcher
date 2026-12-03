using DisplaySwitcher.Core.Localization;
using DisplaySwitcher.Core.Models;
using DisplaySwitcher.Core.Profiles;
using DisplaySwitcher.Core.Settings;
using DisplaySwitcher.Core.Switching;
using DisplaySwitcher.Infrastructure;

namespace DisplaySwitcher.App.Services;

/// <summary>Asks the user to keep or revert a change. Returns true to keep.</summary>
public delegate Task<bool> ConfirmChangeHandler(string description, int timeoutSeconds);

/// <summary>
/// Application-level orchestration: detection in the background, switching operations
/// (serialised, off the UI thread), profile storage, confirmation and rollback.
/// UI layers (window, tray, hotkeys, command line) all go through this class.
/// It has no WPF dependencies: problems are reported through <see cref="SwitchCompleted"/>.
/// </summary>
public sealed class DisplayController : IDisposable
{
    private readonly IDisplayDetector _detector;
    private readonly IDisplaySwitcher _switcher;
    private readonly ProfileStore _profileStore;
    private readonly SettingsStore _settingsStore;
    private readonly DisplayMemoryStore _memory;
    private readonly LastKnownGoodStore _lastKnownGood;
    private readonly FileLogger _log;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private List<DisplayProfile> _profiles;

    /// <summary>True on first start: default profiles are created after the first detection.</summary>
    private bool _needsDefaultProfiles;

    /// <summary>
    /// The profile whose layout is on screen because this app applied it, and which is put back
    /// when Windows changes the layout after a display is plugged in or out. Null when the layout
    /// was changed some other way (a single display toggled, an unsaved layout, Windows Settings).
    /// </summary>
    private string? _keptProfileId;
    private bool _keptProfileInitialized;
    private bool _keepingProfile;
    private DateTime _lastKeepAttemptUtc = DateTime.MinValue;

    /// <summary>Connected displays at the last detection, and when that set last changed.</summary>
    private HashSet<string>? _connectedKeys;
    private DateTime _lastHotplugUtc = DateTime.MinValue;

    /// <summary>Windows needs a moment to finish its own switch after a display appears or disappears.</summary>
    private const int MinConfirmSecondsAfterTurningOn = 30;
    private static readonly TimeSpan HotplugSettleDelay = TimeSpan.FromSeconds(1.5);

    /// <summary>A layout change this soon after a display appeared or disappeared was made by Windows because of it.</summary>
    private static readonly TimeSpan HotplugWindow = TimeSpan.FromSeconds(20);

    /// <summary>Never put a profile back more often than this, so two layouts can never fight in a loop.</summary>
    private static readonly TimeSpan MinKeepInterval = TimeSpan.FromSeconds(10);

    public DisplayController(
        IDisplayDetector detector,
        IDisplaySwitcher switcher,
        ProfileStore profileStore,
        SettingsStore settingsStore,
        DisplayMemoryStore memory,
        LastKnownGoodStore lastKnownGood,
        FileLogger log,
        AppPaths paths)
    {
        _detector = detector;
        _switcher = switcher;
        _profileStore = profileStore;
        _settingsStore = settingsStore;
        _memory = memory;
        _lastKnownGood = lastKnownGood;
        _log = log;
        Paths = paths;
        Settings = settingsStore.Load();
        var saved = profileStore.Load();
        _profiles = saved?.ToList() ?? [];
        _needsDefaultProfiles = saved is null;
        _log.Verbose = Settings.VerboseLogging;
    }

    public AppPaths Paths { get; }
    public FileLogger Log => _log;
    public DisplayInventory Inventory { get; private set; } = DisplayInventory.Empty;
    public AppSettings Settings { get; private set; }
    public IReadOnlyList<DisplayProfile> Profiles => _profiles;
    public bool IsBusy { get; private set; }

    /// <summary>The saved profile that matches the current layout, or null when the layout is not saved.</summary>
    public DisplayProfile? ActiveProfile => ProfileState.FindMatching(_profiles, Inventory);

    /// <summary>Set by the UI. When null, risky changes are applied without asking.</summary>
    public ConfirmChangeHandler? ConfirmChange { get; set; }

    public event EventHandler? InventoryChanged;
    public event EventHandler? ProfilesChanged;
    public event EventHandler? SettingsChanged;
    public event EventHandler<bool>? BusyChanged;

    /// <summary>Raised after every switching operation with the final result.</summary>
    public event EventHandler<SwitchResult>? SwitchCompleted;

    // ---------------------------------------------------------------- detection

    public async Task RefreshAsync()
    {
        try
        {
            DisplayInventory inventory;
            try
            {
                inventory = await Task.Run(_detector.Detect);
            }
            catch (Exception first)
            {
                // Windows can refuse to report the displays for a moment while it is still
                // switching them (also after a change made in Windows Settings). Read once more.
                _log.Debug($"Display detection failed, trying again: {first.Message}");
                await Task.Delay(1500);
                inventory = await Task.Run(_detector.Detect);
            }

            SetInventory(inventory);
            CreateDefaultProfilesIfNeeded();
            InitializeKeptProfile();
            _log.Debug($"Detected {inventory.Gpus.Count} GPU(s), {inventory.Displays.Count} display(s), {inventory.ActiveCount} active.");
            foreach (var w in inventory.Warnings)
            {
                _log.Warn(w);
            }
        }
        catch (Exception ex)
        {
            _log.Error("Display detection failed", ex);
        }

        InventoryChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// On start, keep the last applied profile only if it is what is on screen right now.
    /// </summary>
    private void InitializeKeptProfile()
    {
        if (_keptProfileInitialized || Inventory.Displays.Count == 0)
        {
            return;
        }

        _keptProfileInitialized = true;
        var last = _profiles.FirstOrDefault(p => p.Id == Settings.LastAppliedProfileId);
        _keptProfileId = last is not null && ProfileState.MatchesCurrent(last, Inventory, compareModes: false) ? last.Id : null;
        if (last is not null)
        {
            _log.Info(_keptProfileId is null
                ? $"Last applied profile {last.Name} is not on screen; no profile is kept."
                : $"Profile {last.Name} is on screen and is kept when displays are plugged in or out.");
        }
    }

    private void SetInventory(DisplayInventory inventory)
    {
        Inventory = inventory;
        _memory.Update(inventory);

        var connected = inventory.Displays.Where(d => d.IsConnected).Select(d => d.Key).ToHashSet();
        if (_connectedKeys is not null && !_connectedKeys.SetEquals(connected))
        {
            _lastHotplugUtc = DateTime.UtcNow;
            _log.Info($"Display connected/disconnected: {_connectedKeys.Count} -> {connected.Count} connected.");
        }

        _connectedKeys = connected;
    }

    /// <summary>
    /// Handles a (debounced) display change that this app did not make.
    /// <para>
    /// When a display is unplugged or plugged in (most monitors also report "unplugged" when they
    /// are turned off with their power button), Windows applies the layout it last saved for the
    /// new set of displays. That can turn the main display off or turn other displays back on.
    /// When that happens, the profile the user applied is put back, as long as every display it
    /// wants on is still connected.
    /// </para>
    /// A layout change without a display appearing or disappearing shortly before was made by the
    /// user some other way (for example in Windows Settings), and that choice is respected.
    /// </summary>
    public async Task OnDisplaysChangedAsync()
    {
        await RefreshAsync();
        if (IsBusy || _keepingProfile)
        {
            return;
        }

        var profile = _profiles.FirstOrDefault(p => p.Id == _keptProfileId);
        if (profile is null || ProfileState.MatchesCurrent(profile, Inventory))
        {
            return;
        }

        if (DateTime.UtcNow - _lastHotplugUtc > HotplugWindow)
        {
            // Changed some other way. A different resolution or refresh rate (for example set in
            // Windows Settings) is simply left alone; different displays on means the user chose
            // another layout, so the profile is no longer kept.
            if (!ProfileState.MatchesCurrent(profile, Inventory, compareModes: false))
            {
                _log.Info($"Layout changed outside the app; profile {profile.Name} is no longer kept.");
                _keptProfileId = null;
            }

            return;
        }

        if (!Settings.KeepProfileOnDisplayChange)
        {
            return;
        }

        _keepingProfile = true;
        try
        {
            // Windows may still be switching: wait for it to finish, then look again.
            await Task.Delay(HotplugSettleDelay);
            await RefreshAsync();
            if (IsBusy || _keptProfileId != profile.Id || ProfileState.MatchesCurrent(profile, Inventory))
            {
                return;
            }

            var resolved = ProfileResolver.Resolve(profile, Inventory, _memory.Get);
            bool wantedAreThere = resolved.IsComplete && resolved.Requests.All(r => !r.Enabled || r.Display.IsConnected || r.Display.IsActive);
            if (!wantedAreThere || !resolved.LeavesADisplayOn(Inventory))
            {
                // A display the profile turns on is gone; the layout Windows chose is the best there is.
                _log.Info($"Profile {profile.Name} was not put back: a display it turns on is not connected.");
                return;
            }

            if (DateTime.UtcNow - _lastKeepAttemptUtc < MinKeepInterval)
            {
                _log.Warn($"Profile {profile.Name} was not put back again so soon; the layout keeps changing.");
                return;
            }

            _lastKeepAttemptUtc = DateTime.UtcNow;
            var result = await RunSwitchAsync($"Keep profile {profile.Name}", _ => _switcher.Apply(resolved.Requests, Loc.F("Ctl.ProfileKept", profile.Name)), risky: false, refreshFirst: false);
            if (result.Success)
            {
                _keptProfileId = profile.Id;
                foreach (var w in result.Warnings)
                {
                    _log.Info($"Profile {profile.Name} put back with a note: {w}");
                }
            }
        }
        finally
        {
            _keepingProfile = false;
        }
    }

    // ---------------------------------------------------------------- switching

    public Task<SwitchResult> SetDisplayEnabledAsync(string displayKey, bool enabled) =>
        RunSwitchAsync($"{(enabled ? "Turn on" : "Turn off")} display", inventory =>
        {
            var display = inventory.Find(displayKey);
            if (display is null)
            {
                return SwitchResult.Fail(Loc.T("Ctl.NoLongerConnected"));
            }

            if (!enabled && inventory.ActiveCount <= 1 && display.IsActive)
            {
                return SwitchResult.Fail(Loc.T("Ctl.OnlyDisplay"));
            }

            return _switcher.SetDisplayEnabled(display, enabled, enabled ? _memory.Get(display.Key) : null);
        }, risky: !enabled && IsPrimaryNow(displayKey));

    public Task<SwitchResult> SetPrimaryAsync(string displayKey) =>
        RunSwitchAsync("Set main display", inventory =>
        {
            var display = inventory.Find(displayKey);
            return display is null ? SwitchResult.Fail(Loc.T("Ctl.NoLongerConnected")) : _switcher.SetPrimary(display);
        }, risky: false);

    public Task<SwitchResult> EnableAllAsync() =>
        RunSwitchAsync("Turn on all displays", inventory =>
        {
            var all = ProfileResolver.Resolve(new DisplayProfile { Name = ProfileFactory.AllDisplaysName, EnableAllConnected = true }, inventory, _memory.Get);
            var result = _switcher.Apply(all.Requests, Loc.T("Ctl.AllOn"));
            return result.Success ? result : _switcher.EnableAllExtend();
        }, risky: false);

    /// <summary>Emergency recovery used by Ctrl+Alt+0: Windows' own extend topology, no custom layout.</summary>
    public Task<SwitchResult> EmergencyEnableAllAsync() =>
        RunSwitchAsync("Emergency: turn on all displays", _ => _switcher.EnableAllExtend(), risky: false);

    public Task<SwitchResult> RestoreLastKnownGoodAsync() =>
        RunSwitchAsync("Restore last working configuration", _ =>
        {
            var backup = _lastKnownGood.Load();
            return backup is null ? SwitchResult.Fail(Loc.T("Ctl.NoSavedGood")) : _switcher.Restore(backup);
        }, risky: false);

    public Task<SwitchResult> ApplyProfileAsync(string profileId, Func<ResolvedProfile, Task<bool>>? confirmIncomplete = null)
    {
        var profile = _profiles.FirstOrDefault(p => p.Id == profileId);
        return profile is null
            ? Task.FromResult(Report(SwitchResult.Fail(Loc.T("Ctl.ProfileNotFound"))))
            : ApplyLayoutAsync(profile, confirmIncomplete);
    }

    /// <summary>
    /// Applies a layout: a saved profile, or an unsaved one built in the profile editor
    /// (then it is not remembered as the last applied profile).
    /// </summary>
    public async Task<SwitchResult> ApplyLayoutAsync(DisplayProfile profile, Func<ResolvedProfile, Task<bool>>? confirmIncomplete = null)
    {
        if (profile.IsEmpty)
        {
            return Report(SwitchResult.Fail(Loc.F("Ctl.ProfileEmpty", profile.Name)));
        }

        await RefreshAsync();
        var resolved = ProfileResolver.Resolve(profile, Inventory, _memory.Get);
        if (!resolved.IsComplete)
        {
            bool proceed = confirmIncomplete is not null && await confirmIncomplete(resolved);
            if (!proceed)
            {
                string names = string.Join(", ", resolved.Missing.Concat(resolved.Ambiguous).Select(d => d.Name));
                return Report(SwitchResult.Fail(Loc.F("Ctl.ProfileMissing", profile.Name, names)));
            }
        }

        if (!resolved.LeavesADisplayOn(Inventory))
        {
            return Report(SwitchResult.Fail(Loc.F("Ctl.ProfileAllOff", profile.Name)));
        }

        bool risky = IsRisky(resolved.Requests, Inventory);
        var result = await RunSwitchAsync($"Apply profile {profile.Name}", _ => _switcher.Apply(resolved.Requests, Loc.F("Ctl.ProfileApplied", profile.Name)), risky, refreshFirst: false);
        if (result.Success && _profiles.Any(p => p.Id == profile.Id))
        {
            _keptProfileId = profile.Id;
            UpdateSettings(Settings with { LastAppliedProfileId = profile.Id });
        }

        return result;
    }

    /// <summary>
    /// A change is risky when it turns a display on and another one off at the same time:
    /// if the newly enabled display is actually powered off, the user could be left without
    /// a visible screen. Those changes are confirmed or reverted automatically.
    /// </summary>
    public static bool IsRisky(IReadOnlyList<DisplayRequest> requests, DisplayInventory inventory)
    {
        bool turnsSomethingOn = requests.Any(r => r.Enabled && !r.Display.IsActive);
        bool turnsSomethingOff = requests.Any(r => !r.Enabled && r.Display.IsActive);
        bool turnsMainOff = requests.Any(r => !r.Enabled && r.Display.IsPrimary);
        return (turnsSomethingOn && turnsSomethingOff) || turnsMainOff;
    }

    /// <summary>
    /// Turning off the main display moves the desktop to a display the user may not be looking at
    /// (for example a TV that is physically off), so it is confirmed like other risky changes.
    /// </summary>
    private bool IsPrimaryNow(string displayKey) => Inventory.Find(displayKey)?.IsPrimary == true;

    private async Task<SwitchResult> RunSwitchAsync(string operation, Func<DisplayInventory, SwitchResult> action, bool risky, bool refreshFirst = true)
    {
        if (!await _gate.WaitAsync(0))
        {
            return Report(SwitchResult.Fail(Loc.T("Ctl.Busy")));
        }

        SetBusy(true);
        try
        {
            if (refreshFirst)
            {
                SetInventory(await Task.Run(_detector.Detect));
            }

            var inventory = Inventory;
            _log.Info($"{operation}...");
            var result = await Task.Run(() => action(inventory));
            _log.Info($"{operation}: {(result.Success ? "OK" : "FAILED")} - {result.Message}");

            if (result.Success && result.Changed && risky && Settings.ConfirmRiskyChanges && ConfirmChange is not null && result.Backup is not null)
            {
                // A display that was off (a TV above all) can take several seconds before it
                // shows a picture; the countdown must not run out before the user can see it.
                var after = await Task.Run(_detector.Detect);
                bool turnedOn = after.Displays.Any(d => d.IsActive && inventory.Find(d.Key) is { IsActive: false } or null);
                int timeout = turnedOn ? Math.Max(Settings.ClampedConfirmTimeout, MinConfirmSecondsAfterTurningOn) : Settings.ClampedConfirmTimeout;
                bool keep = await ConfirmChange(result.Message, timeout);
                if (!keep)
                {
                    var restore = await Task.Run(() => _switcher.Restore(result.Backup));
                    _log.Info($"Change reverted by user/timeout: {restore.Message}");
                    result = restore.Success
                        ? SwitchResult.Fail(Loc.T("Ctl.Reverted"), rolledBack: true)
                        : SwitchResult.Fail(Loc.F("Ctl.RevertFailed", restore.Message));
                }
            }

            if (result.Success && result.Changed)
            {
                // Any other change (one display toggled, an unsaved layout, all on…) replaces
                // the profile's layout; a profile apply sets it again right after this.
                _keptProfileId = null;
                await Task.Run(() => _lastKnownGood.Save(_switcher.CaptureBackup("Last known good")));
            }

            return Report(result);
        }
        catch (Exception ex)
        {
            _log.Error($"{operation} crashed", ex);
            return Report(SwitchResult.Fail(Loc.F("Ctl.Unexpected", ex.Message)));
        }
        finally
        {
            SetBusy(false);
            _gate.Release();
            await RefreshAsync();
        }
    }

    private SwitchResult Report(SwitchResult result)
    {
        foreach (var w in result.Warnings)
        {
            _log.Warn(w);
        }

        SwitchCompleted?.Invoke(this, result);
        return result;
    }

    private void SetBusy(bool busy)
    {
        IsBusy = busy;
        BusyChanged?.Invoke(this, busy);
    }

    // ---------------------------------------------------------------- profiles

    /// <summary>
    /// First start: create "Two monitors", "One monitor" and "TV mode" from the connected
    /// hardware. Nothing is created when there is only one display; the user then simply
    /// saves the current layout when they need a profile.
    /// </summary>
    private void CreateDefaultProfilesIfNeeded()
    {
        if (!_needsDefaultProfiles || Inventory.Displays.Count == 0)
        {
            return;
        }

        _needsDefaultProfiles = false;
        _profiles.AddRange(ProfileFactory.CreateDefaults(Inventory, _memory.Get));
        _log.Info($"Created {_profiles.Count} default profile(s): {string.Join(", ", _profiles.Select(p => p.Name))}");
        SaveProfiles();
    }

    /// <summary>Adds a profile built in the editor.</summary>
    public DisplayProfile AddProfile(DisplayProfile profile)
    {
        var added = profile with { Name = UniqueName(profile.Name), CreatedAt = DateTimeOffset.Now, UpdatedAt = DateTimeOffset.Now };
        _profiles.Add(added);
        SaveProfiles();
        return added;
    }

    public DisplayProfile CaptureIntoProfile(string profileId)
    {
        var profile = _profiles.First(p => p.Id == profileId);
        var updated = ProfileFactory.Capture(profile, Inventory, _memory.Get);
        ReplaceProfile(updated);
        return updated;
    }

    public DisplayProfile CreateProfileFromCurrent(string name)
    {
        var profile = ProfileFactory.Capture(new DisplayProfile { Name = name }, Inventory, _memory.Get);
        _profiles.Add(profile);
        SaveProfiles();
        return profile;
    }

    public void ReplaceProfile(DisplayProfile profile)
    {
        int i = _profiles.FindIndex(p => p.Id == profile.Id);
        if (i >= 0)
        {
            _profiles[i] = profile with { UpdatedAt = DateTimeOffset.Now };
            SaveProfiles();
        }
    }

    public DisplayProfile DuplicateProfile(string profileId)
    {
        var source = _profiles.First(p => p.Id == profileId);
        var copy = source with { Id = Guid.NewGuid().ToString("N"), Name = UniqueName(source.Name + Loc.T("Prof.CopySuffix")), Hotkey = null, CreatedAt = DateTimeOffset.Now };
        _profiles.Insert(_profiles.IndexOf(source) + 1, copy);
        SaveProfiles();
        return copy;
    }

    public void DeleteProfile(string profileId)
    {
        _profiles.RemoveAll(p => p.Id == profileId);
        SaveProfiles();
    }

    public void MoveProfile(string profileId, int delta)
    {
        int i = _profiles.FindIndex(p => p.Id == profileId);
        int j = i + delta;
        if (i < 0 || j < 0 || j >= _profiles.Count)
        {
            return;
        }

        (_profiles[i], _profiles[j]) = (_profiles[j], _profiles[i]);
        SaveProfiles();
    }

    public void ImportProfiles(IEnumerable<DisplayProfile> imported)
    {
        foreach (var p in imported)
        {
            _profiles.Add(p with { Name = UniqueName(p.Name) });
        }

        SaveProfiles();
    }

    public string UniqueName(string baseName)
    {
        string name = baseName;
        for (int n = 2; _profiles.Any(p => string.Equals(p.Name, name, StringComparison.CurrentCultureIgnoreCase)); n++)
        {
            name = $"{baseName} {n}";
        }

        return name;
    }

    private void SaveProfiles()
    {
        try
        {
            _profileStore.Save(_profiles);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Error("Saving profiles failed", ex);
            Report(SwitchResult.Fail(Loc.F("Ctl.SaveFailed", ex.Message)));
        }

        ProfilesChanged?.Invoke(this, EventArgs.Empty);
    }

    // ---------------------------------------------------------------- settings

    public void UpdateSettings(AppSettings settings)
    {
        Settings = settings;
        _log.Verbose = settings.VerboseLogging;
        if (_switcher is DisplaySwitcher.Windows.Switching.DisplaySwitchingEngine engine)
        {
            engine.CloseGapsOnDisable = settings.CloseGapsOnDisable;
        }

        try
        {
            _settingsStore.Save(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Error("Saving settings failed", ex);
            Report(SwitchResult.Fail(Loc.F("Ctl.SaveFailed", ex.Message)));
        }

        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public SavedDisplayMode? RememberedMode(string key) => _memory.Get(key);

    public void Dispose() => _gate.Dispose();
}
