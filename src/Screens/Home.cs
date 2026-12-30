using Godot;

namespace Omnigrave.Screens;

/// <summary>A game's first page: the chosen deck over the scene, decks, recent duels, this week, friends, create a lobby.</summary>
public partial class Home : Screen
{
    /// <summary>All panels at once and resizable; a page that scrolls; the same with the lobby beside the decks, for a phone held sideways.</summary>
    enum Form { Wide, Page, Low }

    public override Behind Stage => Behind.Open;

    Form _form;
    /// <summary>The home on show: when one game follows another, the old one leaves after the new one came.</summary>
    static Home? _now;
    List<J> _decks = [];
    string _deck = "";
    (float Ratio, float Round) _shape = (.716f, 0);
    readonly List<Splits> _splits = [];
    Control? _hero;
    PanelContainer? _shelf, _recent, _week;
    DeckStrip? _strip;
    ScrollContainer? _page;
    double _sinceDuels, _sinceDecks;
    /// <summary>The server did not answer, and nothing is known from before.</summary>
    bool _failed;

    static Form FormNow => App.It.Size.Y < 500 && App.It.Size.X >= 600 ? Form.Low : App.It.Size.X < 900 ? Form.Page : Form.Wide;
    /// <summary>How much of the scene stays free under the title bar, as the picture behind is cut.</summary>
    float Open => _form == Form.Low ? 98 : Mathf.Clamp(App.It.Size.X * .147f, App.It.Size.Y * .262f, App.It.Size.Y * .33f) - Shell.Bar;
    bool Short => App.It.Size.Y <= 960;
    string DeckKey => Game + ".home.deck";
    bool Imports => GameInfo["import"]["fixed"].Bool;

    public override void _EnterTree() => App.It.Resized += Fit;
    public override void _ExitTree() { App.It.Resized -= Fit; if (_now == this) Friends.Beside = false; }

    void Fit()
    {
        if (_hero is null) return;
        if (FormNow != _form) { this.Clear(); Build(); return; }
        Hero();
    }

    public override void Build()
    {
        _form = FormNow;
        _now = this;
        Friends.Beside = _form == Form.Wide;
        _splits.Clear();
        _page = null;
        _strip = null;
        if (Settings.More.GetValueOrDefault("last.game") != Game) { Settings.More["last.game"] = Game; Settings.Save(); }
        _deck = Settings.More.GetValueOrDefault(DeckKey, "");
        _decks = DeckBook.Of(Game);

        _hero = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _shelf = new PanelContainer(); _recent = new PanelContainer(); _week = new PanelContainer();
        foreach (var p in new[] { _shelf, _recent, _week }) p.Grow(true);
        Shelf(); Recent(); Week();

        if (_form == Form.Wide)
        {
            var side = Ui.Col(16, Friends.Panel(), Lobby());
            var stats = Split("layout.home.stats", false).Add("recent", _recent, 1.6f, 260).Add("week", _week, 1, 260);
            var main = Split("layout.home.main", true).Add("decks", _shelf, 2, 170).Add("stats", stats, 2.4f, 140);
            var all = Split("layout.home", false).Add("main", main, 3, 420).Add("friends", side.Grow(true), 1, 320);
            AddChild(Ui.Pad(Ui.Col(0, _hero, all), 20, 0, 20, 20).Fill());
        }
        else
        {
            var low = _form == Form.Low;
            _shelf.High((low ? 236 : App.Upright ? 250 : 280) + 51 * (HomeParts.Type - 1)).SizeFlagsVertical = SizeFlags.Fill;
            var row = low || !App.Upright;
            _recent.High(low ? 290 : row ? 370 : 280).Grow(share: 1.4f);
            if (row) _week.High(low ? 290 : 370).Grow(); else _week.SizeFlagsVertical = SizeFlags.Fill;
            Control stats = row ? Ui.Row(low ? 12 : 16, _recent, _week) : Ui.Col(16, _recent, _week);
            Control first = low ? Ui.Row(12, _shelf, Lobby().Wide(300)) : Ui.Col(16, Lobby(), _shelf);
            AddChild(_page = Ui.Scroll(Ui.Pad(Ui.Col(low ? 12 : 16, _hero, first, stats), App.Phone ? 12 : 20, 0, App.Phone ? 12 : 20, 20)).Fill());
            if (App.Touch) _page.VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever;
        }
        Hero();
        _page?.Through();
        News();
    }

