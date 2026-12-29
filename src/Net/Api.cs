using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Godot;

namespace Omnigrave;

/// <summary>What the server said no to. `Code` is for programs, `Message` for people.</summary>
public sealed class ApiError(string code, string text, int status) : Exception(text)
{
    public string Code => code;
    public int Status => status;
}

/// <summary>The Omnigrave server. Await these from the screen's own thread: they come back on it.</summary>
public static class Api
{
    /// <summary>The live server. For development OMNIGRAVE_SERVER names another one.</summary>
    public static readonly string Server = (OS.GetEnvironment("OMNIGRAVE_SERVER") is { Length: > 0 } other ? other : "https://omnigrave.com").TrimEnd('/');
    static System.Net.Http.HttpClient Http = Client();
    static System.Net.Http.HttpClient Client() => new(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, PooledConnectionLifetime = TimeSpan.FromMinutes(5), UseCookies = false }) { Timeout = TimeSpan.FromSeconds(60) };
    static CancellationTokenSource _awake = new();
    static DateTime _back;
    /// <summary>After a sleep: kept connections are dead and what was asked over them gets no answer any more. Asks that change nothing are sent again.</summary>
    public static void Fresh() { Gate.Open(); _back = DateTime.UtcNow; Http = Client(); var old = _awake; _awake = new(); old.Cancel(); }
    public static string? Token { get; private set; }

    /// <summary>GET /api/v1 + path. Throws <see cref="ApiError"/>.</summary>
    public static Task<J> Get(string path, CancellationToken stop = default) => Send("GET", path, null, stop);
    public static Task<J> Post(string path, object? body = null) => Send("POST", path, body);
    public static Task<J> Put(string path, object? body = null) => Send("PUT", path, body);
    public static Task<J> Delete(string path) => Send("DELETE", path);

    public static async Task<J> Send(string method, string path, object? body = null, CancellationToken stop = default)
    {
        var (bytes, _) = await Raw(method, "/api/v1" + path, body, stop);
        return J.Parse(bytes);
    }

    /// <summary>Bytes of anything on the server, such as a file under /content.</summary>
    public static async Task<(byte[] Bytes, HttpContentHeaders Head)> Raw(string method, string path, object? body = null, CancellationToken stop = default)
    {
        // Signing in is always a person's own doing.
        if (path.Contains("/auth/")) return await Ask(method, path, body, stop);
        var key = $"{method} {path} {(body is null or HttpContent ? "" : J.Text(body).GetHashCode())}";
        await Gate.Pass(key, path.StartsWith("/content/"));
        try { var got = await Ask(method, path, body, stop); Gate.Worked(key); return got; }
        catch (ApiError e) { if (e.Status != 401) Gate.Refused(key, e, method == "GET" || path.EndsWith("/preview") || path.EndsWith("/table-decks")); throw; }
    }

    static async Task<(byte[] Bytes, HttpContentHeaders Head)> Ask(string method, string path, object? body, CancellationToken stop)
    {
        using var ask = new HttpRequestMessage(new(method), Server + path);
        if (Token is not null) ask.Headers.Authorization = new("Bearer", Token);
        ask.Headers.TryAddWithoutValidation("Omnigrave-Device", DeviceName);
        ask.Headers.UserAgent.ParseAdd("OmnigraveNext/" + App.Version);
        if (body is not null) ask.Content = body as HttpContent ?? new StringContent(J.Text(body), Encoding.UTF8, "application/json");
        HttpResponseMessage answer;
        byte[] bytes;
        var awake = _awake.Token;
        using var both = CancellationTokenSource.CreateLinkedTokenSource(stop, awake);
        try { answer = await Http.SendAsync(ask, both.Token); bytes = await answer.Content.ReadAsByteArrayAsync(both.Token); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && awake.IsCancellationRequested && !stop.IsCancellationRequested && (method == "GET" || path.EndsWith("/auth/sign-in"))) { return await Ask(method, path, body, stop); }
        // A phone that wakes up needs a moment to find its network.
        catch (HttpRequestException) when (DateTime.UtcNow - _back < TimeSpan.FromSeconds(12) && (method == "GET" || path.EndsWith("/auth/sign-in"))) { await Task.Delay(400, stop); return await Ask(method, path, body, stop); }
        catch (HttpRequestException e) { Noted(method, path, $"{e.Message} {e.InnerException?.Message}"); throw new ApiError("offline", "The server can't be reached", 0); }
        catch (TaskCanceledException) when (!stop.IsCancellationRequested) { Noted(method, path, "no answer in time"); throw new ApiError("offline", "The server did not answer", 0); }
        using (answer)
        {
            if (answer.IsSuccessStatusCode) return (bytes, answer.Content.Headers);
            var said = default(J);
            try { said = J.Parse(bytes); } catch (System.Text.Json.JsonException) { }
            var status = (int)answer.StatusCode;
            if (said["code"].Str != "no_picture") Noted(method, path, $"{status} {said["code"].Str}");
            var no = said["error"].IsObject ? said["error"] : said;
            if (status == 401 && Token is not null && !path.Contains("/auth/")) { Keep(null); Session.Lost(); }
            throw new ApiError(no["code"].Or(status == 401 ? "sign_in" : "failed"), no["message"].Or(no["text"].Or(no["title"].Or($"The server answered {status}"))), status);
        }
    }

    /// <summary>A line in the app's log, to find a fault later: never what was sent, and only the start of the path.</summary>
    static void Noted(string method, string path, string what) => GD.Print($"{DateTime.UtcNow:HH:mm:ss} {method} {string.Join('/', path.Split('?')[0].Split('/').Take(5))}: {what}");

    /// <summary>How Signed-In Devices calls this one: the computer's name, or iPhone and iPad. Plain letters only, as a header needs them.</summary>
    static readonly string DeviceName = new string((OperatingSystem.IsIOS() ? OS.GetModelName().StartsWith("iPad") ? "iPad" : "iPhone" : System.Environment.MachineName).Where(c => c is >= ' ' and <= '~').ToArray()) is { Length: > 0 } name ? name : "Omnigrave";

    const string TokenFile = "user://session.json";
    public static void Recall() => Token = J.File(TokenFile) is { None: false } had && had["server"].Str == Server ? had["token"].Str : null;
    public static void Keep(string? token)
    {
        Token = token; Gate.Open();
        if (token is null) { DirAccess.RemoveAbsolute(TokenFile); return; }
        using var f = FileAccess.Open(TokenFile, FileAccess.ModeFlags.Write);
        f?.StoreString(J.Text(new Body { ["server"] = Server, ["token"] = token }));
    }

    /// <summary>A part of a path: names and ids that people chose.</summary>
    public static string Part(string text) => Uri.EscapeDataString(text);
}

