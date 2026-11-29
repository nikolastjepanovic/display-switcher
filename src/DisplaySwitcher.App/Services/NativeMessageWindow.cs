using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using DisplaySwitcher.App.Interop;

namespace DisplaySwitcher.App.Services;

/// <summary>
/// Hidden top-level window that receives system broadcasts:
/// WM_DISPLAYCHANGE (topology / resolution changes), WM_DEVICECHANGE for monitor
/// interfaces (hot-plug, docks) and WM_HOTKEY for global shortcuts.
/// A message-only window would not receive WM_DISPLAYCHANGE, so a hidden normal window is used.
/// Change notifications are debounced so a burst of driver events triggers one refresh.
/// </summary>
public sealed class NativeMessageWindow : IDisposable
{
    private readonly HwndSource _source;
    private readonly DispatcherTimer _debounce;
    private IntPtr _deviceNotification;

    public NativeMessageWindow()
    {
        var parameters = new HwndSourceParameters("DisplaySwitcher.MessageWindow")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0, // WS_OVERLAPPED, never shown
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);

        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            DisplaysChanged?.Invoke(this, EventArgs.Empty);
        };

        RegisterMonitorNotifications();
    }

    public IntPtr Handle => _source.Handle;

    /// <summary>Raised (debounced, on the UI thread) when Windows reports a display or monitor change.</summary>
    public event EventHandler? DisplaysChanged;

    public event EventHandler<int>? HotkeyPressed;

    /// <summary>Raised immediately (not debounced) for every display or monitor notification.</summary>
    public event EventHandler? RawDisplayEvent;

    private void RestartDebounce()
    {
        _debounce.Stop();
        _debounce.Start();
    }

    private void RegisterMonitorNotifications()
    {
        var filter = new NativeMethods.DEV_BROADCAST_DEVICEINTERFACE
        {
            dbcc_size = Marshal.SizeOf<NativeMethods.DEV_BROADCAST_DEVICEINTERFACE>(),
            dbcc_devicetype = NativeMethods.DBT_DEVTYP_DEVICEINTERFACE,
            dbcc_classguid = NativeMethods.MonitorInterfaceGuid,
        };
        _deviceNotification = NativeMethods.RegisterDeviceNotification(Handle, ref filter, NativeMethods.DEVICE_NOTIFY_WINDOW_HANDLE);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case NativeMethods.WM_DISPLAYCHANGE:
                RawDisplayEvent?.Invoke(this, EventArgs.Empty);
                RestartDebounce();
                break;
            case NativeMethods.WM_DEVICECHANGE:
                int evt = wParam.ToInt32();
                if (evt is NativeMethods.DBT_DEVICEARRIVAL or NativeMethods.DBT_DEVICEREMOVECOMPLETE or NativeMethods.DBT_DEVNODES_CHANGED)
                {
                    RawDisplayEvent?.Invoke(this, EventArgs.Empty);
                    RestartDebounce();
                }

                break;
            case NativeMethods.WM_HOTKEY:
                HotkeyPressed?.Invoke(this, wParam.ToInt32());
                handled = true;
                break;
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        _debounce.Stop();
        if (_deviceNotification != IntPtr.Zero)
        {
            NativeMethods.UnregisterDeviceNotification(_deviceNotification);
            _deviceNotification = IntPtr.Zero;
        }

        _source.RemoveHook(WndProc);
        _source.Dispose();
    }
}
