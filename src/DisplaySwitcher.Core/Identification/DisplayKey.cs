using System.Security.Cryptography;
using System.Text;
using DisplaySwitcher.Core.Models;

namespace DisplaySwitcher.Core.Identification;

/// <summary>
/// Builds the stable key used to remember a display between sessions.
///
/// Strategy (most to least stable):
///   1. EDID manufacturer + product + serial  → survives port changes and GPU swaps.
///   2. EDID manufacturer + product + monitor device instance → stable per connector.
///      Used when the display has no serial (very common on TVs) or two identical monitors.
///   3. Adapter device path + target ID → last resort for displays without EDID.
/// </summary>
public static class DisplayKey
{
    public static string Compute(DisplayIdentity id)
    {
        if (id.HasEdidIds && id.HasSerial)
        {
            string serial = !string.IsNullOrWhiteSpace(id.EdidSerialString)
                ? id.EdidSerialString!.Trim()
                : id.EdidSerialNumber!.Value.ToString("X8");
            return $"edid:{id.EdidManufacturerId}-{id.EdidProductCode:X4}-sn:{Sanitize(serial)}";
        }

        string? instance = MonitorInstanceFromPath(id.MonitorDevicePath);
        if (id.HasEdidIds && instance is not null)
        {
            return $"edid:{id.EdidManufacturerId}-{id.EdidProductCode:X4}-at:{ShortHash(instance)}";
        }

        if (instance is not null)
        {
            return $"dev:{ShortHash(instance)}";
        }

        return $"target:{ShortHash(id.AdapterDevicePath ?? "unknown")}-{id.TargetId}";
    }

    /// <summary>
    /// Extracts "DISPLAY\GSM5B09\5&amp;2b2c1e7&amp;0&amp;UID4352" from
    /// "\\?\DISPLAY#GSM5B09#5&amp;2b2c1e7&amp;0&amp;UID4352#{e6f07b5f-...}".
    /// </summary>
    public static string? MonitorInstanceFromPath(string? monitorDevicePath)
    {
        if (string.IsNullOrWhiteSpace(monitorDevicePath))
        {
            return null;
        }

        string path = monitorDevicePath;
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            path = path[4..];
        }

        string[] parts = path.Split('#');
        if (parts.Length < 3)
        {
            return null;
        }

        return $"{parts[0]}\\{parts[1]}\\{parts[2]}".ToUpperInvariant();
    }

    private static string Sanitize(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (char c in value)
        {
            sb.Append(char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_');
        }

        return sb.ToString();
    }

    private static string ShortHash(string value)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(value.ToUpperInvariant()));
        return Convert.ToHexString(hash, 0, 6).ToLowerInvariant();
    }
}
