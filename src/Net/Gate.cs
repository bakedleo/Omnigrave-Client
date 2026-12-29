using System.Collections.Concurrent;

namespace Omnigrave;

/// <summary>
/// Keeps the app from asking the server the same thing over and over. What failed waits before it is asked again, longer each time;
/// until then the last answer stands. What is asked too often, though it works, is slowed down.
/// </summary>
static class Gate
{
    sealed class Past { public int Failed; public long Until; public ApiError? No; public readonly Queue<long> Times = []; }
    static readonly ConcurrentDictionary<string, Past> All = new();
    static long Now => Environment.TickCount64;

    /// <summary>After a sleep or another sign-in everything may be asked at once.</summary>
    public static void Open() => All.Clear();

    /// <summary>Comes back when the question may be sent, or throws what the server said last time.</summary>
    public static async Task Pass(string key, bool atOnce = false)
    {
        if (All.Count > 4000) foreach (var (k, p) in All) if (p.Until < Now) All.TryRemove(k, out _);
        var past = All.GetOrAdd(key, _ => new());
        if (past.No is { } no && past.Until > Now)
        {
            // Whoever asks in a circle gets round once a second.
            if (!atOnce) await Task.Delay((int)Math.Clamp(past.Until - Now, 1, 1000));
            throw new ApiError(no.Code, no.Message, no.Status);
        }
        bool often;
        lock (past.Times)
        {
            while (past.Times.Count > 0 && past.Times.Peek() < Now - 10_000) past.Times.Dequeue();
            past.Times.Enqueue(Now);
            often = past.Times.Count > 20;
        }
        if (often) await Task.Delay(1000);
    }

    public static void Worked(string key) { if (All.TryGetValue(key, out var past)) { past.Failed = 0; past.No = null; } }

    /// <summary>`reads`: it only asks and changes nothing. What a person sends may be sent again sooner.</summary>
    public static void Refused(string key, ApiError no, bool reads)
    {
        var past = All.GetOrAdd(key, _ => new());
        // What the server understood and refused won't be better a moment later.
        double first = no.Status is >= 400 and < 500 and not (408 or 429) && reads ? 15 : 2;
        past.Until = Now + (long)(1000 * Math.Min(reads ? 300 : 15, first * Math.Pow(2, Math.Min(10, past.Failed++))));
        past.No = no;
    }
}

/// <summary>Things a page asks the server once each. After a failure they come due again, later each time.</summary>
sealed class Once
{
    readonly Dictionary<string, (int Failed, long Next)> _all = [];
    public bool Due(string key)
    {
        if (_all.TryGetValue(key, out var a) && a.Next > Environment.TickCount64) return false;
        _all[key] = (a.Failed, long.MaxValue);
        return true;
    }
    public void Failed(string key) { var n = _all.GetValueOrDefault(key).Failed; _all[key] = (n + 1, Environment.TickCount64 + (long)(15_000 * Math.Pow(2, Math.Min(5, n)))); }
}
