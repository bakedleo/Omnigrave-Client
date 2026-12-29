using Godot;

namespace Omnigrave;

/// <summary>What fills the app under the title bar. Build children in <see cref="Build"/>; it runs again when the theme or shape of the screen changes.</summary>
public abstract partial class Screen : Control
{
    /// <summary>How the picture behind the menus shows: a strip at the top, large, whole or not at all.</summary>
    public enum Behind { None, Strip, Open, Whole }
    public virtual Behind Stage => Behind.Strip;
    /// <summary>False hides the title bar's tabs, for sign-in.</summary>
    public virtual bool Bar => true;
    /// <summary>True takes the whole window: no title bar and no foot, for a duel on a phone.</summary>
    public virtual bool Full => false;
    /// <summary>The parts of the path after the ones its line in <see cref="Route"/> names.</summary>
    public string[] Parts = [];
    /// <summary>The game of a path that starts with one, such as "ygo". Empty elsewhere.</summary>
    public string Game = "";
    public J GameInfo => Session.Game(Game);

    public abstract void Build();
    /// <summary>The player leaves. Return false to stay (an unsaved duel, say).</summary>
    public virtual bool Leave() => true;
}

/// <summary>Paths and the screens they show. /ygo/deck/ID shows line "*/deck".</summary>
public static class Route
{
    static readonly Dictionary<string, Func<Screen>> Lines = new()
    {
        ["/"] = () => new Screens.Library(),
        ["/sign-in"] = () => new Screens.SignIn(),
        ["/account"] = () => new Screens.Account(),
        ["/profile"] = () => new Screens.Profile(),
        ["/replays"] = () => new Screens.Replays(),
        ["*/home"] = () => new Screens.Home(),
        ["*/play"] = () => new Screens.PlayRooms(),
        ["*/lobby"] = () => new Screens.Lobby(),
        ["*/decks"] = () => new Screens.Decks(),
        ["*/deck"] = () => new Screens.DeckBuilder(),
        ["*/balance"] = () => new Screens.Balance(),
        ["*/cards"] = () => new Screens.Cards(),
        ["*/duel"] = () => new Duel.DuelScreen(),
        ["*/replay"] = () => new Duel.DuelScreen.Replay(),
        ["/arena"] = () => new Screens.ArenaTry(),
        ["/effects"] = () => new Tables.EffectsTry(),
    };

    public static string Path { get; private set; } = "";
    public static Screen? Now { get; private set; }
    public static string Start = "/";
    /// <summary>Where the player is about to go, for a screen that asks first.</summary>
    public static string Wanted { get; private set; } = "";
    static readonly List<string> Back_ = [];

    public static void Go(string path)
    {
        Wanted = path;
        if (Now is not null && !Now.Leave()) return;
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string game = "", line = "/" + (parts.Length > 0 ? parts[0] : "");
        var rest = parts.Skip(1).ToArray();
        if (!Lines.TryGetValue(line, out var make))
        {
            game = parts[0];
            line = "*/" + (parts.Length > 1 ? parts[1] : "home");
            rest = parts.Skip(2).ToArray();
            if (!Lines.TryGetValue(line, out make)) { make = Lines["/"]; game = ""; }
        }
        // On a phone the friends list covers the page that is wanted now.
        if (App.It.Size.X < 1100) Screens.Friends.Close();
        if (Path != "" && Path != path) Back_.Add(Path);
        Path = path;
        var s = make();
        s.Game = game;
        s.Parts = [.. rest.Select(Uri.UnescapeDataString)];
        Show(s);
    }

    /// <summary>What the mouse's back button does: the place before this one, if there is one.</summary>
    public static void Return() { if (Session.In && Back_.Count > 0) Back(); }

    /// <summary>The place before this one.</summary>
    public static void Back(string otherwise = "/")
    {
        var to = Back_.Count > 0 ? Back_[^1] : otherwise;
        if (Back_.Count > 0) Back_.RemoveAt(Back_.Count - 1);
        Path = "";
        Go(to);
    }

    /// <summary>The same path, with something else behind it: no new line in the history.</summary>
    public static void Again() { if (Now is null) return; Now.Clear(); Now.Build(); App.It.Shell.Refresh(); }

    public static void Show(Screen s)
    {
        App.Uncover();
        Now?.QueueFree();
        Now = s;
        App.It.Shell.Put(s);
        s.Build();
        Moved?.Invoke();
    }
    /// <summary>Another page is open.</summary>
    public static event Action? Moved;
}
