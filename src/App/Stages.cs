using Godot;

namespace Omnigrave;

/// <summary>Tells in the log where the time before a duel goes: one line for each step, in milliseconds since the last one of the same kind began.</summary>
static class Stages
{
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> Began = new();
    public static void Begin(string what) => Began[what] = System.Diagnostics.Stopwatch.GetTimestamp();
    public static void Tell(string what, string step)
    {
        if (Began.TryGetValue(what, out var at)) GD.Print($"{what}: {step} after {System.Diagnostics.Stopwatch.GetElapsedTime(at).TotalMilliseconds:0} ms");
    }
}
