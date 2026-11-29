using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DisplaySwitcher.App.Services;
using DisplaySwitcher.Core.Localization;
using DisplaySwitcher.Core.Models;

namespace DisplaySwitcher.App.ViewModels;

public sealed partial class DashboardViewModel : ObservableObject
{
    private const double CanvasWidth = 560;
    private const double CanvasHeight = 180;

    private readonly DisplayController _controller;
    private readonly AppUi _ui;

    public DashboardViewModel(DisplayController controller, AppUi ui)
    {
        _controller = controller;
        _ui = ui;
        _lastDetectedText = Loc.T("Dash.Detecting");
        _controller.InventoryChanged += (_, _) => Rebuild();
        _controller.ProfilesChanged += (_, _) => RebuildProfiles();
        _controller.SettingsChanged += (_, _) => RebuildProfiles();
        _controller.BusyChanged += (_, busy) => IsBusy = busy;
    }

    public ObservableCollection<DisplayCardViewModel> Displays { get; } = [];
    public ObservableCollection<LayoutItemViewModel> LayoutItems { get; } = [];
    public ObservableCollection<ProfileTileViewModel> QuickProfiles { get; } = [];

    [ObservableProperty] private int _gpuCount;
    [ObservableProperty] private int _displayCount;
    [ObservableProperty] private int _activeCount;
    [ObservableProperty] private string _currentProfileName = "—";
    [ObservableProperty] private string _topologyText = "";
    [ObservableProperty] private string _lastDetectedText;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _hasProfiles = true;

    [RelayCommand]
    private Task RefreshAsync() => _controller.RefreshAsync();

    [RelayCommand]
    private void IdentifyAll() => IdentifyService.Show(_controller.Inventory);

    [RelayCommand]
    private Task EnableAllAsync() => _controller.EnableAllAsync();

    /// <summary>Rebuilds every computed text (also used after a language change).</summary>
    public void Rebuild()
    {
        var inv = _controller.Inventory;
        GpuCount = inv.DisplayGpus.Count();
        DisplayCount = inv.Displays.Count;
        ActiveCount = inv.ActiveCount;
        LastDetectedText = Loc.F("Dash.LastChecked", inv.DetectedAt.ToLocalTime().ToString("t", Loc.Instance.Culture));

        var active = inv.Displays.Where(d => d.IsActive).ToList();
        TopologyText = active.Count switch
        {
            0 => Loc.T("Dash.NoActive"),
            1 => Loc.T("Dash.Single"),
            _ => active.Select(d => d.CurrentMode).OfType<SavedDisplayMode>().GroupBy(m => (m.PositionX, m.PositionY)).Count() < active.Count
                ? Loc.F("Dash.Duplicated", active.Count)
                : Loc.F("Dash.Extended", active.Count),
        };

        Displays.Clear();
        for (int i = 0; i < inv.Displays.Count; i++)
        {
            Displays.Add(new DisplayCardViewModel(inv.Displays[i], i + 1, _controller, _ui));
        }

        BuildLayout(inv);
        RebuildProfiles();
    }

    private void BuildLayout(DisplayInventory inv)
    {
        LayoutItems.Clear();
        var active = inv.Displays.Select((d, i) => (Display: d, Number: i + 1)).Where(x => x.Display.CurrentMode is not null).ToList();
        if (active.Count == 0)
        {
            return;
        }

        int minX = active.Min(a => a.Display.CurrentMode!.PositionX);
        int minY = active.Min(a => a.Display.CurrentMode!.PositionY);
        int maxX = active.Max(a => a.Display.CurrentMode!.PositionX + a.Display.CurrentMode!.Width);
        int maxY = active.Max(a => a.Display.CurrentMode!.PositionY + a.Display.CurrentMode!.Height);
        double scale = Math.Min(CanvasWidth / Math.Max(1, maxX - minX), CanvasHeight / Math.Max(1, maxY - minY));
        double offsetX = (CanvasWidth - ((maxX - minX) * scale)) / 2;
        double offsetY = (CanvasHeight - ((maxY - minY) * scale)) / 2;

        foreach (var (d, number) in active)
        {
            var m = d.CurrentMode!;
            LayoutItems.Add(new LayoutItemViewModel(
                number,
                d.FriendlyName,
                $"{m.Width}×{m.Height}",
                d.IsPrimary,
                offsetX + ((m.PositionX - minX) * scale) + 2,
                offsetY + ((m.PositionY - minY) * scale) + 2,
                Math.Max(24, (m.Width * scale) - 4),
                Math.Max(18, (m.Height * scale) - 4)));
        }
    }

    private void RebuildProfiles()
    {
        QuickProfiles.Clear();

        // "Current profile" is the saved profile that matches the displays right now,
        // not simply the one applied last (the user may have changed things since).
        var active = _controller.ActiveProfile;
        foreach (var p in _controller.Profiles.Take(6))
        {
            QuickProfiles.Add(new ProfileTileViewModel(p.Id, p.Name, p.Hotkey, p.Id == active?.Id, _ui));
        }

        CurrentProfileName = active?.Name ?? Loc.T("Dash.CustomLayout");
        HasProfiles = _controller.Profiles.Count > 0;
    }
}

public sealed partial class DisplayCardViewModel : ObservableObject
{
    private readonly DisplayController _controller;
    private readonly AppUi _ui;
    private bool _suppressToggle;

    public DisplayCardViewModel(DisplayInfo display, int number, DisplayController controller, AppUi ui)
    {
        Display = display;
        Number = number;
        _controller = controller;
        _ui = ui;
        _isOn = display.IsActive;
    }