    Splits Split(string key, bool down) { var s = new Splits($"{Game}.{key}", down, 16); _splits.Add(s); return s; }

    // ---- news from the server ----
    async void News()
    {
        _sinceDuels = _sinceDecks = 0;
        try
        {
            var shape = await HomeData.Shape(Game);
            if (!IsInstanceValid(this)) return;
            if (shape != _shape) { _shape = shape; Hero(); Shelf(); }
            var (decks, duels) = (HomeData.Decks(), HomeData.Load(Game));
            var news = await decks;
            if (!IsInstanceValid(this)) return;
            if (news || _shelf!.HasMeta("empty")) { _decks = DeckBook.Of(Game); Hero(); Shelf(); }
            var more = await duels;
            if (IsInstanceValid(this) && (more || _recent!.HasMeta("empty"))) { Hero(); Shelf(); Recent(); Week(); }
        }
        catch (ApiError e) { if (!IsInstanceValid(this)) return; _failed = true; Recent(); App.Say(e.Message, true); }
    }

    public override void _Process(double delta)
    {
        _sinceDuels += delta; _sinceDecks += delta;
        if (_sinceDuels < 15) return;
        _sinceDuels = 0;
        var decks = _sinceDecks > 60 || !DeckBook.Known;
        if (decks) _sinceDecks = 0;
        Again(decks);
    }

    /// <summary>A quiet look for news: what fails now is tried again later.</summary>
    async void Again(bool decks)
    {
        try
        {
            var more = await HomeData.Load(Game);
            var news = decks && await HomeData.Decks();
            if (!IsInstanceValid(this) || _strip is { Busy: true } || !more && !news) return;
            _decks = DeckBook.Of(Game);
            Hero(); Shelf();
            if (more) { Recent(); Week(); }
        }
        catch (ApiError) { }
    }

    // ---- the chosen deck ----
    J Chosen => _decks.Find(d => d["id"].Str == _deck) is { None: false } d ? d : Last is { None: false } last ? last : _decks.FirstOrDefault();
    /// <summary>The deck of the newest duel that is still there.</summary>
    J Last => HomeData.Duels(Game)?.Select(r => _decks.Find(d => d["id"].Str == r.DeckId)).FirstOrDefault(d => !d.None) ?? default;

    void Choose(J deck)
    {
        _deck = deck["id"].Str;
        Settings.More[DeckKey] = _deck;
        Settings.Save();
        foreach (var t in _strip!.Decks) t.Chosen = t.Deck["id"].Str == _deck;
        Hero();
    }

