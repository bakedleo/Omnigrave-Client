using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Godot;
using Omnigrave.Screens;

namespace Omnigrave;

/// <summary>
/// Duels that run on this PC: against bots when the server is away, and for players of the home network. A program of its own runs them. It comes
/// from the server once the player is signed in, with the games' packs, and answers as the server does: the live line, and what a game's screens ask.
/// Only on a PC; a phone plays on the server. Without the program on the server nothing of this shows.
/// </summary>
public static class LocalDuels
{
    public static readonly bool Can = !App.Touch && (OperatingSystem.IsWindows() || OperatingSystem.IsLinux()) && RuntimeInformation.ProcessArchitecture == Architecture.X64;
    static readonly string Platform = OperatingSystem.IsWindows() ? "win-x64" : "linux-x64", Name = OperatingSystem.IsWindows() ? "omnigrave-duels.exe" : "omnigrave-duels";
    static readonly string Root = ProjectSettings.GlobalizePath("user://duels"), Data = Path.Combine(Root, "data"), Programs = Path.Combine(Root, "program");
    static readonly System.Net.Http.HttpClient Near = new(new SocketsHttpHandler { UseProxy = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>A server on this PC is a developer's own. From any other one only what is signed runs: the public key stands beside the app, in duels.key.</summary>
    static readonly bool Own = new Uri(Api.Server).IsLoopback;
    static readonly string? Signer = File.Exists(KeyFile) ? File.ReadAllText(KeyFile).Trim() : null;
    static string KeyFile => Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? "", "duels.key");

    /// <summary>The program's newest version on this PC.</summary>
    static string? Newest => !Directory.Exists(Programs) ? null : Directory.GetDirectories(Programs).Where(d => System.Version.TryParse(Path.GetFileName(d), out _) && File.Exists(Path.Combine(d, Name)))
        .OrderByDescending(d => System.Version.Parse(Path.GetFileName(d))).FirstOrDefault();
    /// <summary>The program and a game are here, so a bot duel needs no server.</summary>
    public static bool Installed { get; private set; }
    /// <summary>Versions of a game on this PC, newest first.</summary>
    public static List<string> Versions(string game) => Path.Combine(Data, "games", game) is var at && Directory.Exists(at)
        ? [.. Directory.GetDirectories(at).Select(d => Path.GetFileName(d)).Where(d => System.Version.TryParse(d, out _)).OrderByDescending(System.Version.Parse)] : [];
    public static bool Has(string game) => Installed && (_games.Count > 0 ? _games.ContainsKey(game) : Versions(game).Count > 0);

    /// <summary>It started or ended, or got another game.</summary>
    public static event Action? Changed;

    /// <summary>Once, when the app starts.</summary>
    public static void Start()
    {
        if (!Can) return;
        Look();
        Play.Got += (type, body) => { if (type == "duel.over" && Play.From != Play.Server || type == "duel.line") App.It.GetTree().CreateTimer(3).Timeout += () => { _ = Deliver(); }; };
        Live.Updated += (_, data, _) => { if (data) _next = 5; };
    }
    static void Look() => Installed = Can && (Own || Signer is not null) && Newest is not null && Duel.DuelGames.All.Any(g => Versions(g).Count > 0);

    // ---- running ----
    static Process? _process;
    static Dictionary<string, string> _games = [];
    static Task<bool>? _starting;
    static string _who = "";
    static bool _wanted;
    static double _again;
    static int _failed;
    /// <summary>Where it answers while it runs.</summary>
    public static string? Base { get; private set; }
    public static string Key { get; private set; } = "";
    public static bool Ready => Base is not null;

    /// <summary>It is needed from now on, until the app closes or someone else signs in.</summary>
    public static Task<bool> Want() { if (!Installed || !Session.In) return Task.FromResult(false); _wanted = true; return Up(); }

    static Task<bool> Up()
    {
        if (_who != Session.Me["id"].Str) Stop();
        if (Ready) return Task.FromResult(true);
        return _starting is { IsCompleted: false } on ? on : _starting = Run();
    }

    static async Task<bool> Run()
    {
        if (Newest is not { } folder) return false;
        var who = _who = Session.Me["id"].Str;
        var key = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        var ask = new ProcessStartInfo(Path.Combine(folder, Name)) { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = folder, StandardInputEncoding = new UTF8Encoding(false) };
        foreach (var a in new[] { "--data", Data }) ask.ArgumentList.Add(a);
        if (Own) ask.ArgumentList.Add("--any-pack");
        // For trying two of them on one PC.
        if (Own) foreach (var a in OS.GetEnvironment("OMNIGRAVE_DUELS_ARGS").Split(' ', StringSplitOptions.RemoveEmptyEntries)) ask.ArgumentList.Add(a);
        Process? p = null;
        try
        {
            p = await Task.Run(() => Process.Start(ask));
            if (p is null) return false;
            await p.StandardInput.WriteLineAsync(J.Text(new Body { ["key"] = key, ["id"] = who, ["name"] = Session.Name }));
            await p.StandardInput.FlushAsync();
            var said = await p.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(40)) ?? "";
            if (!said.StartsWith("ready http://127.0.0.1:") || _who != who) { GD.Print("duels on this PC: it did not start ", said); End(p); return false; }
            (_process, Key, Base) = (p, key, said[6..].TrimEnd('/'));
            await Count();
            Play.Pc.Start(); Play.Pc.Wake();
            Changed?.Invoke();
            return true;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or TimeoutException or InvalidOperationException or ApiError) { GD.Print("duels on this PC: ", e.Message); if (p is not null) End(p); Base = null; return false; }
    }

