using Godot;

namespace Omnigrave.Screens;

/// <summary>The coin flip before the first game. The server flips and tells everyone once; it lies over whatever screen is open, so it goes on while the lobby makes room for the table.</summary>
public partial class CoinFlip : ColorRect
{
    /// <summary>Seconds the coin is in the air, and the result can be read.</summary>
    const double Air = 1.5, Read = 1.7, Longest = 30, Settling = 2;
    static CoinFlip? _now;
    readonly J _flip;
    readonly bool _asks;
    long _tick;
    double _time, _waited, _stood;
    readonly Queue<double> _frames = [];
    bool _thrown;
    bool _landed, _answered;
    Label _said = null!;
    Label[] _names = [];
    Control _pick = null!;
    Coin _coin = null!;
    Control _panel = null!;
    Control? _loads;

    public static void Start() { Play.Got += (type, body) => { if (type == "room.flip") Show(body); }; Rooms.Changed += Saw; Rooms.Changed += _ => Near(); Settings.Changed += Near; Route.Moved += Near; }

    static bool Playing => !Rooms.Sitting.None || Route.Now is PlayRooms or Lobby;
    /// <summary>From the Play page on, the arena and what the duel reads first are made ready, so that nobody waits for them later.</summary>
    static void Near()
    {
        if (Route.Now is null or Duel.DuelScreen) return;
        if (Playing) { Arenas.ArenaView.Prepare(Settings.Arena, Settings.Mini, Settings.Quality); Stock(Rooms.Sitting["game"].Str is { Length: > 0 } sits ? sits : Route.Now.Game); }
        else App.It.GetTree().CreateTimer(3).Timeout += () => { if (!Playing && Route.Now is not Duel.DuelScreen) { Arenas.ArenaView.Forget(); _stock = default; } };
    }

    static (string Game, Texture2D? Back) _stock;
    /// <summary>The game's cards, its table and the back of its cards.</summary>
    static async void Stock(string game)
    {
        if (_stock.Game == game || Duel.DuelGames.For(game) is not { } rules) return;
        _stock = (game, null);
        try
        {
            await rules.Load();
            var back = rules.Back == "" ? null : await Art.Get(rules.Back);
            if (_stock.Game == game) _stock.Back = back;
        }
        catch (ApiError) { if (_stock.Game == game) _stock = default; }
    }

    /// <summary>`body`: roomId, winner, names, picks and you, as room.flip has them.</summary>
    static void Show(J body) { Stages.Begin("coin"); Close(); _until = long.MaxValue; App.It.AddChild(_now = new(body, body["picks"].Bool && !body["you"].None && body["you"].Int == body["winner"].Int)); }
    /// <summary>For the tools: a coin as if the server had flipped it, stopped at a part of its flight; less than 0 is the wait before it.</summary>
    public static CoinFlip Try(int winner, double at) { Show(J.Of(new Body { ["roomId"] = "", ["winner"] = winner, ["you"] = 0, ["picks"] = false, ["names"] = new List<string> { "Tester", "Opus" } })); if (at < 0) { _now!._loads!.Modulate = Colors.White; _now.ProcessMode = ProcessModeEnum.Disabled; return _now; } _now!._time = at; _now._thrown = true; _now._panel.Modulate = Colors.White; _now._loads?.Hide(); _now.ProcessMode = ProcessModeEnum.Disabled; _now.Turn(); return _now; }
    /// <summary>The coin lies over the duel: the table waits with its news.</summary>
    public static bool Open => _now is not null && IsInstanceValid(_now) && !_now.IsQueuedForDeletion();
    /// <summary>The coin is in the air at this moment.</summary>
    public static bool Turning => Open && _now!._thrown && !_now._landed;
    /// <summary>The result of this lobby's coin is not known yet: it waits or is in the air.</summary>
    public static bool Hides(string room) => Open && !_now!._landed && _now._flip["roomId"].Str == room;
    /// <summary>The coin has come down.</summary>
    public static event Action? Landed;
    /// <summary>A coin is up or came down in the last seconds.</summary>
    public static bool Flying => Environment.TickCount64 < _until;
    static long _until;
    static void Close() { _until = Environment.TickCount64 + 6000; if (IsInstanceValid(_now)) _now!.QueueFree(); _now = null; }

    /// <summary>The choice is open until the server has it: it comes back with the lobby, and goes when someone else took it or left.</summary>
    static void Saw(J room)
    {
        var waits = room["phase"].Str == "waiting" && !room["chooser"].None;
        var mine = waits && room["seats"].Any(s => s["seat"].Int == room["chooser"].Int && s["playerId"].Str == Rooms.Me);
        if (_now is { } now && IsInstanceValid(now) && now._flip["roomId"].Str == room["roomId"].Str) { if (now._asks && now._landed && !waits) Close(); }
        else if (mine) Show(J.Of(new Body { ["roomId"] = room["roomId"].Str, ["winner"] = room["chooser"].Int, ["you"] = room["chooser"].Int, ["picks"] = true, ["names"] = room["seats"].Select(s => s["name"].Str).ToList(), ["done"] = true }));
    }

    public CoinFlip() { }
    CoinFlip(J flip, bool asks) { (_flip, _asks) = (flip, asks); this.Fill(); Color = new(.02f, .027f, .04f, .72f); MouseFilter = MouseFilterEnum.Stop; }

