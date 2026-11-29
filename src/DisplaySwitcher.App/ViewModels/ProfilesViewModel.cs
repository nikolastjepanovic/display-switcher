using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DisplaySwitcher.App.Services;
using DisplaySwitcher.Core.Hotkeys;
using DisplaySwitcher.Core.Identification;
using DisplaySwitcher.Core.Localization;
using DisplaySwitcher.Core.Models;
using DisplaySwitcher.Core.Profiles;
using DisplaySwitcher.Infrastructure;
using Microsoft.Win32;

namespace DisplaySwitcher.App.ViewModels;

/// <summary>
/// Profiles page. The list starts with "Current layout" (the displays exactly as they are right
/// now), followed by the saved profiles. Selecting an item loads it into an editable draft:
/// switch displays on or off, choose the main display and the resolution, rename, pick a
/// shortcut. Nothing is written until "Save"; while the draft differs from what is saved an
/// "unsaved changes" bar is shown.
/// </summary>
public sealed partial class ProfilesViewModel : ObservableObject
{
    /// <summary>List item ID of the live "Current layout" entry.</summary>
    public const string CurrentLayoutId = "";

    private readonly DisplayController _controller;
    private readonly AppUi _ui;
    private string _savedSignature = "";
    private bool _loadingDraft;
    private bool _rebuildingList;
    private bool _revertingSelection;

    public ProfilesViewModel(DisplayController controller, AppUi ui)
    {
        _controller = controller;
        _ui = ui;
        _controller.ProfilesChanged += (_, _) => OnDataChanged();
        _controller.InventoryChanged += (_, _) => OnDataChanged();
        RebuildList();
        LoadDraft();
    }

