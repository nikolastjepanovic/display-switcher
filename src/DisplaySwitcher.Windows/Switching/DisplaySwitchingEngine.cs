using DisplaySwitcher.Core.Layout;
using DisplaySwitcher.Core.Localization;
using DisplaySwitcher.Core.Models;
using DisplaySwitcher.Core.Switching;
using DisplaySwitcher.Windows.DisplayConfig;
using DisplaySwitcher.Windows.Interop;
using static DisplaySwitcher.Windows.Interop.DisplayConfigNative;

namespace DisplaySwitcher.Windows.Switching;

/// <summary>
/// Applies display configurations with SetDisplayConfig using explicitly supplied paths
/// and modes (never blind clone/extend topology flags for custom layouts).
///
/// Every operation follows the same safe sequence:
///   1. read the current configuration and keep it as a backup
///   2. build the requested configuration
///   3. validate it with SDC_VALIDATE (nothing changes yet)
///   4. apply it
///   5. read the configuration back and verify the result
///   6. if anything does not match, restore the backup
/// Success is only reported after step 5.
/// </summary>
public sealed class DisplaySwitchingEngine : IDisplaySwitcher
{
    private const SetDisplayConfigFlags ValidateFlags =
        SetDisplayConfigFlags.Validate | SetDisplayConfigFlags.UseSuppliedDisplayConfig | SetDisplayConfigFlags.AllowChanges;

    private const SetDisplayConfigFlags ApplyFlags =
        SetDisplayConfigFlags.Apply | SetDisplayConfigFlags.UseSuppliedDisplayConfig
        | SetDisplayConfigFlags.SaveToDatabase | SetDisplayConfigFlags.AllowChanges;

    private readonly Action<string> _log;

    public DisplaySwitchingEngine(Action<string>? log = null)
    {
        _log = log ?? (_ => { });
    }

    /// <summary>Close horizontal gaps left behind when a display in the middle of a row is turned off.</summary>
    public bool CloseGapsOnDisable { get; set; } = true;

    private enum ModeStrategy
    {
        /// <summary>Restore saved resolution + exact timing (refresh rate).</summary>
        Saved,
        /// <summary>Use the display's preferred (native) mode reported by the driver.</summary>
        Preferred,
        /// <summary>Let Windows pick everything for newly enabled displays.</summary>
        WindowsChooses,
    }

    public ConfigurationBackup CaptureBackup(string? description = null) =>
        DisplayConfigSnapshot.QueryActive().ToBackup(description);

    public SwitchResult SetDisplayEnabled(DisplayInfo display, bool enabled, SavedDisplayMode? restoreMode)
    {
        var request = new DisplayRequest { Display = display, Enabled = enabled, Mode = restoreMode };
        return Run([request], primaryKey: null, Loc.F(enabled ? "Engine.TurnedOn" : "Engine.TurnedOff", display.FriendlyName), closeGaps: !enabled && CloseGapsOnDisable);
    }

    public SwitchResult SetPrimary(DisplayInfo display)
    {
        if (!display.IsActive)
        {
            return SwitchResult.Fail(Loc.F("Engine.TurnOnFirst", display.FriendlyName));
        }

        if (display.IsPrimary)
        {
            return SwitchResult.NoChange(Loc.F("Engine.AlreadyMain", display.FriendlyName));
        }

        return Run([], KeyOf(display), Loc.F("Engine.NowMain", display.FriendlyName), closeGaps: false);
    }

    public SwitchResult Apply(IReadOnlyList<DisplayRequest> requests, string description)
    {
        var primary = requests.FirstOrDefault(r => r.Enabled && r.IsPrimary);
        return Run(requests, primary is null ? null : KeyOf(primary.Display), description, closeGaps: false);
    }

