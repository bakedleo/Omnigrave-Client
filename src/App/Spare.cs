using Godot;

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
        if (mine != Volatile.Read(ref _asked)) return;
        // What the first round finds unused lets go of the engine's things; what those held goes in the second.
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
    }
}