    void Hero()
    {
        var at = _hero!.Clear().High(Open);
        var deck = Chosen;
        var tall = _form == Form.Low ? 78 : Open * .62f;
        var wide = tall * _shape.Ratio;
        var size = Mathf.Clamp(App.It.Size.X * .02f, 26, 40);
        var name = Ui.Title(deck.None ? GameInfo["name"].Str : deck["name"].Str, (int)size);
        if (_form == Form.Low) name.ClipText = true; else { name.AutowrapMode = TextServer.AutowrapMode.WordSmart; name.MaxLinesVisible = 2; }
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        name.AddThemeConstantOverride("line_spacing", -2);
        name.Lit(8).Grow();
        var named = Ui.Col(6, name);
        named.Alignment = BoxContainer.AlignmentMode.End;
        named.MouseFilter = MouseFilterEnum.Ignore;
        if (!deck.None)
        {
            var facts = Ui.Row(12, Ui.Text(HomeData.Format(Game, deck["format"].Str), null, 15));
            if (HomeData.Of(Game, deck) is { } t) facts.With(HomeParts.Diamond(), Ui.Text(t.Percent, t.Rate is null ? null : t.Ink, 17, 700), HomeParts.Diamond(), Ui.Text(t.ToString(), null, 15));
            named.AddChild(HomeParts.Plate(facts, 10, 3));
        }
        var row = Ui.Row(22);
        row.MouseFilter = MouseFilterEnum.Ignore;
        if (!deck.None)
        {
            var face = new DeckFace(Game, deck, 2) { Round = _shape.Round };
            var cover = new Button { CustomMinimumSize = new(wide, tall), SizeFlagsVertical = SizeFlags.ShrinkEnd, MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = deck["name"].Str, AccessibilityName = deck["name"].Str };
            foreach (var s in new[] { "normal", "hover", "pressed" }) cover.AddThemeStyleboxOverride(s, new StyleBoxEmpty());
            cover.Pressed += () => Route.Go($"/{Game}/deck/{deck["id"].Str}");
            face.Size = new(wide, tall);
            cover.AddChild(face);
            if (!App.Touch)
            {
                cover.MouseEntered += () => face.CreateTween().TweenProperty(face, "position:y", -5f, .18);
                cover.MouseExited += () => face.CreateTween().TweenProperty(face, "position:y", 0f, .18);
            }
            row.AddChild(cover);
        }
        // On a wide screen the name keeps clear of the scene's subject.
        row.AddChild(named.Grow(share: 1));
        if (_form == Form.Wide) row.AddChild(Ui.Space().Do(s => s.SizeFlagsStretchRatio = 1.4f));
        at.AddChild(Ui.Pad(row, 4, 0, 0, 12).Fill().Do(m => m.MouseFilter = MouseFilterEnum.Ignore));
    }

    // ---- the panels ----
    static void Into(PanelContainer place, string title, Control body, params Node?[] head)
    {
        // The panel stays where the player put it; only what is in it is made again.
        var fresh = Ui.Panel(title, body, head);
        var inside = fresh.GetChild(0);
        fresh.RemoveChild(inside);
        fresh.QueueFree();
        var bar = (Control)place.GetChildOrNull<Control>(0)?.GetChild(0)!;
        // A low window: the lists come first.
        if (App.It.Size.Y <= 960) ((Control)inside.GetChild(0)).CustomMinimumSize = new(0, 40);
        if (bar is null) { place.AddChild(inside); return; }
        var col = place.GetChild(0);
        foreach (var old in col.GetChildren().Skip(1)) { col.RemoveChild(old); old.QueueFree(); }
        inside.RemoveChild(body);
        col.AddChild(body);
        if (App.Touch) body.Through();
        var (row, was) = (inside.GetChild(0).GetChild(0), bar.GetChild(0));
        foreach (var old in was.GetChildren().Skip(2)) { was.RemoveChild(old); old.QueueFree(); }
        foreach (var n in row.GetChildren().Skip(2)) { row.RemoveChild(n); was.AddChild(n); if (App.Touch) ((Control)n).Through(); }
        inside.QueueFree();
    }

