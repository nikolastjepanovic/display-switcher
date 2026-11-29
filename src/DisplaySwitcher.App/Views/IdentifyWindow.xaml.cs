using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using DisplaySwitcher.App.Interop;
using DisplaySwitcher.Core.Models;

namespace DisplaySwitcher.App.Views;

/// <summary>Big number overlay placed in the centre of one display (positioned in physical pixels).</summary>
public partial class IdentifyWindow : Window
{
    private readonly DisplayInfo _display;

    public IdentifyWindow(int number, DisplayInfo display)
    {
        InitializeComponent();
        _display = display;
        NumberText.Text = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        NameText.Text = display.FriendlyName;
        ModeText.Text = $"{display.ResolutionText}  ·  {display.RefreshText}";

        SourceInitialized += (_, _) => PlaceOnDisplay();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            Close();
        };
        timer.Start();
        MouseDown += (_, _) => Close();
    }

    private void PlaceOnDisplay()
    {
        if (_display.CurrentMode is not { } m)
        {
            return;
        }

        var hwnd = new WindowInteropHelper(this).Handle;
        // Desktop coordinates from the Display Configuration API are physical pixels,
        // so the window is placed with SetWindowPos rather than WPF's DPI-scaled Left/Top.
        double scale = Math.Clamp(m.Height / 1080.0, 1.0, 2.5);
        int w = (int)(300 * scale);
        int h = (int)(220 * scale);
        int x = m.PositionX + ((m.Width - w) / 2);
        int y = m.PositionY + ((m.Height - h) / 2);
        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h, NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }
}