    static async Task Count() => _games = (await Raw("GET", "/pc/games")).ToDictionary(g => g["id"].Str, g => g["version"].Str);
    /// <summary>The version of a game that duels on this PC have.</summary>
    public static string? VersionOf(string game) => _games.GetValueOrDefault(game) ?? Versions(game).FirstOrDefault();

    /// <summary>Duels here have the same cards and rules as the app shows.</summary>
    public static bool Fits(string game) => Has(game) && VersionOf(game) == Session.Game(game)["version"].Str;

    /// <summary>It ends when its input closes, or when this app goes.</summary>
    static void End(Process p) { try { p.StandardInput.Close(); _ = Task.Run(() => { if (!p.WaitForExit(5000)) p.Kill(); }); } catch (Exception e) when (e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception) { } }

    public static void Stop()
    {
        var (p, was) = (_process, Ready);
        (_process, Base, _wanted, _games, _who) = (null, null, false, [], "");
        Play.Pc.Stop(); HomeNetwork.Leave();
        if (p is not null) End(p);
        if (was) Changed?.Invoke();
    }

    static double _next = 15;
    /// <summary>Once a frame: starts it again when it broke, and looks for newer parts now and then.</summary>
    public static void Pump(double delta)
    {
        if (!Can) return;
        if (_process is { HasExited: true })
        {
            GD.Print("duels on this PC: the program ended");
            (_process, Base) = (null, null);
            _again = Math.Min(60, 2 * Math.Pow(2, _failed++));
            Changed?.Invoke();
        }
        if (_wanted && !Ready && (_again -= delta) <= 0) { _again = Math.Min(60, 3 * Math.Pow(2, _failed)); _ = Up(); }
        if (!Session.In || Outage.On || (_next -= delta) > 0) return;
        _next = 600;
        if (Installed) _ = Decks();
        _ = Update();
        _ = Deliver();
    }

    /// <summary>Kept for a time without the server, also when no screen has asked for them yet.</summary>
    static async Task Decks() { try { if (!DeckBook.Known) await DeckBook.Load(); } catch (ApiError) { } }

    // ---- what a game's screens ask ----
    /// <summary>This path can be answered here too.</summary>
    public static bool Serves(string path)
    {
        if (!Ready) return false;
        var p = path.Split('?')[0].Split('/');
        return p is ["", "content", "games", var g, _, ..] && _games.ContainsKey(g) || p is ["", "api", "v1", "games", var h, "scripted" or "preview" or "check" or "table-decks"] && _games.ContainsKey(h);
    }