    void Shelf()
    {
        var held = (_strip?.GetParent() as ScrollContainer)?.ScrollHorizontal ?? 0;
        var chosen = Chosen["id"].Str;
        if (chosen != "" && _deck != chosen && _deck == "") { _deck = chosen; Settings.More[DeckKey] = chosen; Settings.Save(); }
        _strip = new DeckStrip(_shape.Ratio, App.Upright ? 14 : 18, (App.Upright || _form == Form.Low ? 92 : 118) * HomeParts.Type, ids => App.Try(async () => { await DeckBook.Arrange(Game, ids); if (IsInstanceValid(this)) _decks = DeckBook.Of(Game); }));
        var add = new DashButton(Imports ? "Import Deck" : "New Deck", Imports ? "up" : "plus");
        add.Pressed += () => Route.Go(Imports ? $"/{Game}/decks/import" : $"/{Game}/deck");
        _strip.Put(add);
        var strip = _strip;
        foreach (var d in _decks)
        {
            var t = new DeckTile(Game, d, _shape, HomeData.Of(Game, d)) { Chosen = d["id"].Str == chosen };
            t.Pressed += () => { if (!strip.Dragged) Choose(d); };
            t.GuiInput += e => { if (e is InputEventMouseButton { DoubleClick: true, ButtonIndex: MouseButton.Left }) Route.Go($"/{Game}/deck/{d["id"].Str}"); };
            _strip.Put(t);
        }
        var scroll = Ui.Scroll(_strip, sideways: true);
        if (App.Touch) scroll.HorizontalScrollMode = ScrollContainer.ScrollMode.ShowNever;
        var y = Short ? 6 : 10;
        Into(_shelf!, "Decks", Ui.Pad(scroll, 16, Short ? 0 : 4, 16, y), Ui.Button(DeckBook.Known ? $"All {_decks.Count}" : "All", () => Route.Go($"/{Game}/decks"), size: Step.Small));
        if (DeckBook.Known) _shelf!.RemoveMeta("empty"); else _shelf!.SetMeta("empty", true);
        if (held > 0) Later(() => scroll.ScrollHorizontal = held);
    }

    void Later(Action then) => Callable.From(() => { if (IsInstanceValid(this)) then(); }).CallDeferred();

    void Recent()
    {
        var duels = HomeData.Duels(Game);
        if (duels is null) _recent!.SetMeta("empty", true); else _recent!.RemoveMeta("empty");
        Control body;
        if (duels is not { Count: > 0 }) body = HomeParts.None(duels is null ? _failed ? "Duels unavailable" : "Loading" : "No duels yet");
        else
        {
            var list = Ui.Col(0);
            var plays = duels.Take(30).Any(r => r.Replay != "");
            foreach (var r in duels.Take(30))
            {
                var row = Ui.Row(App.Upright ? 8 : 12, HomeParts.Cell(r.Won ? "W" : r.Lost ? "L" : "D", App.Upright ? 20 : 30, r.Won ? Look.Green : r.Lost ? Look.Red2 : Look.Muted, 800),
                    Ui.Text(r.Opponent, null, 13, 700, cut: true), Ui.Text(r.Deck, Look.Muted, 13, 500, cut: true), HomeParts.Cell(HomeData.Ago(r.At), 78, Look.Muted, right: true),
                    !plays ? null : r.Replay == "" ? new Control { CustomMinimumSize = new(App.Touch ? 32 : 28, 0) } : Ui.IconButton("play", "Replay", () => Route.Go($"/{Game}/replay/{r.Replay}"), Step.Small));
                list.With(Ui.Pad(row, 16, 0, 12, 0).High(App.Touch ? 43 : Short ? 33 : 43), Ui.Line());
            }
            var scroll = Ui.Scroll(list);
            if (App.Touch) scroll.VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever;
            body = scroll;
        }
        Into(_recent!, "Recent Duels", body, Ui.Button("All Replays", () => Route.Go("/replays"), size: Step.Small));
    }