    public SwitchResult EnableAllExtend()
    {
        ConfigurationBackup? backup = null;
        try
        {
            backup = CaptureBackup("Before enabling all displays");
        }
        catch (DisplayConfigException ex)
        {
            _log($"Backup before extend failed: {ex.Message}");
        }

        // A topology flag may only be combined with SDC_APPLY (with SDC_ALLOW_CHANGES or
        // SDC_SAVE_TO_DATABASE Windows answers ERROR_INVALID_PARAMETER), exactly what Win+P does.
        int err = SetDisplayConfig(0, null, 0, null, SetDisplayConfigFlags.Apply | SetDisplayConfigFlags.TopologyExtend);
        _log($"SetDisplayConfig(EXTEND) -> {err}");
        if (err == ERROR_GEN_FAILURE)
        {
            Thread.Sleep(700);
            err = SetDisplayConfig(0, null, 0, null, SetDisplayConfigFlags.Apply | SetDisplayConfigFlags.TopologyExtend);
            _log($"SetDisplayConfig(EXTEND) (attempt 2) -> {err}");
        }

        if (err == ERROR_SUCCESS)
        {
            // Windows extends to the displays of its last saved extended layout, which can
            // leave a connected display (often a TV) off. Turn the rest on as well.
            Thread.Sleep(500);
            var rest = TurnOnEveryConnectedDisplay();
            return rest is { Success: false }
                ? SwitchResult.Ok(Loc.T("Engine.ExtendOk"), backup, [rest.Message])
                : SwitchResult.Ok(Loc.T("Engine.ExtendOk"), backup);
        }

        // Fall back to turning every connected display on ourselves.
        var fallback = TurnOnEveryConnectedDisplay();
        return fallback is { Success: true }
            ? fallback with { Message = Loc.T("Engine.ExtendOk") }
            : SwitchResult.Fail(Loc.F("Engine.ExtendFailed", DescribeError(err)), err);
    }

    /// <summary>The display's native resolution at the highest refresh rate it announces.</summary>
    private static SavedDisplayMode? FastestNativeMode(DisplayInfo d)
    {
        var preferred = DeviceInfo.GetPreferredMode(new LUID { LowPart = (uint)(d.AdapterLuid & 0xFFFFFFFF), HighPart = (int)(d.AdapterLuid >> 32) }, d.Identity.TargetId);
        if (preferred is not { width: > 0 } pm)
        {
            return null;
        }

        int hz = d.SupportedModes.Where(m => m.Width == pm.width && m.Height == pm.height).Select(m => m.RefreshHz).DefaultIfEmpty(0).Max();
        return hz > 0
            ? new SavedDisplayMode { Width = (int)pm.width, Height = (int)pm.height, RefreshNumerator = (uint)hz, RefreshDenominator = 1 }
            : null;
    }

    private SwitchResult? TurnOnEveryConnectedDisplay()
    {
        try
        {
            var inventory = new Detection.WindowsDisplayDetector().Detect();
            var requests = inventory.Displays
                .Where(d => d.IsConnected || d.IsActive)
                .Select(d => new DisplayRequest { Display = d, Enabled = true, IsPrimary = d.IsPrimary, Mode = d.CurrentMode ?? FastestNativeMode(d) })
                .ToList();
            if (requests.Count == 0)
            {
                return null;
            }

            var primary = requests.FirstOrDefault(r => r.IsPrimary) ?? requests[0];
            var result = Run(requests, KeyOf(primary.Display), Loc.T("Engine.ExtendOk"), closeGaps: false);
            var wasOff = inventory.Displays.Where(d => !d.IsActive).Select(d => d.Key).ToHashSet();
            if (result.Success && wasOff.Count > 0)
            {
                // A display that was off has only the modes of its EDID, which may not include
                // its fastest refresh rate. Now that it is on, Windows lists every mode: use the
                // highest refresh rate at the resolution it is running at.
                var now = new Detection.WindowsDisplayDetector().Detect();
                var faster = now.Displays
                    .Where(d => wasOff.Contains(d.Key) && d.CurrentMode is not null)
                    .Select(d => (d, hz: d.SupportedModes.Where(m => m.Width == d.CurrentMode!.Width && m.Height == d.CurrentMode.Height).Select(m => m.RefreshHz).DefaultIfEmpty(0).Max()))
                    .Where(x => x.hz > x.d.CurrentMode!.RefreshRateHz + 1)
                    .Select(x => new DisplayRequest { Display = x.d, Enabled = true, IsPrimary = x.d.IsPrimary, Mode = x.d.CurrentMode! with { RefreshNumerator = (uint)x.hz, RefreshDenominator = 1, Timing = null } })
                    .ToList();
                if (faster.Count > 0)
                {
                    var primaryNow = now.Displays.FirstOrDefault(d => d.IsPrimary);
                    Run(faster, primaryNow is null ? null : KeyOf(primaryNow), Loc.T("Engine.ExtendOk"), closeGaps: false);
                }
            }

            return result;
        }
        catch (DisplayConfigException ex)
        {
            _log($"Turning every display on failed: {ex.Message}");
            return null;
        }
    }