    public ObservableCollection<ProfileListItem> Profiles { get; } = [];
    public ObservableCollection<ProfileDisplayRowViewModel> Rows { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(IsCurrentLayout), nameof(IsSavedProfile))]
    private ProfileListItem? _selected;

    [ObservableProperty] private string _editName = "";
    [ObservableProperty] private string _editHotkey = "";
    [ObservableProperty] private string? _editError;
    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private bool _isDynamic;

    /// <summary>One line under the title: is this layout active / saved?</summary>
    [ObservableProperty] private string _statusText = "";

    [ObservableProperty] private bool _statusIsActive;

    /// <summary>This profile was applied last, but the displays have been changed since.</summary>
    [ObservableProperty] private bool _layoutChangedSinceApplied;

    public bool HasSelection => Selected is not null;
    public bool IsCurrentLayout => Selected?.Id == CurrentLayoutId;
    public bool IsSavedProfile => Selected is not null && !IsCurrentLayout;

    private DisplayProfile? SavedProfile => IsSavedProfile ? _controller.Profiles.FirstOrDefault(p => p.Id == Selected!.Id) : null;

    // ------------------------------------------------------------------ selection & loading

    partial void OnSelectedChanged(ProfileListItem? oldValue, ProfileListItem? newValue)
    {
        if (_rebuildingList || _revertingSelection || newValue is null)
        {
            return;
        }

        if (IsDirty && oldValue is not null && oldValue.Id != newValue.Id
            && !_ui.Confirm(Loc.F("Prof.DiscardConfirm", oldValue.Name), Loc.T("Prof.DiscardTitle")))
        {
            // Put the selection back after the ListBox has finished its own selection change.
            _revertingSelection = true;
            Application.Current.Dispatcher.BeginInvoke(() =>
            {
                Selected = Profiles.FirstOrDefault(p => p.Id == oldValue.Id) ?? oldValue;
                _revertingSelection = false;
            });
            return;
        }

        LoadDraft();
    }

    partial void OnEditNameChanged(string value) => UpdateDirty();

    partial void OnEditHotkeyChanged(string value) => UpdateDirty();

    private void OnDataChanged()
    {
        RebuildList();
        if (IsDirty)
        {
            UpdateStatus(); // keep the user's unsaved edits
        }
        else
        {
            LoadDraft();
        }
    }

    /// <summary>Loads the selected item into the editor, discarding unsaved edits.</summary>
    private void LoadDraft()
    {
        _loadingDraft = true;
        try
        {
            EditError = null;
            Rows.Clear();
            var inventory = _controller.Inventory;

            if (IsCurrentLayout)
            {
                var current = ProfileFactory.Capture(new DisplayProfile { Name = "" }, inventory, _controller.RememberedMode);
                EditName = _controller.UniqueName(Loc.T("Prof.NewName"));
                EditHotkey = "";
                IsDynamic = false;
                for (int i = 0; i < current.Displays.Count; i++)
                {
                    // Capture() keeps the order of inventory.Displays.
                    Rows.Add(new ProfileDisplayRowViewModel(current.Displays[i], inventory.Displays[i], true, this));
                }

                _savedSignature = Signature(current, includeNameAndHotkey: false);
            }
            else if (SavedProfile is { } profile)
            {
                EditName = profile.Name;
                EditHotkey = profile.Hotkey ?? "";
                IsDynamic = profile.EnableAllConnected;
                if (!profile.EnableAllConnected)
                {
                    var matches = DisplayMatcher.MatchAll(profile.Displays.Select(d => d.Identity).ToList(), inventory.Displays);
                    var used = new HashSet<string>();
                    for (int i = 0; i < profile.Displays.Count; i++)
                    {
                        var live = matches[i].Outcome == MatchOutcome.Matched ? matches[i].Display : null;
                        if (live is not null)
                        {
                            used.Add(live.Key);
                        }

                        Rows.Add(new ProfileDisplayRowViewModel(profile.Displays[i], live, true, this));
                    }

                    // Displays connected after the profile was saved: listed as "off" so they can be added with one click.
                    foreach (var live in inventory.Displays.Where(d => !used.Contains(d.Key)))
                    {
                        var entry = new ProfileDisplay { Identity = live.Identity, Name = live.FriendlyName, Enabled = false, Mode = live.CurrentMode ?? _controller.RememberedMode(live.Key) };
                        Rows.Add(new ProfileDisplayRowViewModel(entry, live, false, this));
                    }
                }

                _savedSignature = Signature(profile, includeNameAndHotkey: true);
            }
            else
            {
                EditName = "";
                EditHotkey = "";
                IsDynamic = false;
                _savedSignature = "";
            }
        }
        finally
        {
            _loadingDraft = false;
        }

        UpdateDirty();
        UpdateStatus();
    }

    /// <summary>Rebuilds the list on the left (also used after a language change).</summary>
    private void RebuildList()
    {
        string selectedId = Selected?.Id ?? CurrentLayoutId;
        var inventory = _controller.Inventory;
        var active = _controller.ActiveProfile;

        _rebuildingList = true;
        try
        {
            Profiles.Clear();
            string currentOn = string.Join(", ", inventory.Displays.Where(d => d.IsActive).Select(d => d.FriendlyName));
            Profiles.Add(new ProfileListItem(
                CurrentLayoutId,
                Loc.T("Prof.CurrentLayout"),
                null,
                active is null ? Loc.T("Prof.CurrentUnsavedShort") : Loc.F("Prof.CurrentIsShort", active.Name),
                currentOn.Length == 0 ? "" : Loc.F("Prof.DescOn", currentOn),
                IsActive: false,
                IsCurrentLayout: true));

            foreach (var p in _controller.Profiles)
            {
                string on = p.EnableAllConnected
                    ? Loc.T("Prof.DescAll")
                    : Loc.F("Prof.DescOn", string.Join(", ", p.Displays.Where(d => d.Enabled).Select(d => d.Name)));
                Profiles.Add(new ProfileListItem(p.Id, p.Name, p.Hotkey, active?.Id == p.Id ? Loc.T("Tile.Active") : "", on, active?.Id == p.Id, false));
            }

            Selected = Profiles.FirstOrDefault(x => x.Id == selectedId) ?? Profiles[0];
        }
        finally
        {
            _rebuildingList = false;
        }
    }

    /// <summary>Refreshes computed texts after a language change (unsaved edits are kept).</summary>
    public void Rebuild()
    {
        RebuildList();
        foreach (var row in Rows)
        {
            row.RefreshTexts();
        }

        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var inventory = _controller.Inventory;
        if (IsCurrentLayout)
        {
            var active = _controller.ActiveProfile;
            StatusIsActive = active is not null;
            StatusText = active is null ? Loc.T("Prof.CurrentUnsaved") : Loc.F("Prof.CurrentIs", active.Name);
            LayoutChangedSinceApplied = false;
        }
        else if (SavedProfile is { } p)
        {
            bool matches = ProfileState.MatchesCurrent(p, inventory);
            StatusIsActive = matches;
            StatusText = Loc.T(matches ? "Prof.StatusActive" : "Prof.StatusInactive");
            LayoutChangedSinceApplied = !matches && !p.EnableAllConnected && _controller.Settings.LastAppliedProfileId == p.Id;
        }
        else
        {
            StatusText = "";
            LayoutChangedSinceApplied = false;
        }
    }

    // ------------------------------------------------------------------ draft editing

    /// <summary>Called by a row when the user changes it. Keeps exactly one main display among the displays that are on.</summary>
    internal void OnRowChanged(ProfileDisplayRowViewModel row, string property)
    {
        if (_loadingDraft)
        {
            return;
        }

        _loadingDraft = true; // the fix-ups below must not recurse
        try
        {
            if (property == nameof(ProfileDisplayRowViewModel.IsOn))
            {
                if (!row.IsOn && row.IsMain)
                {
                    row.IsMain = false;
                }

                if (!Rows.Any(r => r.IsOn && r.IsMain) && Rows.FirstOrDefault(r => r.IsOn) is { } first)
                {
                    first.IsMain = true;
                }
            }
            else if (property == nameof(ProfileDisplayRowViewModel.IsMain) && row.IsMain)
            {
                foreach (var other in Rows.Where(r => r != row))
                {
                    other.IsMain = false;
                }
            }
        }
        finally
        {
            _loadingDraft = false;
        }

        EditError = null;
        UpdateDirty();
    }

    internal void MakeMain(ProfileDisplayRowViewModel row)
    {
        row.IsOn = true;
        row.IsMain = true;
    }

    internal void RemoveRow(ProfileDisplayRowViewModel row)
    {
        bool wasMain = row.IsMain;
        Rows.Remove(row);
        if (wasMain && Rows.FirstOrDefault(r => r.IsOn) is { } first)
        {
            first.IsMain = true;
        }

        UpdateDirty();
    }

    private void UpdateDirty()
    {
        if (_loadingDraft || !HasSelection)
        {
            return;
        }

        IsDirty = Signature(BuildDraft(includeUntouched: false), includeNameAndHotkey: IsSavedProfile) != _savedSignature;
    }

    /// <summary>The profile as it is in the editor right now.</summary>
    private DisplayProfile BuildDraft(bool includeUntouched)
    {
        var displays = Rows
            .Where(r => includeUntouched || r.WasInProfile || r.IsOn)
            .Select(r => r.ToEntry())
            .ToList();
        var basis = SavedProfile ?? new DisplayProfile { Name = EditName.Trim() };
        return basis with
        {
            Name = EditName.Trim(),
            Hotkey = string.IsNullOrWhiteSpace(EditHotkey) ? null : EditHotkey.Trim(),
            Displays = basis.EnableAllConnected ? basis.Displays : displays,
        };
    }

    /// <summary>Text fingerprint of what matters to the user, used to detect unsaved changes.</summary>
    private static string Signature(DisplayProfile p, bool includeNameAndHotkey)
    {
        var ci = CultureInfo.InvariantCulture;
        var parts = p.Displays
            .Select(d => string.Join('|',
                DisplayKey.Compute(d.Identity),
                d.Enabled,
                d.Enabled && d.IsPrimary,
                d.Mode is { Width: > 0 } m ? string.Format(ci, "{0}x{1}@{2:0}", m.Width, m.Height, m.RefreshRateHz) : "auto"))
            .Order(StringComparer.Ordinal);
        string head = includeNameAndHotkey ? $"{p.Name}|{p.Hotkey}|" : "";
        return head + string.Join(';', parts);
    }

    // ------------------------------------------------------------------ commands

    /// <summary>Checks name, shortcut and displays. Returns the profile to save, or null (and sets <see cref="EditError"/>).</summary>
    private DisplayProfile? ValidateDraft(string? ownId)
    {
        string name = EditName.Trim();
        if (name.Length == 0)
        {
            EditError = Loc.T("Prof.NameEmpty");
            return null;
        }

        if (_controller.Profiles.Any(o => o.Id != ownId && string.Equals(o.Name, name, StringComparison.CurrentCultureIgnoreCase)))
        {
            EditError = Loc.T("Prof.NameTaken");
            return null;
        }

        string? hotkey = null;
        if (!string.IsNullOrWhiteSpace(EditHotkey))
        {
            hotkey = HotkeyGesture.Normalize(EditHotkey);
            if (hotkey is null)
            {
                EditError = Loc.T("Prof.HotkeyInvalid");
                return null;
            }

            var others = _controller.Profiles.Where(o => o.Id != ownId).Select(o => o.Hotkey).Append(_controller.Settings.RecoveryHotkey).Append(hotkey);
            if (HotkeyGesture.FindDuplicates(others).Count > 0)
            {
                EditError = Loc.F("Prof.HotkeyTaken", hotkey);
                return null;
            }
        }

        var draft = BuildDraft(includeUntouched: true);
        if (!draft.EnableAllConnected && !draft.Displays.Any(d => d.Enabled))
        {
            EditError = Loc.T("Prof.NeedOneOn");
            return null;
        }

        EditError = null;
        return draft with { Name = name, Hotkey = hotkey };
    }

    [RelayCommand]
    private void Save()
    {
        if (IsCurrentLayout)
        {
            SaveAsNew();
            return;
        }

        if (SavedProfile is not { } p || ValidateDraft(p.Id) is not { } draft)
        {
            return;
        }

        _controller.ReplaceProfile(draft);
        LoadDraft();
        _ui.ShowStatus(Loc.F("Prof.Saved", draft.Name));
    }

    [RelayCommand]
    private void SaveAsNew()
    {
        if (ValidateDraft(ownId: null) is not { } draft)
        {
            return;
        }

        var added = _controller.AddProfile(draft with { Id = Guid.NewGuid().ToString("N"), EnableAllConnected = false });
        IsDirty = false;
        Select(added.Id);
        _ui.ShowStatus(Loc.F("Prof.Created", added.Name));
    }

    [RelayCommand]
    private void Discard() => LoadDraft();

    [RelayCommand]
    private async Task ApplyAsync()
    {
        if (IsCurrentLayout)
        {
            if (!IsDirty)
            {
                _ui.ShowStatus(Loc.T("Prof.NothingToApply"));
                return;
            }

            var draft = BuildDraft(includeUntouched: true) with { Id = Guid.NewGuid().ToString("N"), Name = Loc.T("Prof.CurrentLayout") };
            if (!draft.Displays.Any(d => d.Enabled))
            {
                EditError = Loc.T("Prof.NeedOneOn");
                return;
            }

            await _ui.ApplyLayoutAsync(draft);
            LoadDraft();
            return;
        }

        if (SavedProfile is not { } p)
        {
            return;
        }

        if (IsDirty)
        {
            Save(); // "Apply" uses what is on screen
            if (IsDirty)
            {
                return; // validation failed, error is shown
            }
        }

        await _ui.ApplyProfileAsync(p.Id);
    }

    /// <summary>Copies how the displays are right now into the editor (the user still has to save).</summary>
    [RelayCommand]
    private void UseCurrentLayout()
    {
        _loadingDraft = true;
        try
        {
            foreach (var row in Rows)
            {
                row.CopyFromLive();
            }
        }
        finally
        {
            _loadingDraft = false;
        }

        UpdateDirty();
        _ui.ShowStatus(Loc.T("Prof.UsedCurrent"));
    }

    [RelayCommand]
    private void NewProfile()
    {
        Select(CurrentLayoutId);
        EditName = _controller.UniqueName(Loc.T("Prof.NewName"));
    }

    [RelayCommand]
    private void Duplicate()
    {
        if (SavedProfile is { } p)
        {
            Select(_controller.DuplicateProfile(p.Id).Id);
        }
    }

    [RelayCommand]
    private void Delete()
    {
        if (SavedProfile is not { } p || !_ui.Confirm(Loc.F("Prof.DeleteConfirm", p.Name), Loc.T("Prof.DeleteTitle")))
        {
            return;
        }

        IsDirty = false;
        _controller.DeleteProfile(p.Id);
        Select(CurrentLayoutId);
    }

    [RelayCommand]
    private void MoveUp() => Move(-1);

    [RelayCommand]
    private void MoveDown() => Move(1);

    private void Move(int delta)
    {
        if (SavedProfile is { } p)
        {
            _controller.MoveProfile(p.Id, delta);
            Select(p.Id);
        }
    }

    [RelayCommand]
    private void Export()
    {
        var dialog = new SaveFileDialog
        {
            Title = Loc.T("Prof.ExportTitle"),
            Filter = Loc.T("Prof.FileFilter"),
            FileName = $"display-switcher-profiles-{DateTime.Now:yyyy-MM-dd}.json",
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            ProfileStore.Export(dialog.FileName, _controller.Profiles);
            _ui.ShowStatus(Loc.F("Prof.Exported", _controller.Profiles.Count));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _ui.ShowError(Loc.F("Prof.ExportFailed", ex.Message));
        }
    }

    [RelayCommand]
    private void Import()
    {
        var dialog = new OpenFileDialog { Title = Loc.T("Prof.ImportTitle"), Filter = Loc.T("Prof.FileFilterAll") };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var imported = ProfileStore.Import(dialog.FileName);
            _controller.ImportProfiles(imported);
            _ui.ShowStatus(Loc.F("Prof.Imported", imported.Count));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            _ui.ShowError(Loc.F("Prof.ImportFailed", ex.Message));
        }
    }

    internal void Identify(ProfileDisplayRowViewModel row)
    {
        if (row.Live is { } live)
        {
            IdentifyService.Show(_controller.Inventory, live.Key);
        }
    }

    private void Select(string id) => Selected = Profiles.FirstOrDefault(x => x.Id == id) ?? Selected;
}