    void Week()
    {
        var duels = HomeData.Duels(Game);
        var w = new DuelWeek(duels ?? []);
        var facts = new FactGrid { Line = (Short ? 20 : 24) * HomeParts.Type };
        void Fact(string name, string value, Color? ink = null) => facts.AddChild(Ui.Row(12, Ui.Muted(name), Ui.Text(value, ink, 13, 700, cut: true).Do(l => l.HorizontalAlignment = HorizontalAlignment.Right)));
        var none = duels is null;
        Fact("Duels", none ? "–" : w.Duels.Count.ToString());
        Fact("Win Rate", w.All.Percent, w.All.Ink);
        Fact("Best Deck", w.Best ?? "–");
        Fact("Vs Bots", none ? "–" : w.Bots.ToString());
        Fact("Vs Players", none ? "–" : w.Players.ToString());
        Fact("Going First", none ? "–" : w.First.ToString());
        Fact("Going Second", none ? "–" : w.Second.ToString());
        Fact("Average Length", w.Minutes is { } m ? m + " min" : "–");
        var all = Ui.Pad(Ui.Col(Short ? 16 : 24, facts, Ui.Col(Short ? 2 : 6, Ui.Caps("Last 7 Days"), new WeekBars(w.Days, false).High(Short ? 62 : 84))), 16, Short ? 8 : 12);
        if (_form == Form.Page && App.Upright) { Into(_week!, "This Week", all); return; }
        var scroll = Ui.Scroll(all);
        if (App.Touch) scroll.VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever;
        Into(_week!, "This Week", scroll);
    }

    // ---- the lobby ----
    Control Lobby()
    {
        var browse = Ui.Button("Browse Lobbies", () => Route.Go($"/{Game}/play"));
        var reset = _form == Form.Wide ? Ui.IconButton("grid", "Reset Layout", () => _splits.ForEach(s => s.Reset())) : null;
        return new PanelContainer().With(new CreateLobby(Game, true, reset is null ? [browse] : [browse, reset]));
    }
}

/// <summary>Names and values in two columns, or in one when it is narrow.</summary>
public partial class FactGrid : Container
{
    const float Gap = 24;
    public float Line = 24;
    int Columns => Size.X >= 308 * HomeParts.Type ? 2 : 1;
    public FactGrid() { this.Grow(); MouseFilter = MouseFilterEnum.Ignore; Resized += UpdateMinimumSize; }
    public override Vector2 _GetMinimumSize() => new(0, MathF.Ceiling(GetChildCount() / (float)Columns) * Line);
    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren) return;
        var (n, w) = (Columns, (Size.X - Gap * (Columns - 1)) / Columns);
        for (var i = 0; i < GetChildCount(); i++) FitChildInRect(GetChild<Control>(i), new(i % n * (w + Gap), i / n * Line, w, Line));
    }
}

/// <summary>A dashed place for something new.</summary>
public partial class DashButton : BaseButton
{
    readonly string _text = "", _icon = "";
    public DashButton() { }
    public DashButton(string text, string icon) { (_text, _icon) = (text, icon); AccessibilityName = text; TooltipText = text; MouseDefaultCursorShape = CursorShape.PointingHand; FocusMode = FocusModeEnum.All; MouseEntered += QueueRedraw; MouseExited += QueueRedraw; Resized += QueueRedraw; FocusEntered += QueueRedraw; FocusExited += QueueRedraw; }
    public override void _Draw()
    {
        var on = IsHovered() || HasFocus(true);
        var edge = on ? Look.Gold : Look.Metal1;
        Vector2 a = new(.5f, .5f), c = Size - new Vector2(.5f, .5f), b = new(c.X, a.Y), d = new(a.X, c.Y);
        foreach (var (p, q) in new[] { (a, b), (b, c), (c, d), (d, a) }) DrawDashedLine(p, q, edge, 1, 4);
        var font = Look.Sans(700);
        var icon = Look.Icon(_icon, 14);
        var wide = font.GetStringSize(_text, HorizontalAlignment.Left, -1, 13).X;
        var beside = wide + 22 <= Size.X - 8;
        var x = (Size.X - (beside ? wide + 22 : wide)) / 2;
        var y = Size.Y / 2;
        DrawTexture(icon, beside ? new(x, y - 7) : new(Size.X / 2 - 7, y - 18), Look.Gold2);
        DrawString(font, new(beside ? x + 22 : x, beside ? y + 5 : y + 14), _text, HorizontalAlignment.Left, -1, 13, Look.Gold2);
    }
}