    public static async Task<J> Raw(string method, string path, object? body = null) => J.Parse((await Bytes(method, path, body)).Bytes);
    public static async Task<(byte[] Bytes, HttpContentHeaders Head)> Bytes(string method, string path, object? body = null, CancellationToken stop = default)
    {
        if (Base is not { } at) throw new ApiError("offline", "Not connected", 0);
        using var ask = new HttpRequestMessage(new(method), at + path);
        ask.Headers.Authorization = new("Bearer", Key);
        if (body is not null) ask.Content = new StringContent(J.Text(body), Encoding.UTF8, "application/json");
        try
        {
            using var answer = await Near.SendAsync(ask, stop);
            var bytes = await answer.Content.ReadAsByteArrayAsync(stop);
            if (answer.IsSuccessStatusCode) return (bytes, answer.Content.Headers);
            var no = default(J);
            try { no = J.Parse(bytes); } catch (System.Text.Json.JsonException) { }
            throw new ApiError(no["code"].Or("failed"), no["text"].Or($"Failed ({(int)answer.StatusCode})"), (int)answer.StatusCode);
        }
        catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException && !stop.IsCancellationRequested) { throw new ApiError("offline", "No answer", 0); }
    }

    // ---- getting it, and keeping it new ----
    static bool _busy;
    static async Task Update()
    {
        if (_busy) return;
        _busy = true;
        var was = Installed;
        try
        {
            var index = await Api.Get("~/content/duels/index.json");
            var (program, version) = (index["programs"][Platform], index["version"].Str);
            if (program.None || !System.Version.TryParse(version, out _) || !Own && Signer is null) return;
            var folder = Path.Combine(Programs, version);
            if (_refused.Contains("program" + version)) return;
            if (!Directory.Exists(folder))
            {
                var zip = await Fetch("/content/duels/" + Api.Part(program["file"].Str), program["hash"].Str);
                try { await Task.Run(() => Unpack(zip, folder, version)); }
                catch (InvalidDataException) { _refused.Add("program" + version); throw; }
                finally { File.Delete(zip); }
            }
            foreach (var g in Session.Games.Where(g => Duel.DuelGames.All.Contains(g["id"].Str)).ToList())
            {
                var (id, v, hash) = (g["id"].Str, g["version"].Str, g["download"]["packHash"].Str);
                if (hash == "" || _refused.Contains(id + v) || Versions(id).Contains(v)) continue;
                var zip = await Fetch($"/content/packs/{Api.Part(id)}/{v}.zip", hash);
                if (!await Up()) return;
                try { var got = await Raw("POST", "/pc/games", new Body { ["zip"] = zip, ["id"] = id, ["version"] = v }); if (!got["loaded"].Bool) _refused.Add(id + v); }
                catch (ApiError e) when (e.Code == "bad_pack") { GD.Print($"duels on this PC: {id} {v}: {e.Message}"); _refused.Add(id + v); }
                File.Delete(zip);
                await Count();
            }
            Look();
            // Until it is needed it takes no memory.
            if (!_wanted && _process is not null) Stop();
            _ = Task.Run(Tidy);
        }
        // No such thing on this server.
        catch (ApiError e) when (e.Status == 404) { _next = 6 * 3600; }
        catch (Exception e) when (e is ApiError or IOException or UnauthorizedAccessException or InvalidDataException) { if (e is not ApiError { Status: 0 }) GD.Print("duels on this PC: ", e.Message); }
        finally { _busy = false; if (Installed != was) Changed?.Invoke(); }
    }
    static readonly HashSet<string> _refused = [];

    /// <summary>Older programs that nobody runs any more.</summary>
    static void Tidy()
    {
        if (Newest is not { } newest) return;
        foreach (var d in Directory.GetDirectories(Programs)) if (d != newest) try { Directory.Delete(d, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>A file from the server, on the disk. What was broken off goes on where it stopped.</summary>
    static async Task<string> Fetch(string path, string hash)
    {
        var file = Path.Combine(Root, "load", hash + ".zip");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await Api.Download(path, file);
        var said = await Task.Run(() => { using var s = File.OpenRead(file); return Convert.ToHexStringLower(SHA256.HashData(s)); });
        if (said == hash.ToLowerInvariant()) return file;
        File.Delete(file);
        throw new InvalidDataException("A download was damaged.");
    }

    /// <summary>The program's zip: pack.json names the hash of each file, and the zip's comment signs that list.</summary>
    static void Unpack(string file, string folder, string version)
    {
        var side = Path.Combine(Root, "load", Guid.NewGuid().ToString("N"));
        try
        {
            using (var zip = ZipFile.OpenRead(file))
            {
                byte[] Of(ZipArchiveEntry e) { using var from = e.Open(); using var to = new MemoryStream(); from.CopyTo(to); return to.ToArray(); }
                var list = Of(zip.GetEntry("pack.json") ?? throw new InvalidDataException("No list."));
                if (!Own && !Signed(list, zip.Comment)) throw new InvalidDataException("Not signed.");
                var said = J.Parse(list);
                if (said["id"].Str != "duels-" + Platform || said["version"].Str != version || said["module"].Str != Name) throw new InvalidDataException("Another program.");
                Directory.CreateDirectory(side);
                foreach (var (name, hash) in said["files"].Pairs)
                {
                    if (name != Path.GetFileName(name) || zip.GetEntry(name) is not { } entry) throw new InvalidDataException("A bad list.");
                    var bytes = Of(entry);
                    if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != hash.Str) throw new InvalidDataException(name + " is damaged.");
                    File.WriteAllBytes(Path.Combine(side, name), bytes);
                }
            }
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Path.Combine(side, Name), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            Directory.CreateDirectory(Programs);
            Directory.Move(side, folder);
        }
        finally { if (Directory.Exists(side)) Directory.Delete(side, true); }
    }

    static bool Signed(byte[] list, string comment)
    {
        const string start = "omnigrave-sig-1 ";
        if (Signer is null || !comment.StartsWith(start)) return false;
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(Signer), out _);
            return key.VerifyData(list, Convert.FromBase64String(comment[start.Length..]), HashAlgorithmName.SHA256);
        }
        catch (Exception e) when (e is CryptographicException or FormatException) { return false; }
    }

    // ---- finished duels ----
    static string Out => Path.Combine(Data, "out", Session.Me["id"].Str);
    static IEnumerable<string> Left(string kind) => Can && Session.In && Directory.Exists(Out) ? Directory.EnumerateFiles(Out, $"*.{kind}.json") : [];

    /// <summary>This player's duels of a game that the server does not have yet, as /me/results has them.</summary>
    public static List<J> Waiting(string game)
    {
        List<J> all = [];
        foreach (var file in Left("result")) try { var r = J.Parse(File.ReadAllBytes(file)); if (r["game"].Str == game) all.Add(r); } catch (Exception e) when (e is IOException or System.Text.Json.JsonException) { }
        return all;
    }

    static bool _sending;
    /// <summary>Sends them, and their replays.</summary>
    public static async Task Deliver()
    {
        if (_sending || Outage.On || !Session.In) return;
        _sending = true;
        try
        {
            foreach (var kind in new[] { "result", "replay" })
                foreach (var file in Left(kind).ToList())
                {
                    var bytes = await File.ReadAllBytesAsync(file);
                    // What can't be read or isn't wanted must not hold up the others.
                    try { await Api.Post(kind == "result" ? "/me/results" : "/me/replays", kind == "result" ? new Body { ["results"] = new List<J> { J.Parse(bytes) } } : J.Parse(bytes)); File.Delete(file); }
                    catch (Exception e) when (e is System.Text.Json.JsonException || e is ApiError { Status: >= 400 and < 500 and not (401 or 408 or 429) }) { File.Move(file, file + ".refused", true); }
                }
        }
        catch (Exception e) when (e is ApiError or IOException or UnauthorizedAccessException) { }
        finally { _sending = false; }
    }
}