    public SwitchResult Restore(ConfigurationBackup backup)
    {
        DisplayConfigSnapshot snapshot;
        try
        {
            snapshot = DisplayConfigSnapshot.FromBackup(backup);
        }
        catch (Exception ex) when (ex is InvalidDataException or FormatException)
        {
            return SwitchResult.Fail(Loc.F("Engine.BackupUnusable", ex.Message));
        }

        // Like any apply, a restore right after a switch can be refused while the driver is
        // still busy with it; try again before falling back.
        int err = ERROR_SUCCESS;
        for (int attempt = 1; attempt <= ApplyAttempts + 1; attempt++)
        {
            if (attempt > 1)
            {
                Thread.Sleep(TimeSpan.FromMilliseconds(700 * (attempt - 1)));
            }

            err = SetDisplayConfig((uint)snapshot.Paths.Length, snapshot.Paths, (uint)snapshot.Modes.Length, snapshot.Modes, ApplyFlags);
            _log($"Restore '{backup.Description}'{(attempt > 1 ? $" (attempt {attempt})" : "")} -> {err}");
            if (err != ERROR_GEN_FAILURE)
            {
                break;
            }
        }

        if (err == ERROR_SUCCESS)
        {
            return SwitchResult.Ok(Loc.T("Engine.Restored"), null);
        }

        // Adapter LUIDs change after a reboot, which invalidates old backups.
        // Fall back to Windows' own extend configuration so the user always gets a picture.
        var extend = EnableAllExtend();
        return extend.Success
            ? extend with { Message = Loc.T("Engine.RestoreFellBack") }
            : SwitchResult.Fail(Loc.F("Engine.RestoreFailed", DescribeError(err)), err);
    }

    // ------------------------------------------------------------------------------------

