using System.Runtime;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace DisplaySwitcher.App.Services;

/// <summary>
/// Gives memory back to Windows while the app only sits in the tray.
///
/// After the window is closed or minimised, the managed heap is compacted once and the
/// process working set is trimmed. Nothing is lost: pages that are needed again are read
/// back in on demand. This is what keeps a tray app light; it is done only on those
/// events (never on a timer), so it costs nothing while the app is idle.
/// </summary>
internal static class MemoryTrimmer
{
    private static DispatcherOperation? _pending;

    /// <summary>Trims after the UI has finished tearing down (a short, low-priority delay).</summary>
    public static void TrimSoon(Dispatcher dispatcher)
    {
        if (_pending is { Status: DispatcherOperationStatus.Pending })
        {
            return;
        }

        _pending = dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(2));
            Trim();
        });
    }

    public static void Trim()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        SetProcessWorkingSetSize(CurrentProcessPseudoHandle, -1, -1);
    }

    /// <summary>GetCurrentProcess() pseudo-handle; it does not need to be closed.</summary>
    private static readonly IntPtr CurrentProcessPseudoHandle = new(-1);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetProcessWorkingSetSize(IntPtr process, nint minimumWorkingSetSize, nint maximumWorkingSetSize);
}
