using Godot;

namespace Omnigrave.Screens;

/// <summary>Balance Test: bots play two decks against each other on the server, many times over. Parts[0] is the deck to begin with.</summary>
public partial class Balance : Screen
{
    /// <summary>What a game's page keeps while the app runs: the two decks, and the test that was open.</summary>
    sealed class Kept { public J[] Decks = [default, default]; public string Run = ""; }
    static readonly Dictionary<string, Kept> All = [];
    static readonly Dictionary<string, J> Status = [];
    static readonly HashSet<string> Asked = [];

    /// <summary>Whether to offer it. The first call asks the server and the answer counts from the next screen on.</summary>
    public static bool On(string game) { if (Asked.Add(game)) _ = Ask(game); return Status.TryGetValue(game, out var s) && s["on"].Bool && s["bot"].Str != ""; }
    public static async Task Ask(string game)
    {
        try { Status[game] = await Api.Get("/me/balance?game=" + Uri.EscapeDataString(game)); } catch (ApiError) { Asked.Remove(game); }
    }

    static int Duels { get => int.TryParse(Settings.More.GetValueOrDefault("balance.duels"), out var n) ? n : 100; set { Settings.More["balance.duels"] = value.ToString(); Settings.Save(); } }

    Kept _kept = null!;
    J _status;
    bool _built, _busy;
    string _bad = "", _drawn = "";
    double _since;
    int _asked;
    J _detail;
    Container _setup = null!;
    BoxContainer _tests = null!;
    Label _tally = null!, _state = null!;
    Button _cancel = null!;
    BalanceLine _line = null!;
    BalanceResult _result = null!;
    ScrollContainer? _page;

    public override void Build()
    {
        if (!_built)
        {
            _built = true;
            if (!All.TryGetValue(Game, out _kept!)) All[Game] = _kept = new();
            Own();
            _status = Status.GetValueOrDefault(Game);
            Load();
        }
        _drawn = "";
        var (wide, low) = _shape = Shape;
        _setup = Ui.Col(12);
        _tests = Ui.Col(0);
        _tally = Ui.Text("", Look.Muted, 13, 700);
        _state = Ui.Text("", Look.Muted, 13, 600);
        _cancel = Ui.Button("Cancel", Cancel, "x", size: Step.Small);
        _line = new();
        _result = new(Game) { Named = Name_ };
        var setup = Ui.Panel("Balance Test", Ui.Pad(_setup, 16, 14, 16, 14));
        setup.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        var tests = Ui.Panel("Tests", wide && !low ? Ui.Scroll(_tests) : _tests, _tally);
        var body = Ui.Pad(_result, 16, 12, 16, 18);
        var result = Ui.Panel("Result", Ui.Col(0, _line, wide ? Ui.Scroll(body).GrowDown() : body), _state, _cancel);
        // A finger on a panel moves the page.
        foreach (var p in new[] { setup, tests, result }) p.MouseFilter = MouseFilterEnum.Pass;
        Control all;
        if (wide)
        {
            Control left = low ? Ui.Scroll(Ui.Col(8, setup, tests)) : Ui.Col(8, setup, tests);
            all = Ui.Pad(Ui.Row(8, left.Wide(Math.Clamp(App.It.Size.X * .25f, 300, 380)).GrowDown(), result), 20, low ? 0 : 6, 20, low ? 0 : 20);
        }
        else
        {
            tests.SizeFlagsVertical = result.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            all = _page = Ui.Scroll(Ui.Pad(Ui.Col(8, setup, tests, result), App.Upright ? 12 : 20, 0, App.Upright ? 12 : 20, 14));
        }
        if (wide) _page = null;
        this.Clear().AddChild(all.Fill());
        Setup(); Tests(); Result();
    }

    /// <summary>The player's own decks as they are now, and the one the page was opened with.</summary>
    async void Own()
    {
        void Now()
        {
            for (var i = 0; i < 2; i++) if (_kept.Decks[i]["owner"].Str == "" && !_kept.Decks[i].None && DeckBook.Known) _kept.Decks[i] = DeckBook.Get(_kept.Decks[i]["id"].Str);
            if (Parts is [var id, ..] && DeckBook.Get(id) is { None: false } d) { Take(d); Parts = []; }
        }
        Now();
        try { await Task.WhenAll(DeckBook.Load(), CardShape.Load(Game)); } catch (ApiError) { return; }
        if (!IsInstanceValid(this) || !IsInsideTree()) return;
        Now();
        Setup();
    }