    /// <summary>
    /// Windows rejects a display that is turned on with only a resolution and refresh rate
    /// (no exact signal timing, as picked in the profile editor), so the whole change falls back
    /// to every display's preferred mode, often 60 Hz. Once the displays are on, the requested
    /// modes are accepted: set them in a second step. Returns true when every requested mode is
    /// now in use.
    /// </summary>
    private bool FinishRequestedModes(IReadOnlyList<DisplayRequest> requests, (ulong, uint)? primaryKey, string description)
    {
        var pending = requests
            .Where(r => r.Enabled && r.Mode is { Width: > 0, Height: > 0 } && !IsModeInUse(KeyOf(r.Display), r.Mode))
            .ToList();
        if (pending.Count == 0)
        {
            return false;
        }

        // Right after a display is plugged in or out the driver can still be busy and refuse the
        // mode for a moment, so try a few times.
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            if (attempt > 1)
            {
                Thread.Sleep(TimeSpan.FromSeconds(attempt - 1));
            }

            var second = Run(pending, primaryKey, description, closeGaps: false, fixModes: false);
            bool done = second.Success && pending.All(r => IsModeInUse(KeyOf(r.Display), r.Mode!));
            _log($"Second step for the requested resolution/refresh rate (attempt {attempt}) -> {(done ? "OK" : second.Success ? "mode not accepted" : second.Message)}");
            if (done)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when the display is on with this resolution and (when one is asked for) refresh rate, ±1 Hz.</summary>
    private static bool IsModeInUse((ulong, uint) key, SavedDisplayMode mode)
    {
        try
        {
            var now = DisplayConfigSnapshot.QueryActive();
            foreach (var p in now.Paths)
            {
                if ((p.targetInfo.adapterId.Value, p.targetInfo.id) != key || now.SourceModeOf(p) is not { } src)
                {
                    continue;
                }

                var rate = p.targetInfo.refreshRate;
                double hz = rate.Denominator == 0 ? 0 : (double)rate.Numerator / rate.Denominator;
                return src.sourceMode.width == mode.Width && src.sourceMode.height == mode.Height
                    && (mode.RefreshRateHz <= 0 || Math.Abs(hz - mode.RefreshRateHz) < 1.0);
            }
        }
        catch (DisplayConfigException)
        {
        }

        return false;
    }

    private SwitchResult Run(IReadOnlyList<DisplayRequest> requests, (ulong, uint)? primaryKey, string description, bool closeGaps, bool fixModes = true)
    {
        DisplayConfigSnapshot active, all;
        try
        {
            active = DisplayConfigSnapshot.QueryActive();
            all = DisplayConfigSnapshot.QueryAll();
        }
        catch (DisplayConfigException ex)
        {
            return SwitchResult.Fail(Loc.F("Engine.ReadFailed", ex.Message), ex.ErrorCode);
        }

        var backup = active.ToBackup($"Before: {description}");
        var expected = ExpectedState(active, requests);
        if (!expected.Values.Any(v => v))
        {
            return SwitchResult.Fail(Loc.T("Engine.AllOff"));
        }

        if (IsNoOp(active, requests, primaryKey))
        {
            return SwitchResult.NoChange(Loc.T("Engine.NothingToChange"));
        }

        int lastError = ERROR_SUCCESS;
        bool applyFailed = false;
        foreach (var strategy in new[] { ModeStrategy.Saved, ModeStrategy.Preferred, ModeStrategy.WindowsChooses })
        {
            var warnings = new List<string>();
            List<PlannedPath>? plan = BuildPlan(active, all, requests, strategy, warnings, out string? planError);
            if (plan is null)
            {
                return SwitchResult.Fail(planError ?? Loc.T("Engine.BuildFailed"));
            }

            var (paths, modes) = Compose(plan, primaryKey, closeGaps);
            int err = SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes, ValidateFlags);
            _log($"Validate [{strategy}] '{description}' paths={paths.Length} modes={modes.Length} -> {err}");
            if (err != ERROR_SUCCESS)
            {
                lastError = err;
                continue;
            }

            // The driver can refuse a configuration it has just validated while the previous
            // change is still settling (ERROR_GEN_FAILURE right after a display was switched
            // on or off). Give it a moment and try again before falling back.
            for (int attempt = 1; ; attempt++)
            {
                err = SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes, ApplyFlags);
                _log($"Apply [{strategy}] '{description}'{(attempt > 1 ? $" (attempt {attempt})" : "")} -> {err}");
                if (err == ERROR_SUCCESS || attempt == ApplyAttempts)
                {
                    break;
                }

                Thread.Sleep(TimeSpan.FromMilliseconds(700 * attempt));
            }

            if (err != ERROR_SUCCESS)
            {
                lastError = err;
                applyFailed = true;
                continue;
            }

            string? mismatch = Verify(expected, primaryKey);
            if (mismatch is not null)
            {
                _log($"Verification failed: {mismatch}");
                var restore = Restore(backup);
                return SwitchResult.Fail(
                    Loc.F("Engine.VerifyFailed", mismatch) + " " + Loc.T(restore.Success ? "Engine.VerifyRestored" : "Engine.VerifyRestoreFailed"),
                    rolledBack: restore.Success,
                    backup: backup);
            }

            if (strategy != ModeStrategy.Saved && fixModes && FinishRequestedModes(requests, primaryKey, description))
            {
                return SwitchResult.Ok(description, backup);
            }

            if (strategy != ModeStrategy.Saved && warnings.Count == 0 && plan.Any(p => p.HadSavedMode))
            {
                warnings.Add(Loc.T("Engine.ModeNotExact"));
            }

            return SwitchResult.Ok(description, backup, warnings);
        }