/// <param name="Badge">Short state shown next to the name ("Active", "Not saved"…).</param>
/// <param name="Description">Which displays are on.</param>
public sealed record ProfileListItem(string Id, string Name, string? Hotkey, string Badge, string Description, bool IsActive, bool IsCurrentLayout)
{
    public string HotkeyText => string.IsNullOrWhiteSpace(Hotkey) ? "" : Hotkey!;
}

/// <summary>One resolution / refresh rate choice. <see cref="Mode"/> null means "Windows chooses".</summary>
public sealed record ModeOption(string Label, SavedDisplayMode? Mode)
{
    public override string ToString() => Label;
}

/// <summary>One display in the profile editor: on/off, main display, resolution.</summary>
public sealed partial class ProfileDisplayRowViewModel : ObservableObject
{
    private readonly ProfilesViewModel _owner;
    private readonly ProfileDisplay _entry;

    public ProfileDisplayRowViewModel(ProfileDisplay entry, DisplayInfo? live, bool wasInProfile, ProfilesViewModel owner)
    {
        _entry = entry;
        _owner = owner;
        Live = live;
        WasInProfile = wasInProfile;
        _isOn = entry.Enabled;
        _isMain = entry.Enabled && entry.IsPrimary;
        ModeOptions = BuildModeOptions(entry.Mode, live);
        _selectedMode = ModeOptions[0];
    }