    public DisplayInfo Display { get; }
    public int Number { get; }
    public string Key => Display.Key;
    public string Name => Display.FriendlyName;
    public bool IsActive => Display.IsActive;
    public bool IsPrimary => Display.IsPrimary;
    public bool CanSetPrimary => Display.IsActive && !Display.IsPrimary;

    public string Subtitle => string.Join(" · ", new[]
    {
        Display.Manufacturer,
        Display.Identity.Connection.ToDisplayString(),
    }.Where(s => !string.IsNullOrWhiteSpace(s)));

    public string ModeText => Display.IsActive
        ? $"{Display.ResolutionText}  ·  {Display.RefreshText}"
        : Display.NativeResolution is { } n ? Loc.F("Card.OffNative", n.Width, n.Height) : Loc.T("Card.Off");

    public string SwitchText => IsOn ? Loc.T("Card.On") : Loc.T("Card.Off");

    public IReadOnlyList<KeyValuePair<string, string>> Details => DisplayDetails.Build(Display);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SwitchText))]
    private bool _isOn;

    [ObservableProperty] private bool _showDetails;

    partial void OnIsOnChanged(bool value)
    {
        if (!_suppressToggle && value != Display.IsActive)
        {
            _ = ToggleAsync(value);
        }
    }

    private async Task ToggleAsync(bool on)
    {
        var result = await _controller.SetDisplayEnabledAsync(Key, on);
        if (!result.Success)
        {
            // Snap the switch back; the inventory refresh rebuilds the cards anyway.
            _suppressToggle = true;
            IsOn = Display.IsActive;
            _suppressToggle = false;
        }
    }

    [RelayCommand]
    private Task SetPrimaryAsync() => _controller.SetPrimaryAsync(Key);

    [RelayCommand]
    private void Identify() => IdentifyService.Show(_controller.Inventory, Key);

    [RelayCommand]
    private void ToggleDetails() => ShowDetails = !ShowDetails;

    [RelayCommand]
    private void CopyDetails() => _ui.CopyToClipboard(string.Join(Environment.NewLine, Details.Select(d => $"{d.Key}: {d.Value}")));
}

public sealed record LayoutItemViewModel(int Number, string Name, string Resolution, bool IsPrimary, double Left, double Top, double Width, double Height);

public sealed partial class ProfileTileViewModel(string id, string name, string? hotkey, bool isCurrent, AppUi ui) : ObservableObject
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public bool IsCurrent { get; } = isCurrent;

    public string Hint => IsCurrent ? Loc.T("Tile.Active")
        : string.IsNullOrWhiteSpace(hotkey) ? Loc.T("Tile.NoShortcut") : hotkey!;

    [RelayCommand]
    private Task ApplyAsync() => ui.ApplyProfileAsync(Id);
}

/// <summary>Builds the "Details" list shown on a display card.</summary>
public static class DisplayDetails
{
    public static IReadOnlyList<KeyValuePair<string, string>> Build(DisplayInfo d)
    {
        var id = d.Identity;
        var ci = CultureInfo.InvariantCulture;
        var list = new List<KeyValuePair<string, string>>();
        void Add(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                list.Add(new(Loc.T(key), value));
            }
        }

        Add("Det.Name", d.FriendlyName);
        Add("Det.Manufacturer", d.Manufacturer);
        Add("Det.Model", d.Model);
        Add("Det.EdidId", id.HasEdidIds ? $"{id.EdidManufacturerId}{id.EdidProductCode:X4}" : Loc.T("Det.NotAvailable"));
        Add("Det.Serial", Loc.T(id.HasSerial ? "Det.SerialPresent" : "Det.SerialMissing"));
        Add("Det.Connection", id.Connection.ToDisplayString());
        Add("Det.Gpu", d.AdapterName);
        Add("Det.Status", d.IsActive ? Loc.T(d.IsPrimary ? "Det.StatusActiveMain" : "Det.StatusActive") : Loc.T("Card.ConnectedOff"));
        if (d.CurrentMode is { } m)
        {
            Add("Det.Resolution", $"{m.Width} × {m.Height}");
            Add("Det.Refresh", d.RefreshText);
            Add("Det.Position", $"{m.PositionX}, {m.PositionY}");
            Add("Det.Orientation", Loc.T(m.Rotation switch
            {
                2 => "Orient.Portrait",
                3 => "Orient.LandscapeFlipped",
                4 => "Orient.PortraitFlipped",
                _ => "Orient.Landscape",
            }));
        }

        Add("Det.Native", d.NativeResolution is { } n ? $"{n.Width} × {n.Height}{(d.NativeRefreshHz is { } hz ? string.Format(ci, " @ {0:0.##} Hz", hz) : "")}" : null);
        Add("Det.MaxRefresh", d.EdidMaxRefreshHz is { } max ? $"{max} Hz" : null);
        Add("Det.Hdr", d.Hdr.ToDisplayString());
        Add("Det.Size", d.PhysicalSizeCm is { } s
            ? string.Format(ci, "{0} × {1} cm ({2:0.#}\")", s.WidthCm, s.HeightCm, Math.Sqrt((s.WidthCm * s.WidthCm) + (s.HeightCm * s.HeightCm)) / 2.54)
            : null);
        Add("Det.Year", d.ManufactureYear?.ToString(ci));
        Add("Det.WindowsDevice", d.GdiDeviceName);
        Add("Det.TargetId", id.TargetId.ToString(ci));
        Add("Det.Modes", d.SupportedModes.Count > 0
            ? string.Join(", ", d.SupportedModes.GroupBy(x => (x.Width, x.Height)).Take(6)
                .Select(g => $"{g.Key.Width}×{g.Key.Height} ({string.Join("/", g.Select(x => x.RefreshHz).Distinct().OrderByDescending(x => x))} Hz)"))
            : null);
        Add("Det.Identifier", d.Key);
        return list;
    }
}
