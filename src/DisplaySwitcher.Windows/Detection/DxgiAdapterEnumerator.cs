using System.Runtime.InteropServices;
using DisplaySwitcher.Core.Hardware;
using DisplaySwitcher.Windows.Interop;

namespace DisplaySwitcher.Windows.Detection;

internal sealed record DxgiAdapter(
    string Description,
    uint VendorId,
    uint DeviceId,
    uint SubSysId,
    uint Revision,
    ulong DedicatedVideoMemory,
    ulong Luid,
    bool IsSoftware,
    string? DriverVersion);

/// <summary>Enumerates graphics adapters through DXGI (works for every WDDM driver).</summary>
internal static class DxgiAdapterEnumerator
{
    public static IReadOnlyList<DxgiAdapter> Enumerate(ICollection<string> warnings)
    {
        var result = new List<DxgiAdapter>();
        IDXGIFactory1? factory = null;
        try
        {
            var iid = DxgiNative.IID_IDXGIFactory1;
            int hr = DxgiNative.CreateDXGIFactory1(ref iid, out factory);
            if (hr < 0 || factory is null)
            {
                warnings.Add($"DXGI is not available (0x{hr:X8}); GPU details are limited.");
                return result;
            }

            for (uint i = 0; ; i++)
            {
                hr = factory.EnumAdapters1(i, out var adapter);
                if (hr == DxgiNative.DXGI_ERROR_NOT_FOUND || adapter is null)
                {
                    break;
                }

                try
                {
                    if (adapter.GetDesc1(out var desc) < 0)
                    {
                        continue;
                    }

                    string? driver = null;
                    var d3d10 = DxgiNative.IID_ID3D10Device;
                    if (adapter.CheckInterfaceSupport(ref d3d10, out long umd) >= 0)
                    {
                        driver = VendorNames.FormatDriverVersion(umd);
                    }

                    result.Add(new DxgiAdapter(
                        desc.Description?.Trim() ?? "Unknown adapter",
                        desc.VendorId,
                        desc.DeviceId,
                        desc.SubSysId,
                        desc.Revision,
                        desc.DedicatedVideoMemory,
                        desc.AdapterLuid.Value,
                        (desc.Flags & DxgiNative.DXGI_ADAPTER_FLAG_SOFTWARE) != 0,
                        driver));
                }
                finally
                {
                    Marshal.ReleaseComObject(adapter);
                }
            }
        }
        catch (Exception ex) when (ex is COMException or DllNotFoundException or EntryPointNotFoundException or InvalidCastException)
        {
            warnings.Add($"DXGI adapter enumeration failed: {ex.Message}");
        }
        finally
        {
            if (factory is not null)
            {
                Marshal.ReleaseComObject(factory);
            }
        }

        return result;
    }
}
