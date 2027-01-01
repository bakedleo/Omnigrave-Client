using System.Security.Cryptography;
using System.Text;
using Godot;

namespace Omnigrave;

/// <summary>
/// The server is away while this PC can run duels itself (<see cref="LocalDuels"/>): who is signed in, the games and the decks are then as they were
/// last heard, and new bot lobbies open here. It ends by itself as soon as the server answers again.
/// </summary>
public static class Outage
{
    public static bool On { get; private set; }
    /// <summary>It began or ended.</summary>
    public static event Action? Changed;

    static readonly string Root = ProjectSettings.GlobalizePath("user://away");
    static readonly Dictionary<string, string> Had = [];
    static double _down, _wait;
    static bool _asks;

    /// <summary>No answer, or only from what stands before the server.</summary>
    public static bool Is(ApiError e) => e.Status is 0 or 502 or 503 or 504 or (>= 520 and <= 527);

    /// <summary>Once a frame.</summary>
    public static void Pump(double delta)
    {
        if (!LocalDuels.Can) return;
        if (!Session.In || !LocalDuels.Installed) { _down = 0; if (On) Set(false); return; }
        if (!On) { _down = Play.Server.Open ? 0 : _down + delta; if (_down < 3) return; }
        if (_asks || (_wait -= delta) > 0) return;
        _wait = On ? 8 : 4;
        // Nobody was signed in yet when it began at the start of the app.
        if (On) _ = LocalDuels.Want();
        Look();
    }

    static async void Look()
    {
        _asks = true;
        var there = await Api.Reach();
        _asks = false;
        if (there == On && Session.In && (there || !Play.Server.Open)) Set(!there);
    }

    /// <summary>The app starts without the server.</summary>
    internal static void Begin() { if (!On) Set(true); }

    static async void Set(bool on)
    {
        On = on; _down = 0; _wait = 8;
        GD.Print($"{DateTime.UtcNow:HH:mm:ss} the server is {(on ? "away" : "back")}");
        if (on) { Fit(); _ = LocalDuels.Want(); }
        else if (Session.In)
        {
            Gate.Open();
            Play.Server.Wake();
            try { await Session.Refresh(); } catch (ApiError) { }
            _ = LocalDuels.Deliver();
        }
        Changed?.Invoke();
    }

    /// <summary>Duels here need the cards and layouts of the version that is here.</summary>
    static void Fit() => Session.Fit(LocalDuels.VersionOf);

    // ---- what the server said last ----
    static bool Keeps(string method, string path) => LocalDuels.Can && method == "GET" && path is "/api/v1/info" or "/api/v1/me" or "/api/v1/games" or "/api/v1/decks" or "/api/v1/decks/backs"
        || method == "GET" && (path.StartsWith("/api/v1/me/results?") || path.StartsWith("/api/v1/me/bots/"));
    static string At(string path) => Path.Combine(Root, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Api.Server + path)))[..24] + ".json");

    public static void Keep(string method, string path, byte[] bytes)
    {
        if (!LocalDuels.Can || Api.Token is null || !Keeps(method, path)) return;
        var mark = Convert.ToHexString(SHA256.HashData(bytes));
        if (Had.GetValueOrDefault(path) == mark) return;
        Had[path] = mark;
        _ = Task.Run(() => Files.Save(At(path), bytes));
    }

    /// <summary>The last answer, when the server has none now.</summary>
    public static byte[]? Kept(string method, string path)
    {
        if (!LocalDuels.Installed || Api.Token is null || !Keeps(method, path) || At(path) is not { } file || !File.Exists(file)) return null;
        try { return File.ReadAllBytes(file); } catch (IOException) { return null; }
    }

    /// <summary>Nobody is signed in any more.</summary>
    public static void Forget()
    {
        Had.Clear();
        try { if (Directory.Exists(Root)) Directory.Delete(Root, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
