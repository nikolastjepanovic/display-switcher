using DisplaySwitcher.Core.Localization;

namespace DisplaySwitcher.Core.Models;

/// <summary>
/// Physical or logical connection type of a display target, as reported by the
/// display driver through the Windows Display Configuration API.
/// </summary>
public enum ConnectionType
{
    Unknown = 0,
    Other,
    Vga,
    SVideo,
    Composite,
    Component,
    Dvi,
    Hdmi,
    /// <summary>Laptop or built-in panel (LVDS, eDP, or another internal link).</summary>
    Internal,
    DisplayPort,
    /// <summary>Embedded DisplayPort (eDP), normally a laptop panel.</summary>
    DisplayPortEmbedded,
    /// <summary>DisplayPort tunnelled over USB4 / USB-C / Thunderbolt.</summary>
    DisplayPortUsbTunnel,
    Udi,
    UdiEmbedded,
    Sdi,
    DJpn,
    SdtvDongle,
    Miracast,
    /// <summary>Indirect display over a wired link (for example DisplayLink USB docks).</summary>
    IndirectWired,
    /// <summary>Virtual display created by software (remote desktop, virtual display drivers).</summary>
    IndirectVirtual,
}

public static class ConnectionTypeExtensions
{
    public static string ToDisplayString(this ConnectionType type) => type switch
    {
        ConnectionType.Vga => "VGA",
        ConnectionType.SVideo => "S-Video",
        ConnectionType.Composite => "Composite",
        ConnectionType.Component => "Component",
        ConnectionType.Dvi => "DVI",
        ConnectionType.Hdmi => "HDMI",
        ConnectionType.Internal => Loc.T("Conn.Internal"),
        ConnectionType.DisplayPort => "DisplayPort",
        ConnectionType.DisplayPortEmbedded => Loc.T("Conn.Edp"),
        ConnectionType.DisplayPortUsbTunnel => Loc.T("Conn.UsbC"),
        ConnectionType.Udi => "UDI",
        ConnectionType.UdiEmbedded => Loc.T("Conn.UdiEmbedded"),
        ConnectionType.Sdi => "SDI",
        ConnectionType.DJpn => "D-Jpn",
        ConnectionType.SdtvDongle => Loc.T("Conn.SdtvDongle"),
        ConnectionType.Miracast => Loc.T("Conn.Miracast"),
        ConnectionType.IndirectWired => Loc.T("Conn.Indirect"),
        ConnectionType.IndirectVirtual => Loc.T("Conn.Virtual"),
        ConnectionType.Other => Loc.T("Conn.Other"),
        _ => Loc.T("Conn.Unknown"),
    };

    /// <summary>True for panels that are part of the device itself (laptop screens).</summary>
    public static bool IsBuiltIn(this ConnectionType type) =>
        type is ConnectionType.Internal or ConnectionType.DisplayPortEmbedded or ConnectionType.UdiEmbedded;
}
