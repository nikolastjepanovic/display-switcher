using DisplaySwitcher.Core.Edid;
using DisplaySwitcher.Core.Identification;
using Microsoft.Win32;

namespace DisplaySwitcher.Windows.Detection;

/// <summary>
/// Reads the EDID Windows cached for a monitor from
/// HKLM\SYSTEM\CurrentControlSet\Enum\DISPLAY\&lt;id&gt;\&lt;instance&gt;\Device Parameters\EDID.
/// Read-only and works without administrator rights. Nothing is ever written.
/// </summary>
internal static class EdidRegistryReader
{
    public static EdidInfo? TryRead(string? monitorDevicePath)
    {
        string? instance = DisplayKey.MonitorInstanceFromPath(monitorDevicePath);
        if (instance is null)
        {
            return null;
        }

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\{instance}\Device Parameters", writable: false);
            if (key?.GetValue("EDID") is byte[] edid && EdidParser.TryParse(edid, out var info))
            {
                return info;
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            // Some locked-down systems block this key. EDID is optional; identification falls back.
        }

        return null;
    }
}
