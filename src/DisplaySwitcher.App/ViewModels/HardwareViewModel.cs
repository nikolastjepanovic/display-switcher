using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DisplaySwitcher.App.Services;
using DisplaySwitcher.Core.Diagnostics;
using DisplaySwitcher.Core.Localization;
using DisplaySwitcher.Core.Models;

namespace DisplaySwitcher.App.ViewModels;

public sealed partial class HardwareViewModel : ObservableObject
{
    private readonly DisplayController _controller;
    private readonly AppUi _ui;

    public HardwareViewModel(DisplayController controller, AppUi ui)
    {
        _controller = controller;
        _ui = ui;
        _controller.InventoryChanged += (_, _) => Rebuild();
    }

    public ObservableCollection<GpuViewModel> Gpus { get; } = [];
    public ObservableCollection<string> Warnings { get; } = [];

    [ObservableProperty] private string _summary = "";

    [RelayCommand]
    private Task RefreshAsync() => _controller.RefreshAsync();

    [RelayCommand]
    private void CopyReport() => _ui.CopyToClipboard(BuildReport(), Loc.T("Hw.ReportCopied"));

    public string BuildReport() =>
        DiagnosticReport.Build(_controller.Inventory, AppInfo.Version, $"{RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})");

    /// <summary>Rebuilds every computed text (also used after a language change).</summary>
    public void Rebuild()
    {
        var inv = _controller.Inventory;
        Gpus.Clear();
        foreach (var g in inv.Gpus)
        {
            Gpus.Add(new GpuViewModel(g));
        }

        Warnings.Clear();
        foreach (var w in inv.Warnings)
        {
            Warnings.Add(w);
        }

        int outputs = inv.DisplayGpus.Sum(g => g.MaxSimultaneousDisplays ?? 0);
        Summary = Loc.F("Hw.Summary", inv.Gpus.Count, inv.Displays.Count, inv.ActiveCount)
                  + (outputs > 0 ? Loc.F("Hw.SummaryCapacity", outputs) : "");
    }
}

public sealed class GpuViewModel(GpuInfo gpu)
{
    public string Name => gpu.Name;
    public bool HasPorts => !gpu.IsRenderOnly;

    public string InfoLine =>
        $"{gpu.Vendor}  ·  {Loc.T("Gpu.Driver")} {gpu.DriverVersion ?? Loc.T("Common.Unknown")}  ·  {gpu.VideoMemoryText}  ·  {gpu.PciIdText}";

    public string CapacityText => gpu.IsRenderOnly
        ? Loc.T("Gpu.RenderOnly")
        : Loc.F("Gpu.Capacity", gpu.MaxSimultaneousDisplays, gpu.Ports.Count, gpu.ConnectedPortCount, gpu.ActivePortCount);

    public IReadOnlyList<PortViewModel> Ports { get; } = gpu.Ports.Select(p => new PortViewModel(p)).ToList();
}

public sealed class PortViewModel(PortInfo port)
{
    public string Connection => port.Connection.ToDisplayString();
    public string Status => port.StatusText;
    public string Display => port.DisplayName ?? "—";
    public bool IsActive => port.IsActive;
    public bool IsConnected => port.IsConnected;
    public string TargetText => Loc.F("Port.Target", port.TargetId);
}