    public DisplayInfo? Live { get; }

    /// <summary>False for a connected display that the saved profile does not mention yet.</summary>
    public bool WasInProfile { get; }

    public bool IsConnected => Live is not null;
    public string Name => Live?.FriendlyName ?? _entry.Name;

    public string Subtitle
    {
        get
        {
            string state = Live is null ? Loc.T("Entry.NotConnected")
                : Live.IsActive ? Loc.T(Live.IsPrimary ? "Entry.NowOnMain" : "Entry.NowOn")
                : Loc.T("Entry.NowOff");
            string? connection = (Live?.Identity ?? _entry.Identity).Connection.ToDisplayString();
            return string.IsNullOrWhiteSpace(connection) ? state : $"{connection} · {state}";
        }
    }

    public IReadOnlyList<ModeOption> ModeOptions { get; private set; }

    [ObservableProperty] private bool _isOn;
    [ObservableProperty] private bool _isMain;
    [ObservableProperty] private ModeOption? _selectedMode;

    partial void OnIsOnChanged(bool value) => _owner.OnRowChanged(this, nameof(IsOn));

    partial void OnIsMainChanged(bool value) => _owner.OnRowChanged(this, nameof(IsMain));

    partial void OnSelectedModeChanged(ModeOption? value) => _owner.OnRowChanged(this, nameof(SelectedMode));

