using System.Runtime.InteropServices;

namespace Omnigrave;

/// <summary>Gives memory back to the device. .NET keeps what it once took, and a picture of the engine stays until .NET notices that nobody holds it.</summary>
public static class Spare
{
    static int _asked;

    /// <summary>After something large was read, built or left: a moment later, once for all who asked in that time.</summary>
    public static async void Soon()
    {
        var mine = Interlocked.Increment(ref _asked);
        await Task.Delay(700).ConfigureAwait(false);
        // Not while a coin is in the air, the first cards are dealt or an arena is on its way: this holds everything up for a moment.
        while (Screens.CoinFlip.Flying || Arenas.Backstage.Busy) await Task.Delay(1000).ConfigureAwait(false);
        if (mine != Volatile.Read(ref _asked)) return;
        // What the first round finds unused lets go of the engine's things; what those held goes in the second.
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
        try { Loose(); } catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
    }

    /// <summary>What the engine let go of stays with the app until the system's own store of memory is asked to hand it back.</summary>
    static unsafe void Loose()
    {
        if (OperatingSystem.IsWindows())
        {
            var how = stackalloc uint[2] { 1, 0 };
            HeapSetInformation(0, 3, how, 8);
            HeapCompact(GetProcessHeap(), 0);
        }
        else if (OperatingSystem.IsLinux()) malloc_trim(0);
        else if (OperatingSystem.IsIOS() || OperatingSystem.IsMacOS()) malloc_zone_pressure_relief(0, 0);
    }
    [DllImport("kernel32")] static extern IntPtr GetProcessHeap();
    [DllImport("kernel32")] static extern nuint HeapCompact(IntPtr heap, uint flags);
    [DllImport("kernel32")] static extern unsafe int HeapSetInformation(IntPtr heap, int kind, void* what, nuint size);
    [DllImport("libc")] static extern int malloc_trim(nuint keep);
    [DllImport("/usr/lib/libSystem.dylib")] static extern nuint malloc_zone_pressure_relief(IntPtr zone, nuint goal);
}