/// <summary>Who is signed in and which games there are.</summary>
public static class Session
{
    public static J Info { get; private set; }
    public static J Me { get; private set; }
    /// <summary>The games the server offers: id, name, version, icon and so on, as GET /games has them.</summary>
    public static List<J> Games { get; private set; } = [];
    public static bool In => !Me.None;
    public static string Name => Me["name"].Str;
    public static event Action? Changed;

    public static J Game(string id) => Games.FirstOrDefault(g => g["id"].Str == id);

    /// <summary>Asks the server again. Signed out when there is no valid token.</summary>
    public static async Task Refresh()
    {
        if (Info.None) Info = await Api.Get("/info");
        if (Api.Token is null) { Me = default; Games = []; Changed?.Invoke(); return; }
        try
        {
            var me = Api.Get("/me");
            var games = Api.Get("/games");
            var who = await me;
            Me = who["user"].IsObject ? who["user"] : who;
            var list = await games;
            Games = (list.IsList ? list : list["games"]).ToList();
        }
        catch (ApiError e) when (e.Status == 401) { Api.Keep(null); Me = default; Games = []; }
        Changed?.Invoke();
    }

    public static async Task SignIn(string login, string password, string? code)
    {
        var body = new Body { ["login"] = login, ["password"] = password, ["app"] = true };
        if (!string.IsNullOrEmpty(code)) body["code"] = code;
        var got = await Api.Post("/auth/sign-in", body);
        Api.Keep(got["token"].Str);
        await Refresh();
    }

    public static async Task SignOut()
    {
        try { await Api.Post("/me/sign-out"); } catch (ApiError) { }
        Api.Keep(null);
        await Refresh();
    }

    public static void Lost() { Me = default; Games = []; Changed?.Invoke(); }
}