    [RelayCommand]
    private void MakeMain() => _owner.MakeMain(this);

    [RelayCommand]
    private void Remove() => _owner.RemoveRow(this);

    [RelayCommand]
    private void Identify() => _owner.Identify(this);

    public ProfileDisplay ToEntry() => _entry with
    {
        Identity = Live?.Identity ?? _entry.Identity,
        Name = Name,
        Enabled = IsOn,
        IsPrimary = IsOn && IsMain,
        Mode = SelectedMode?.Mode,
    };

    /// <summary>Sets on/off, main display and resolution to how the display is right now.</summary>
    public void CopyFromLive()
    {
        IsOn = Live?.IsActive == true;
        IsMain = Live?.IsPrimary == true;
        if (Live?.CurrentMode is { } current)
        {
            var options = ModeOptions.ToList();
            var same = options.FirstOrDefault(o => o.Mode is not null && ProfileState.SameResolution(o.Mode, current) && ProfileState.SameResolution(current, o.Mode));
            if (same is null)
            {
                same = new ModeOption(FormatMode(current.Width, current.Height, current.RefreshRateHz), current);
                options.Insert(0, same);
                ModeOptions = options;
                OnPropertyChanged(nameof(ModeOptions));
            }

            SelectedMode = same;
        }
    }

