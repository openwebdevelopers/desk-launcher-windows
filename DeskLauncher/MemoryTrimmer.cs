using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace DeskLauncher;

/// <summary>
/// DeskLauncher sits idle most of the time, so after startup and then periodically it compacts the
/// managed heap and returns unused pages to Windows. Without this the working set stays at the
/// startup peak (JIT, WPF resource loading, shell icon extraction) for the whole session.
/// </summary>
public static class MemoryTrimmer
{
    [DllImport("kernel32.dll")]
    static extern bool K32EmptyWorkingSet(IntPtr process);

    static DispatcherTimer? _timer;

    public static void Start()
    {
        if (_timer != null) return;
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(8) };
        _timer.Tick += (_, _) =>
        {
            Trim();
            _timer!.Interval = TimeSpan.FromMinutes(2); // first pass shortly after startup, then rarely
        };
        _timer.Start();
    }

    public static void Trim()
    {
        try
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
            K32EmptyWorkingSet(Process.GetCurrentProcess().Handle); // pages come back on demand
        }
        catch { /* best effort */ }
    }
}