    public override void _Ready()
    {
        var names = _flip["names"].Strings;
        _names = [.. names.Take(2).Select(n => Ui.Lines(n, null, 15, 600).Do(l => { l.HorizontalAlignment = HorizontalAlignment.Center; l.SizeFlagsVertical = SizeFlags.ShrinkCenter; }))];
        while (_names.Length < 2) _names = [.. _names, Ui.Text("")];
        _coin = new(names.ElementAtOrDefault(0) ?? "", names.ElementAtOrDefault(1) ?? "", _flip["winner"].Int);
        _said = Ui.Text("", null, 17, 600).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center).High(26);
        _pick = Ui.Row(8, Ui.Button("Go Second", () => Answer(false), size: Step.Large).Grow(), Ui.Button("Go First", () => Answer(true), primary: true, size: Step.Large).Grow().Named("First"));
        _pick.Modulate = Colors.Transparent;
        _pick.Visible = _asks;
        var body = Ui.Pad(Ui.Col(12, Ui.Row(12, _names[0].Grow(), _coin, _names[1].Grow()).High(172), _said, _pick), 20, 8, 20, 18);
        AddChild(_panel = App.Within(new CenterContainer { MouseFilter = MouseFilterEnum.Ignore }.With(Ui.Panel("Coin Flip", body).Wide(Math.Min(400, App.Clear.Size.X - 16)).Middle())));
        if (_flip["done"].Bool || !Settings.Motion || Settings.Calm) (_time, _thrown) = (Air, true);
        else
        {
            // The coin comes only when it can be thrown. It is drawn already, so that its first frames don't hold it up.
            _panel.Modulate = new(1, 1, 1, .004f);
            _loads = Ui.Panel(null, Ui.Pad(Ui.Text("Loading Arena", null, 17, 600), 28, 18));
            AddChild(App.Within(new CenterContainer { MouseFilter = MouseFilterEnum.Ignore }.With(_loads)));
            _loads.Modulate = Colors.Transparent;
        }
        _coin.Ready += Turn;
    }

    public override void _Process(double delta)
    {
        if (!_thrown && !Throw()) return;
        // A slow frame holds the coin up; it doesn't skip its flight.
        _time += Math.Min(delta, .05);
        Turn();
        if (_landed && !_asks && _time > Air + Read) Close();
    }

    /// <summary>The coin lies ready until the arena stands and the frames come evenly: nothing else is done while it turns.</summary>
    bool Throw()
    {
        // By the clock: the engine tells at most an eighth of a second for a slow frame.
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var delta = _tick == 0 ? 0 : System.Diagnostics.Stopwatch.GetElapsedTime(_tick, now).TotalSeconds;
        _tick = now;
        _waited += delta;
        // A short wait goes by without a word.
        if (_loads is not null) _loads.Modulate = new(1, 1, 1, (float)Math.Clamp((_waited - .3) * 5, 0, 1));
        // Without a choice the duel opens at once, under the coin; with one the lobby stays until it is made.
        var stands = _flip["picks"].Bool || Route.Now is Duel.DuelScreen ? Route.Now is Duel.DuelScreen d ? d.Stands : Arenas.ArenaView.Ready : false;
        if (stands && _frames.Count == 8) _frames.Dequeue();
        if (stands) { _stood += delta; _frames.Enqueue(delta); }
        // Even among themselves: a slow device has slow frames all the time, and the lobby's were lighter than the table's.
        var even = _frames.Count == 8 && _frames.Max() < Math.Max(.04, _frames.Min() * 1.6);
        if (!(stands && (even || _stood > Settling)) && _waited < Longest) return false;
        _loads?.QueueFree();
        CreateTween().TweenProperty(_panel, "modulate", Colors.White, .15);
        Stages.Tell("coin", $"thrown, arena {(stands ? "stands" : "missing")},");
        Sound.Play("lift");
        return _thrown = true;
    }

    void Turn()
    {
        _coin.At = (float)Math.Min(1, _time / Air);
        _coin.Rest = (float)Math.Max(0, _time - Air);
        _coin.Turn();
        if (_landed || _time < Air) return;
        _landed = true;
        Landed?.Invoke();
        var (winner, you, picks) = (_flip["winner"].Int, !_flip["you"].None && _flip["you"].Int == _flip["winner"].Int, _flip["picks"].Bool);
        var name = _flip["names"][winner].Str;
        _said.Text = picks ? $"{(you ? "You" : name)} won the coin flip" : you ? "You go first" : $"{name} goes first";
        _names[winner].AddThemeColorOverride("font_color", Look.Gold);
        _names[1 - winner].Modulate = new(1, 1, 1, .45f);
        _pick.Modulate = Colors.White;
        if (_asks && !App.Touch) (_pick.FindChild("First", true, false) as Button)?.GrabFocus();
    }

    async void Answer(bool first)
    {
        if (!_landed || _answered) return;
        _answered = true;
        try { await Play.Ask("room.first", new Body { ["roomId"] = _flip["roomId"].Str, ["goFirst"] = first }); if (_now == this) Close(); }
        catch (ApiError e) { _answered = false; App.Say(e.Message, true); }
    }

    /// <summary>The result is read: a press goes on at once.</summary>
    public override void _GuiInput(InputEvent e) { if (_landed && !_asks && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }) Close(); }
}