    public void RefreshTexts()
    {
        OnPropertyChanged(nameof(Subtitle));
        var selectedIndex = SelectedMode is null ? 0 : ModeOptions.ToList().IndexOf(SelectedMode);
        ModeOptions = ModeOptions.Select(o => o with { Label = o.Mode is { Width: > 0 } m ? FormatMode(m.Width, m.Height, m.RefreshRateHz) : Loc.T("Entry.Automatic") }).ToList();
        OnPropertyChanged(nameof(ModeOptions));
        SelectedMode = ModeOptions[Math.Max(0, selectedIndex)];
    }

    private static string FormatMode(int width, int height, double hz) => Loc.F("Entry.ModeOption", width, height, Math.Round(hz));

    /// <summary>
    /// Saved mode first (with its exact timing), then every resolution / refresh rate the display
    /// supports (Windows picks the timing), then "Automatic".
    /// </summary>
    private static IReadOnlyList<ModeOption> BuildModeOptions(SavedDisplayMode? saved, DisplayInfo? live)
    {
        var options = new List<ModeOption>();
        var automatic = new ModeOption(Loc.T("Entry.Automatic"), null);
        if (saved is { Width: > 0, Height: > 0 })
        {
            options.Add(new ModeOption(FormatMode(saved.Width, saved.Height, saved.RefreshRateHz), saved));
        }
        else
        {
            options.Add(automatic);
        }

        var basis = saved ?? live?.CurrentMode;
        var supported = (live?.SupportedModes ?? [])
            .Where(m => m.BitsPerPixel is 0 or >= 32 && m.RefreshHz > 1)
            .DistinctBy(m => (m.Width, m.Height, m.RefreshHz))
            .OrderByDescending(m => m.Width * m.Height)
            .ThenByDescending(m => m.RefreshHz);
        foreach (var m in supported)
        {
            if (saved is { Width: > 0 } && saved.Width == m.Width && saved.Height == m.Height && Math.Abs(saved.RefreshRateHz - m.RefreshHz) < 1)
            {
                continue;
            }

            options.Add(new ModeOption(FormatMode(m.Width, m.Height, m.RefreshHz), new SavedDisplayMode
            {
                Width = m.Width,
                Height = m.Height,
                PositionX = basis?.PositionX ?? 0,
                PositionY = basis?.PositionY ?? 0,
                Rotation = basis?.Rotation ?? 0,
                Scaling = basis?.Scaling ?? 0,
                RefreshNumerator = (uint)m.RefreshHz,
                RefreshDenominator = 1,
            }));
        }

        if (options[0] != automatic)
        {
            options.Add(automatic);
        }

        return options;
    }
}