    void Take(J deck) { if (_kept.Decks[0]["id"].Str == deck["id"].Str || _kept.Decks[0].None) _kept.Decks[0] = deck; else _kept.Decks = [deck, default]; }

    /// <summary>The name of a deck of the shown test: 0 or 1.</summary>
    string Name_(int side) => _detail["run"][side == 0 ? "a" : "b"]["name"].Str;

    // ---- what the server knows ----
    async void Load()
    {
        var mine = ++_asked;
        _since = 0;
        try
        {
            await Ask(Game);
            if (!IsInstanceValid(this) || !IsInsideTree() || mine != _asked) return;
            _status = Status.GetValueOrDefault(Game);
            var runs = _status["runs"].ToList();
            if (runs.All(r => r["id"].Str != _kept.Run)) _kept.Run = runs.FirstOrDefault()["id"].Str;
            var run = _kept.Run;
            var detail = run == "" ? default : await Api.Get("/me/balance/" + run);
            if (!IsInstanceValid(this) || !IsInsideTree() || mine != _asked) return;
            _detail = detail;
        }
        catch (ApiError e) { if (!IsInstanceValid(this) || !IsInsideTree() || mine != _asked) return; if (_status.None) _bad = e.Message; }
        // A press that is under way ends on the button it began on.
        while (Input.IsMouseButtonPressed(MouseButton.Left)) { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); if (!IsInstanceValid(this) || !IsInsideTree() || mine != _asked) return; }
        Fresh();
    }

    void Fresh()
    {
        var now = string.Join('|', _status["bot"].Str, _status["today"].Str, _status["seconds"].Str, string.Join(',', _status["runs"].Select(r => r["id"].Str + r["status"].Str + r["done"].Str + Ago(r["at"]))), _kept.Run, _detail.Raw, _bad);
        if (now == _drawn) return;
        _drawn = now;
        Setup(); Tests(); Result();
        if (_down && !_detail.None) Down();
    }

    /// <summary>On one page the result stands under the list: a test that was picked there comes into sight.</summary>
    bool _down;
    async void Down()
    {
        _down = false;
        if (_page is not { } page) return;
        for (var i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(page) || !IsInstanceValid(_line)) return;
        Node panel = _line;
        while (panel is not PanelContainer) panel = panel.GetParent();
        CreateTween().TweenProperty(page, "scroll_vertical", (int)((Control)panel).Position.Y, .2);
    }

    static bool Open(J run) => run["status"].Str is "waiting" or "running";

    public override void _Process(double delta)
    {
        if (_built && Shape != _shape && !App.Covered) { this.Clear(); Build(); return; }
        if (!_built || (_since += delta) < (_status["runs"].Any(Open) || _detail["reading"].Bool ? 2.5 : 60)) return;
        Load();
    }

    /// <summary>Two columns or one, and little height or much.</summary>
    static (bool Wide, bool Low) Shape => (App.It.Size.X >= 800, App.It.Size.Y < 560);
    (bool, bool) _shape;

    // ---- a new test ----
    void Setup()
    {
        _setup.Clear();
        _setup.AddChild(Ui.Row(12, Slot(0), Slot(1)));
        var most = _status["mostDuels"].IntOr(200);
        List<int> counts = [.. new[] { 20, 50, 100, 200 }.Where(n => n <= most)];
        if (counts.Count == 0) counts.Add(most);
        var duels = counts.Contains(Duels) ? Duels : counts[^1];
        var said = Ui.Muted("").Do(l => l.HorizontalAlignment = HorizontalAlignment.Center);
        void Say() => said.Text = _status["today"].IntOr(1) == 0 ? "No Tests Left Today" : string.Join(" · ", new[] { _status["bot"].Str, _status["seconds"].Num > 0 ? $"About {Minutes(_status["seconds"].Num * duels)}" : "" }.Where(s => s != ""));
        _setup.AddChild(Ui.Row(Ui.Caps("Duels"), Ui.Space(), Ui.Choice(counts.Select(n => (n, n.ToString())), duels, n => { Duels = duels = n; Say(); })));
        var start = Ui.Button("", () => Start(duels), null, true, Step.Large);
        start.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        start.Disabled = _busy || _kept.Decks.Any(d => d.None) || !_status["on"].Bool || _status["today"].Int == 0;
        start.AccessibilityName = "Start";
        var ink = start.Disabled ? Look.Dim : Look.OnGold;
        var inside = Ui.Row(8, Ui.Icon("play", 16, ink), Ui.Text(_busy ? "Starting" : "Start", ink, 14, 700)).Fill();
        inside.Alignment = BoxContainer.AlignmentMode.Center;
        Ui.Quiet(inside);
        start.AddChild(inside);
        _setup.AddChild(start);
        if (_bad != "") _setup.AddChild(Ui.Lines(_bad, Look.Red2, 13, 600));
        Say();
        _setup.AddChild(said);
    }

    static string Minutes(double seconds) => seconds < 90 ? "1 min" : seconds < 5400 ? $"{(int)Math.Round(seconds / 60)} min" : $"{Math.Round(seconds / 3600, 1).ToString(System.Globalization.CultureInfo.InvariantCulture)} h";

    Control Slot(int side)
    {
        var d = _kept.Decks[side];
        var ink = side == 0 ? Look.Gold : Look.Blue;
        var tall = CardShape.Of(Game).Tall;
        var w = App.It.Size.Y < 560 ? 60f : 104;
        Control face = d.None ? Ui.Icon("plus", 22, Look.Muted) : d["cover"].Str == "" && !Games.For(Game).DrawsDecks ? Ui.Icon("deck", 24, Look.Muted) : new DeckArt(Game, d, App.Scale * w > 160 ? "full" : "small");
        var box = new PanelContainer { CustomMinimumSize = new(w, MathF.Round(w * tall)), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        box.AddThemeStyleboxOverride("panel", face is DeckArt ? new StyleBoxEmpty() : LookTheme.Flat(Look.Bg0.A(.6f)));
        var name = Ui.Text(d.None ? "Choose Deck" : d["name"].Str, null, 13, 700, true).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center);
        var under = d["owner"].Str != "" ? Ui.Text(d["owner"].Str, Look.Muted, 12, 500, true).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center) : null;
        var inside = Ui.Pad(Ui.Col(7, box.With(face), name, under), 8, 12, 8, 13).Fill();
        Ui.Quiet(inside);
        var b = new Button { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new(0, 0), MouseFilter = MouseFilterEnum.Pass, MouseDefaultCursorShape = CursorShape.PointingHand, AccessibilityName = d.None ? $"Choose Deck {side + 1}" : d["name"].Str, TooltipText = d["name"].Str };
        b.With(inside);
        void High() => b.CustomMinimumSize = new(0, inside.GetCombinedMinimumSize().Y);
        inside.MinimumSizeChanged += High; High();
        b.Draw += () => b.DrawRect(new(0, b.Size.Y - 3, b.Size.X, 3), ink);
        b.Pressed += () => BalancePick.Open(Game, deck => { _kept.Decks[side] = deck; _bad = ""; if (IsInstanceValid(this)) Setup(); });
        return b;
    }

    async void Start(int duels)
    {
        if (_busy) return;
        (_busy, _bad) = (true, "");
        Setup();
        var formats = _kept.Decks.Select(d => d["format"].Str).Distinct().ToList();
        var known = GameInfo["formats"].ToList();
        var format = formats.Count == 1 && known.Any(f => f["id"].Str == formats[0]) ? formats[0] : known.FirstOrDefault(f => f["id"].Str == "casual")["id"].Or(known.FirstOrDefault(f => f["isDefault"].Bool)["id"].Or(known.FirstOrDefault()["id"].Str));
        static Body Side(J d) => new() { ["name"] = d["name"].Str, ["zones"] = d["zones"], ["cover"] = d["cover"].None ? null : d["cover"].Str };
        try
        {
            var got = await Api.Post("/me/balance", new Body { ["game"] = Game, ["format"] = format, ["duels"] = duels, ["a"] = Side(_kept.Decks[0]), ["b"] = Side(_kept.Decks[1]) });
            _kept.Run = got["id"].Str;
            _detail = default;
        }
        catch (ApiError e) { _bad = e.Message; }
        _busy = false;
        if (!IsInstanceValid(this) || !IsInsideTree()) return;
        Setup();
        if (_bad == "") Load();
    }

    // ---- the tests ----
    static string Ago(J time)
    {
        if (time.Time is not { } t) return "";
        var gone = DateTimeOffset.Now - t;
        return gone.TotalMinutes < 1 ? "Now" : gone.TotalHours < 1 ? $"{(int)gone.TotalMinutes} min ago" : gone.TotalDays < 1 ? $"{(int)gone.TotalHours} h ago" : gone.TotalDays < 2 ? "Yesterday" : gone.TotalDays < 30 ? $"{(int)gone.TotalDays} d ago" : DuelText.ShortDay(time);
    }

    void Tests()
    {
        var runs = _status["runs"].ToList();
        _tally.Text = runs.Count > 0 ? runs.Count.ToString() : "";
        _tests.Clear();
        if (runs.Count == 0) { _tests.AddChild(Ui.Pad(Ui.Muted(_status.None && _bad == "" ? "Loading" : "No Tests"), 16, 12)); return; }
        foreach (var r in runs)
        {
            var id = r["id"].Str;
            var on = id == _kept.Run;
            var state = r["status"].Str switch { "waiting" => "Waiting", "running" => $"{r["done"].Int} / {r["duels"].Int}", _ => string.Join(" · ", new[] { r["stats"]["duels"].Int > 0 ? BalanceResult.Percent(r["stats"]["share"].Num) : r["status"].Str == "failed" ? "Failed" : "Cancelled", $"{r["done"].Int} duels" }) };
            var words = Ui.Col(2, Ui.Text($"{r["a"]["name"].Str} – {r["b"]["name"].Str}", null, 13, 700, true), Ui.Text($"{state} · {Ago(r["at"])}", Look.Muted, 12, 500, true)).Grow().Middle();
            var item = Ui.Item(Ui.Row(8, words, Ui.IconButton("x", "Delete Test", () => Delete(r), Step.Small)), () => Show(id), on, 54);
            item.Draw += () => item.DrawRect(new(0, item.Size.Y - 1, item.Size.X, 1), Look.Line.A(.6f));
            _tests.AddChild(item);
        }
    }

    void Show(string id)
    {
        _kept.Run = id;
        _detail = default;
        _drawn = "";
        Tests(); Result();
        Load();
        _down = true;
    }

    void Delete(J r) => App.Ask("Delete This Test?", "Delete", () => App.Try(async () =>
    {
        await Api.Delete("/me/balance/" + r["id"].Str);
        if (!IsInstanceValid(this) || !IsInsideTree()) return;
        if (_kept.Run == r["id"].Str) { _kept.Run = ""; _detail = default; }
        Load();
    }));

    void Cancel()
    {
        var id = _kept.Run;
        App.Try(async () => { await Api.Post($"/me/balance/{id}/cancel", new Body()); if (IsInstanceValid(this) && IsInsideTree()) Load(); });
    }

    // ---- the result ----
    void Result()
    {
        var run = _detail["run"];
        var open = Open(run);
        _cancel.Visible = open;
        _line.Visible = open;
        _line.Share = run["duels"].Int > 0 ? run["done"].F / run["duels"].F : 0;
        var left = run["left"].Num > 0 ? $"about {Minutes(run["left"].Num)} left" : "";
        var playing = _detail["playing"].Count;
        _state.Text = run["status"].Str switch
        {
            "waiting" or "running" => string.Join(" · ", new[] { _detail["paused"].Str switch { "busy" => "Paused, server busy", "memory" => "Paused, memory short", _ => run["status"].Str == "waiting" ? "Waiting" : "Running" }, App.Upright ? "" : left }.Where(s => s != "")),
            "done" => "Done", "cancelled" => "Cancelled", "failed" => "Failed", _ => ""
        };
        _result.Show(_detail, _kept.Run != "");
    }
}

/// <summary>How far a running test is.</summary>
public partial class BalanceLine : Control
{
    float _share;
    public float Share { set { _share = value; QueueRedraw(); } }
    public BalanceLine() { CustomMinimumSize = new(0, 4); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw() { DrawRect(new(Vector2.Zero, Size), Look.Line.A(.6f)); DrawRect(new(0, 0, Size.X * _share, Size.Y), Look.Gold); }
}
