using System.Globalization;
using System.Text;
using DisplaySwitcher.Core.Models;

namespace DisplaySwitcher.Core.Diagnostics;

/// <summary>
/// Plain-text hardware report users can paste into a GitHub issue or the compatibility
/// matrix. Serial numbers are masked.
/// </summary>
public static class DiagnosticReport
{
    public static string Build(DisplayInventory inventory, string appVersion, string osDescription)
    {
        var sb = new StringBuilder();
        var ci = CultureInfo.InvariantCulture;
        sb.AppendLine("Display Switcher diagnostic report");
        sb.AppendLine(ci, $"App version: {appVersion}");
        sb.AppendLine(ci, $"OS: {osDescription}");
        sb.AppendLine(ci, $"Detected: {inventory.DetectedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();

        sb.AppendLine(ci, $"GPUs ({inventory.Gpus.Count})");
        foreach (var g in inventory.Gpus)
        {
            sb.AppendLine(ci, $"- {g.Name} [{g.Vendor}, {g.PciIdText}] driver {g.DriverVersion ?? "unknown"}, VRAM {g.VideoMemoryText}");
            if (g.IsRenderOnly)
            {
                sb.AppendLine("    render-only (no display outputs)");
                continue;
            }

            sb.AppendLine(ci, $"    max simultaneous displays: {g.MaxSimultaneousDisplays?.ToString(ci) ?? "?"}, outputs reported: {g.Ports.Count}");
            foreach (var p in g.Ports)
            {
                sb.AppendLine(ci, $"    target {p.TargetId}: {p.Connection.ToDisplayString()} - {p.StatusText}{(p.DisplayName is null ? "" : $" ({p.DisplayName})")}");
            }
        }

        sb.AppendLine();
        sb.AppendLine(ci, $"Displays ({inventory.Displays.Count}, {inventory.ActiveCount} active)");
        foreach (var d in inventory.Displays)
        {
            var id = d.Identity;
            sb.AppendLine(ci, $"- {d.FriendlyName} ({d.Manufacturer ?? "?"}) via {id.Connection.ToDisplayString()}");
            sb.AppendLine(ci, $"    state: {(d.IsActive ? "active" : "connected, off")}{(d.IsPrimary ? ", primary" : "")}");
            sb.AppendLine(ci, $"    mode: {d.ResolutionText} @ {d.RefreshText}, native {(d.NativeResolution is { } n ? $"{n.Width} × {n.Height}" : "?")}, HDR {d.Hdr.ToDisplayString()}");
            sb.AppendLine(ci, $"    edid: {id.EdidManufacturerId ?? "?"}-{id.EdidProductCode?.ToString("X4", ci) ?? "?"} serial {(id.HasSerial ? "present" : "missing")}, max {d.EdidMaxRefreshHz?.ToString(ci) ?? "?"} Hz");
            sb.AppendLine(ci, $"    key: {MaskKey(d.Key)}");
        }

        if (inventory.Warnings.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Warnings");
            foreach (var w in inventory.Warnings)
            {
                sb.AppendLine(ci, $"- {w}");
            }
        }

        return sb.ToString();
    }

    private static string MaskKey(string key)
    {
        int sn = key.IndexOf("-sn:", StringComparison.Ordinal);
        return sn < 0 ? key : key[..(sn + 4)] + "****";
    }
}
