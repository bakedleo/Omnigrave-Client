using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Godot;

namespace Omnigrave.Screens;

/// <summary>Crash reports, only once the player said yes. No decks, chat or account go with them. One that ends the app is sent at the next start.</summary>
static partial class AccountCrash
{
    const string Left = "user://crash.json";
    static readonly ConcurrentQueue<Body> Waiting = [];
    static readonly HashSet<string> Seen = [];
    static Ear? _ear;
    static string _app = "", _os = "";
    static bool _asked;

    public static bool On
    {
        get => Settings.More.GetValueOrDefault("crash", "") == "1";
        set { Settings.More["crash"] = value ? "1" : "0"; Settings.Save(); }
    }

    public static void Watch()
    {
        _app = App.Version;
        _os = $"{OS.GetName()} {OS.GetVersion()}, {OS.GetModelName()}, Omnigrave Next";
        OS.AddLogger(_ear = new Ear());
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (!On || e.ExceptionObject is not Exception x) return;
            try { File.WriteAllText(ProjectSettings.GlobalizePath(Left), J.Text(Report(x.GetType().FullName ?? "Exception", x.Message, x.StackTrace ?? ""))); } catch (IOException) { }
        };
        TaskScheduler.UnobservedTaskException += (_, e) => { if (e.Exception.InnerException is { } x and not ApiError) Note(x.GetType().FullName ?? "Exception", x.Message, x.StackTrace ?? ""); };
    }

    public static void Stop() { if (_ear is not null) OS.RemoveLogger(_ear); _ear = null; }

    static Body Report(string type, string message, string stack) => new()
    {
        ["where"] = "core", ["app"] = _app, ["platform"] = Session.Info["platform"].Str, ["os"] = _os, ["game"] = Route.Now?.Game is { Length: > 0 } g ? g : null,
        ["type"] = type, ["message"] = message[..Math.Min(1000, message.Length)], ["stack"] = stack[..Math.Min(16000, stack.Length)]
    };

    static void Note(string type, string message, string stack)
    {
        lock (Seen) if (Seen.Count >= 10 || !Seen.Add($"{type}|{message}|{stack[..Math.Min(400, stack.Length)]}")) return;
        Waiting.Enqueue(Report(type, message, stack));
        Callable.From(Send).CallDeferred();
    }

    /// <summary>After sign-in: sends what the last run left behind, and asks the first time.</summary>
    public static void SignedIn()
    {
        if (On && J.File(Left) is { None: false } had)
        {
            DirAccess.RemoveAbsolute(Left);
            Waiting.Enqueue(new Body { ["where"] = "core", ["app"] = had["app"].Str, ["platform"] = had["platform"].Str, ["os"] = had["os"].Str, ["game"] = had["game"].None ? null : had["game"].Str, ["type"] = had["type"].Str, ["message"] = had["message"].Str, ["stack"] = had["stack"].Str });
        }
        Send();
        if (_asks) return;
        _asks = true;
        Route.Moved += Ask;
        Ask();
    }

    static bool _asks;
    /// <summary>The first time the player is on a game's Home for a moment, with nothing open over it: never over a duel, a lobby or something that is being chosen.</summary>
    static void Ask()
    {
        if (_asked || Settings.More.ContainsKey("crash") || Route.Now is not Home) return;
        App.It.GetTree().CreateTimer(1.5).Timeout += () =>
        {
            if (_asked || Settings.More.ContainsKey("crash") || Route.Now is not Home) return;
            if (App.Covered || !Session.In) { Ask(); return; }
            _asked = true;
            Question();
        };
    }
    static void Question()
    {
        Action close = () => { };
        close = App.Dialog("Send Crash Reports?", Ui.Pad(Ui.Col(14, Ui.Lines("No decks, chat or personal details."),
            Ui.Row(Ui.Space(), Ui.Button("No", () => { On = false; close(); }), Ui.Button("Send", () => { On = true; close(); }, primary: true))), 16, 14, 16, 16), 360);
    }

    static async void Send()
    {
        if (!On) { Waiting.Clear(); return; }
        if (!Session.In) return;
        List<Body> all = [];
        while (Waiting.TryDequeue(out var r)) all.Add(r);
        if (all.Count == 0) return;
        try { await Api.Post("/me/crashes", new Body { ["reports"] = all }); } catch (ApiError) { }
    }

    /// <summary>Godot catches what a screen throws and writes it to its log; this hears it there.</summary>
    partial class Ear : Logger
    {
        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces) => Hear(rationale == "" ? code : rationale);
        public override void _LogMessage(string message, bool error) { if (error) Hear(message); }
    }

    static void Hear(string text)
    {
        if (!On) return;
        var m = Thrown().Match(text);
        if (!m.Success || m.Groups[1].Value.EndsWith("ApiError")) return;
        var end = text.IndexOf("\n   at ", StringComparison.Ordinal);
        Note(m.Groups[1].Value, (end < 0 ? text : text[..end])[m.Groups[2].Index..], end < 0 ? "" : text[(end + 1)..]);
    }
    [GeneratedRegex(@"^(?:Unhandled exception\.? ?)?([A-Za-z_][\w.`+]*(?:Exception|Error)): (.*)")]
    private static partial Regex Thrown();
}
