using DisplaySwitcher.Core.Models;

namespace DisplaySwitcher.Core.Edid;

/// <summary>
/// Lists the resolutions and refresh rates a display announces in its EDID: detailed timings
/// in the base block and in CTA-861 extensions, and the CTA video codes (VICs).
/// Windows only lists modes for a display that is on, so this is used for a display that is
/// off, for example a TV, to offer its refresh rates (such as 120 Hz) in the profile editor.
/// </summary>
public static class EdidModes
{
    // VIC -> (width, height, refresh). Progressive formats only; 64:27 variants share the pixel size.
    private static readonly Dictionary<int, (int W, int H, int Hz)> Vics = new()
    {
        [1] = (640, 480, 60), [2] = (720, 480, 60), [3] = (720, 480, 60), [4] = (1280, 720, 60),
        [16] = (1920, 1080, 60), [17] = (720, 576, 50), [18] = (720, 576, 50), [19] = (1280, 720, 50),
        [31] = (1920, 1080, 50), [32] = (1920, 1080, 24), [33] = (1920, 1080, 25), [34] = (1920, 1080, 30),
        [41] = (1280, 720, 100), [47] = (1280, 720, 120), [60] = (1280, 720, 24), [61] = (1280, 720, 25),
        [62] = (1280, 720, 30), [63] = (1920, 1080, 120), [64] = (1920, 1080, 100),
        [93] = (3840, 2160, 24), [94] = (3840, 2160, 25), [95] = (3840, 2160, 30), [96] = (3840, 2160, 50),
        [97] = (3840, 2160, 60), [98] = (4096, 2160, 24), [99] = (4096, 2160, 25), [100] = (4096, 2160, 30),
        [101] = (4096, 2160, 50), [102] = (4096, 2160, 60), [103] = (3840, 2160, 24), [104] = (3840, 2160, 25),
        [105] = (3840, 2160, 30), [106] = (3840, 2160, 50), [107] = (3840, 2160, 60), [111] = (1920, 1080, 48),
        [114] = (3840, 2160, 48), [115] = (4096, 2160, 48), [117] = (3840, 2160, 100), [118] = (3840, 2160, 120),
        [119] = (3840, 2160, 100), [120] = (3840, 2160, 120), [218] = (4096, 2160, 100), [219] = (4096, 2160, 120),
    };

    public static IReadOnlyList<DisplayModeInfo> Read(ReadOnlySpan<byte> edid)
    {
        var modes = new List<DisplayModeInfo>();
        if (edid.Length < 128)
        {
            return modes;
        }

        for (int offset = 54; offset <= 108; offset += 18)
        {
            AddDetailedTiming(edid.Slice(offset, 18), modes);
        }

        for (int block = 1; (block + 1) * 128 <= edid.Length; block++)
        {
            var ext = edid.Slice(block * 128, 128);
            if (ext[0] != 0x02)
            {
                continue; // not a CTA-861 extension
            }

            int dtdStart = ext[2];
            if (dtdStart is >= 4 and <= 127)
            {
                for (int i = 4; i < dtdStart;)
                {
                    int tag = ext[i] >> 5;
                    int length = ext[i] & 0x1F;
                    if (i + 1 + length > dtdStart)
                    {
                        break;
                    }

                    if (tag == 2)
                    {
                        foreach (byte b in ext.Slice(i + 1, length))
                        {
                            // Codes 129-192 carry the "native" flag in bit 7.
                            int vic = b is >= 129 and <= 192 ? b & 0x7F : b;
                            if (Vics.TryGetValue(vic, out var m))
                            {
                                modes.Add(new DisplayModeInfo(m.W, m.H, m.Hz, 32));
                            }
                        }
                    }

                    i += 1 + length;
                }

                for (int offset = dtdStart; offset + 18 <= 127; offset += 18)
                {
                    AddDetailedTiming(ext.Slice(offset, 18), modes);
                }
            }
        }

        return modes
            .DistinctBy(m => (m.Width, m.Height, m.RefreshHz))
            .OrderByDescending(m => (long)m.Width * m.Height)
            .ThenByDescending(m => m.RefreshHz)
            .ToList();
    }

    private static void AddDetailedTiming(ReadOnlySpan<byte> d, List<DisplayModeInfo> modes)
    {
        int pixelClock = (d[0] | (d[1] << 8)) * 10_000;
        if (pixelClock == 0 || (d[17] & 0x80) != 0)
        {
            return; // display descriptor, or interlaced
        }

        int hActive = d[2] | ((d[4] >> 4) << 8);
        int hBlank = d[3] | ((d[4] & 0x0F) << 8);
        int vActive = d[5] | ((d[7] >> 4) << 8);
        int vBlank = d[6] | ((d[7] & 0x0F) << 8);
        long total = (long)(hActive + hBlank) * (vActive + vBlank);
        if (hActive == 0 || vActive == 0 || total == 0)
        {
            return;
        }

        int hz = (int)Math.Round((double)pixelClock / total);
        if (hz > 1)
        {
            modes.Add(new DisplayModeInfo(hActive, vActive, hz, 32));
        }
    }
}