        if (applyFailed)
        {
            var restore = Restore(backup);
            return SwitchResult.Fail(Loc.F("Engine.Rejected", DescribeError(lastError)), lastError, rolledBack: restore.Success, backup: backup);
        }

        return SwitchResult.Fail(Loc.F("Engine.NotAccepted", DescribeError(lastError)), lastError);
    }

    private static Dictionary<(ulong, uint), bool> ExpectedState(DisplayConfigSnapshot active, IReadOnlyList<DisplayRequest> requests)
    {
        var expected = new Dictionary<(ulong, uint), bool>();
        foreach (var p in active.Paths)
        {
            expected[(p.targetInfo.adapterId.Value, p.targetInfo.id)] = true;
        }

        foreach (var r in requests)
        {
            expected[KeyOf(r.Display)] = r.Enabled;
        }

        return expected;
    }

    private static bool IsNoOp(DisplayConfigSnapshot active, IReadOnlyList<DisplayRequest> requests, (ulong, uint)? primaryKey)
    {
        var activeKeys = active.Paths.Select(p => (p.targetInfo.adapterId.Value, p.targetInfo.id)).ToHashSet();
        foreach (var r in requests)
        {
            if (r.Enabled != activeKeys.Contains(KeyOf(r.Display)))
            {
                return false;
            }

            if (r.Enabled && r.Mode is not null)
            {
                return false; // Position / mode may differ; let the full pipeline decide.
            }
        }

        if (primaryKey is { } pk)
        {
            foreach (var p in active.Paths)
            {
                if ((p.targetInfo.adapterId.Value, p.targetInfo.id) == pk)
                {
                    var src = active.SourceModeOf(p);
                    return src is { sourceMode.position: { x: 0, y: 0 } };
                }
            }

            return false;
        }

        return true;
    }

    private List<PlannedPath>? BuildPlan(
        DisplayConfigSnapshot active,
        DisplayConfigSnapshot all,
        IReadOnlyList<DisplayRequest> requests,
        ModeStrategy strategy,
        List<string> warnings,
        out string? error)
    {
        error = null;
        var plan = active.Paths.Select(p => new PlannedPath
        {
            Path = p,
            Source = active.SourceModeOf(p),
            Target = active.TargetModeOf(p),
        }).ToList();

        foreach (var request in requests)
        {
            var key = KeyOf(request.Display);
            int existing = plan.FindIndex(p => p.Key == key);

            if (!request.Enabled)
            {
                if (existing >= 0)
                {
                    plan.RemoveAt(existing);
                }

                continue;
            }

            if (existing >= 0)
            {
                ApplyModeToActivePath(plan[existing], request.Mode, strategy);
                continue;
            }

            var added = CreatePathForTarget(all, active, plan, request, strategy);
            if (added is null)
            {
                error = Loc.F("Engine.NoFreeOutput", request.Display.FriendlyName);
                return null;
            }

            plan.Add(added);
        }

        if (plan.Count == 0)
        {
            error = Loc.T("Engine.KeepOneOn");
            return null;
        }

        return plan;
    }

    private static void ApplyModeToActivePath(PlannedPath planned, SavedDisplayMode? mode, ModeStrategy strategy)
    {
        if (mode is null || planned.Source is not { } src)
        {
            return;
        }

        planned.HadSavedMode = true;
        var s = src;
        s.sourceMode.position = new POINTL { x = mode.PositionX, y = mode.PositionY };

        // Already running in the requested resolution and refresh rate: keep the signal exactly as
        // it is (only the position may change), so the display does not go black for a moment.
        var current = planned.Path.targetInfo.refreshRate;
        double currentHz = current.Denominator == 0 ? 0 : (double)current.Numerator / current.Denominator;
        bool sameSignal = src.sourceMode.width == mode.Width && src.sourceMode.height == mode.Height
            && (mode.RefreshRateHz <= 0 || Math.Abs(currentHz - mode.RefreshRateHz) < 0.5);

        if (strategy == ModeStrategy.Saved && mode.Width > 0 && mode.Height > 0 && !sameSignal)
        {
            s.sourceMode.width = (uint)mode.Width;
            s.sourceMode.height = (uint)mode.Height;

            // With exact timing the signal is restored 1:1. Without it (a resolution picked in a
            // profile) Windows chooses the best timing for this resolution and refresh rate.
            planned.Target = ModeConverter.ToTargetMode(mode, planned.Path.targetInfo.adapterId, planned.Path.targetInfo.id);
            planned.Path.targetInfo.refreshRate = mode.RefreshNumerator > 0 && mode.RefreshDenominator > 0
                ? new DISPLAYCONFIG_RATIONAL { Numerator = mode.RefreshNumerator, Denominator = mode.RefreshDenominator }
                : default;
            if (mode.Rotation != 0)
            {
                planned.Path.targetInfo.rotation = mode.Rotation;
            }

            if (mode.Scaling != 0)
            {
                planned.Path.targetInfo.scaling = mode.Scaling;
            }
        }

        planned.Source = s;
    }

    private static PlannedPath? CreatePathForTarget(DisplayConfigSnapshot all, DisplayConfigSnapshot active, List<PlannedPath> plan, DisplayRequest request, ModeStrategy strategy)
    {
        var (luid, targetId) = KeyOf(request.Display);
        var usedSources = plan.Where(p => p.Path.sourceInfo.adapterId.Value == luid).Select(p => p.Path.sourceInfo.id).ToHashSet();

        // Prefer a source that no display uses right now. Handing the newly enabled display the
        // source of a display that is turned off in the same change passes validation, but some
        // drivers then fail the apply with ERROR_GEN_FAILURE (seen with NVIDIA when switching
        // from one monitor to another one).
        var sourcesInUse = active.Paths.Where(p => p.sourceInfo.adapterId.Value == luid).Select(p => p.sourceInfo.id).ToHashSet();
        DISPLAYCONFIG_PATH_INFO? candidate = null;
        DISPLAYCONFIG_PATH_INFO? reused = null;
        foreach (var p in all.Paths)
        {
            if (p.targetInfo.adapterId.Value != luid || p.targetInfo.id != targetId || usedSources.Contains(p.sourceInfo.id))
            {
                continue;
            }

            if (!sourcesInUse.Contains(p.sourceInfo.id))
            {
                candidate = p;
                break;
            }

            reused ??= p;
        }

        candidate ??= reused;

        if (candidate is not { } path)
        {
            return null;
        }

        path.flags |= DISPLAYCONFIG_PATH_ACTIVE;
        path.sourceInfo.modeInfoIdx = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
        path.targetInfo.modeInfoIdx = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
        path.sourceInfo.statusFlags = 0;
        path.targetInfo.statusFlags = 0;

        var planned = new PlannedPath { Path = path, IsNew = true, HadSavedMode = request.Mode is not null };
        var adapter = path.sourceInfo.adapterId;
        var mode = request.Mode;

        switch (strategy)
        {
            case ModeStrategy.Saved when mode is { Width: > 0, Height: > 0 }:
                planned.Source = ModeConverter.ToSourceMode(mode, adapter, path.sourceInfo.id);
                planned.Target = ModeConverter.ToTargetMode(mode, adapter, targetId);
                if (mode.RefreshNumerator > 0 && mode.RefreshDenominator > 0)
                {
                    planned.Path.targetInfo.refreshRate = new DISPLAYCONFIG_RATIONAL { Numerator = mode.RefreshNumerator, Denominator = mode.RefreshDenominator };
                }

                if (planned.Target is not null)
                {
                    planned.Path.targetInfo.scanLineOrdering = mode.ScanlineOrdering;
                }

                if (mode.Rotation != 0)
                {
                    planned.Path.targetInfo.rotation = mode.Rotation;
                }

                break;

            case ModeStrategy.Saved:
            case ModeStrategy.Preferred:
                var preferred = DeviceInfo.GetPreferredMode(adapter, targetId);
                if (preferred is { width: > 0 } pm)
                {
                    var src = new SavedDisplayMode
                    {
                        Width = (int)pm.width,
                        Height = (int)pm.height,
                        PositionX = mode?.PositionX ?? 0,
                        PositionY = mode?.PositionY ?? 0,
                    };
                    planned.Source = ModeConverter.ToSourceMode(src, adapter, path.sourceInfo.id);
                    planned.Target = new DISPLAYCONFIG_MODE_INFO
                    {
                        infoType = DISPLAYCONFIG_MODE_INFO_TYPE.Target,
                        id = targetId,
                        adapterId = adapter,
                        targetMode = pm.targetMode,
                    };
                    planned.Path.targetInfo.refreshRate = pm.targetMode.targetVideoSignalInfo.vSyncFreq;
                }

                break;
        }

        // Without a saved position the new display goes to the right of the existing ones.
        planned.NeedsPlacement = mode is null || planned.Source is null;
        if (planned.Path.targetInfo.rotation == 0)
        {
            planned.Path.targetInfo.rotation = 1; // DISPLAYCONFIG_ROTATION_IDENTITY
        }

        return planned;
    }

    private static (DISPLAYCONFIG_PATH_INFO[] Paths, DISPLAYCONFIG_MODE_INFO[] Modes) Compose(List<PlannedPath> plan, (ulong, uint)? primaryKey, bool closeGaps)
    {
        // Paths that share a source (clone groups) share one source mode.
        var groups = plan
            .GroupBy(p => (p.Path.sourceInfo.adapterId.Value, p.Path.sourceInfo.id))
            .Select(g => new SourceGroup(g.ToList()))
            .ToList();

        var placed = groups.Where(g => g.Source is not null && !g.NeedsPlacement).ToList();
        var rects = placed.Select(g => g.Rect).ToArray();

        if (rects.Length > 0)
        {
            int primaryIndex = -1;
            if (primaryKey is { } pk)
            {
                primaryIndex = placed.FindIndex(g => g.Paths.Any(p => p.Key == pk));
            }

            if (primaryIndex < 0)
            {
                primaryIndex = Array.FindIndex(rects, r => r.X == 0 && r.Y == 0);
            }

            if (primaryIndex < 0)
            {
                primaryIndex = LayoutMath.ChooseNewPrimary(rects);
            }

            rects = LayoutMath.TranslateToPrimary(rects, primaryIndex);
            if (closeGaps)
            {
                rects = LayoutMath.CloseHorizontalGaps(rects);
            }

            // Primary first so it never moves while overlaps are resolved.
            var order = Enumerable.Range(0, rects.Length).OrderBy(i => i == primaryIndex ? 0 : 1).ToList();
            var resolved = LayoutMath.ResolveOverlaps(order.Select(i => rects[i]).ToList());
            for (int k = 0; k < order.Count; k++)
            {
                placed[order[k]].Rect = resolved[k];
            }
        }

        int edge = LayoutMath.RightEdge(placed.Select(g => g.Rect));
        foreach (var g in groups.Where(g => g.Source is not null && g.NeedsPlacement))
        {
            g.Rect = g.Rect with { X = edge, Y = 0 };
            edge = g.Rect.Right;
        }

        var paths = new List<DISPLAYCONFIG_PATH_INFO>(plan.Count);
        var modes = new List<DISPLAYCONFIG_MODE_INFO>();
        foreach (var g in groups)
        {
            uint sourceIndex = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
            if (g.Source is { } src)
            {
                src.sourceMode.position = new POINTL { x = g.Rect.X, y = g.Rect.Y };
                sourceIndex = (uint)modes.Count;
                modes.Add(src);
            }

            foreach (var p in g.Paths)
            {
                var path = p.Path;
                path.flags |= DISPLAYCONFIG_PATH_ACTIVE;
                path.sourceInfo.modeInfoIdx = sourceIndex;
                if (sourceIndex != DISPLAYCONFIG_PATH_MODE_IDX_INVALID && p.Target is { } tgt)
                {
                    path.targetInfo.modeInfoIdx = (uint)modes.Count;
                    modes.Add(tgt);
                }
                else
                {
                    path.targetInfo.modeInfoIdx = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
                }

                paths.Add(path);
            }
        }

        return (paths.ToArray(), modes.ToArray());
    }

    /// <summary>How long to wait for the driver to report the new configuration.</summary>
    private const int ApplyAttempts = 2;

    private static readonly TimeSpan VerifyTimeout = TimeSpan.FromSeconds(8);

    private static string? Verify(Dictionary<(ulong, uint), bool> expected, (ulong, uint)? primaryKey)
    {
        // Drivers finish mode sets asynchronously. While a display (especially a TV) is still
        // training its link, QueryDisplayConfig can fail or report the old state for a few
        // seconds, so keep reading until it matches or the timeout passes.
        string? problem = null;
        var started = System.Diagnostics.Stopwatch.StartNew();
        for (int attempt = 0; attempt == 0 || started.Elapsed < VerifyTimeout; attempt++)
        {
            if (attempt > 0)
            {
                Thread.Sleep(attempt < 4 ? 250 : 500);
            }

            DisplayConfigSnapshot now;
            try
            {
                now = DisplayConfigSnapshot.QueryActive();
            }
            catch (DisplayConfigException ex)
            {
                problem = ex.Message;
                continue;
            }

            var activeNow = now.Paths.ToDictionary(p => (p.targetInfo.adapterId.Value, p.targetInfo.id), p => p);
            problem = null;
            foreach (var (key, shouldBeActive) in expected)
            {
                if (activeNow.ContainsKey(key) != shouldBeActive)
                {
                    problem = Loc.T(shouldBeActive ? "Engine.ShouldBeOn" : "Engine.ShouldBeOff");
                    break;
                }
            }

            if (problem is null && primaryKey is { } pk && activeNow.TryGetValue(pk, out var primaryPath))
            {
                var src = now.SourceModeOf(primaryPath);
                if (src is not { sourceMode.position: { x: 0, y: 0 } })
                {
                    problem = Loc.T("Engine.PrimaryNotSet");
                }
            }

            if (problem is null)
            {
                return null;
            }
        }

        return problem;
    }

    private static (ulong, uint) KeyOf(DisplayInfo d) => (d.AdapterLuid, d.Identity.TargetId);

    private sealed class PlannedPath
    {
        public DISPLAYCONFIG_PATH_INFO Path;
        public DISPLAYCONFIG_MODE_INFO? Source;
        public DISPLAYCONFIG_MODE_INFO? Target;
        public bool IsNew;
        public bool NeedsPlacement;
        public bool HadSavedMode;

        public (ulong, uint) Key => (Path.targetInfo.adapterId.Value, Path.targetInfo.id);
    }

    private sealed class SourceGroup
    {
        public SourceGroup(List<PlannedPath> paths)
        {
            Paths = paths;
            Source = paths.Select(p => p.Source).FirstOrDefault(s => s is not null);
            NeedsPlacement = paths.All(p => p.NeedsPlacement);
            if (Source is { } s)
            {
                Rect = new DisplayRect(s.sourceMode.position.x, s.sourceMode.position.y, (int)s.sourceMode.width, (int)s.sourceMode.height);
            }
        }

        public List<PlannedPath> Paths { get; }
        public DISPLAYCONFIG_MODE_INFO? Source { get; }
        public bool NeedsPlacement { get; }
        public DisplayRect Rect { get; set; }
    }
}
