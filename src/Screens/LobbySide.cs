using Godot;

namespace Omnigrave.Screens;

/// <summary>A saved deck sided before a duel, over the page. How it is sided stays with the deck until Restore.</summary>
public static class LobbySide
{
    public static void Open(J deck)
    {
        var saved = Zones.From(deck["zones"]);
        SideBoard board = null!;
        board = new(deck["game"].Str, saved, DeckBook.Played(deck))
        {
            Name_ = deck["name"].Str,
            Cancel = () => board.QueueFree(),
            Go = async (now, _) => { await DeckBook.Side(deck["id"].Str, DeckBook.SideMoves(saved, now)); if (GodotObject.IsInstanceValid(board)) board.QueueFree(); },
            Restored = () => App.Try(() => DeckBook.Side(deck["id"].Str, [])),
            Over = true
        };
        App.It.AddChild(board);
    }

    /// <summary>Between two games of a match. A swap stays until Reset, for this deck in this match and the next.</summary>
    public static SideBoard Between(Duel.DuelScreen duel)
    {
        var first = Zones.From(duel.FirstDeck);
        var key = $"{duel.Game}.side.{Mark(first):x}";
        void Keep(Zones now)
        {
            if (Alike(first, now)) Settings.More.Remove(key);
            else Settings.More[key] = J.Text(new Body { ["moves"] = DeckBook.SideMoves(first, now).Select(m => new Body { ["card"] = m.Card, ["from"] = m.From, ["to"] = m.To }).ToList() });
            Settings.Save();
        }
        var kept = Settings.More.GetValueOrDefault(key, "") is { Length: > 0 } had ? DeckBook.ApplySiding(first, J.Parse(System.Text.Encoding.UTF8.GetBytes(had))["moves"].Select(m => new SideMove(m["card"].Str, m["from"].Str, m["to"].Str))) : first;
        return new(duel.Game, first, kept)
        {
            Moved = Keep,
            Go = (now, goFirst) => Play.Ask("room.ready", new Body { ["roomId"] = duel.Room, ["deckName"] = "", ["deck"] = now, ["errata"] = Settings.More.GetValueOrDefault("errata", "on"), ["goFirst"] = goFirst }),
            Unready = () => Play.Ask("room.unready", new Body { ["roomId"] = duel.Room }),
            Surrender = duel.Surrender
        };
    }

    /// <summary>The same cards in every part, in any order.</summary>
    public static bool Alike(Zones a, Zones b) => a.Keys.Union(b.Keys).All(k => (a.TryGetValue(k, out var x) ? x : []).Order(StringComparer.Ordinal).SequenceEqual((b.TryGetValue(k, out var y) ? y : []).Order(StringComparer.Ordinal)));

    // The same number for the same deck, on every start of the app.
    static ulong Mark(Zones z)
    {
        var h = 14695981039346656037UL;
        foreach (var (part, ids) in z.OrderBy(p => p.Key, StringComparer.Ordinal)) foreach (var c in part + ":" + string.Join(",", ids.Order(StringComparer.Ordinal))) h = (h ^ c) * 1099511628211UL;
        return h;
    }
}

/// <summary>
/// The side deck screen: cards change places between a deck and its side deck. Before a duel it lies over the page (<see cref="LobbySide"/>);
/// between two games of a match the duel fills its place with it and hands it every new state of the room with <see cref="Room"/>.
/// In Yu-Gi-Oh! a card that comes in takes the place of one that goes out. In Force of Will each part has a side deck of its own.
/// </summary>
public partial class SideBoard : Control
{
    readonly string _game = "";
    readonly Zones _first = [];
    /// <summary>The deck as it stands now.</summary>
    public Zones Deck { get; private set; } = [];
    public string Name_ = "";
    /// <summary>Done or Ready: the deck, and between games whether this player goes first when the choice is theirs.</summary>
    public Func<Zones, bool?, Task> Go = (_, _) => Task.CompletedTask;
    /// <summary>Between two games.</summary>
    public Func<Task>? Unready;
    public Action? Surrender;
    /// <summary>Goes above the buttons where there is no title bar for it.</summary>
    public Func<Control?>? Extra;
    /// <summary>Before a duel.</summary>
    public Action? Cancel;
    /// <summary>The deck was put back as it was saved.</summary>
    public Action? Restored;
    /// <summary>A card changed places.</summary>
    public Action<Zones>? Moved;
    /// <summary>It lies over a page, with the page dark behind it.</summary>
    public bool Over;

    J _room;
    int _me;
    bool _sent, _goFirst = true;
    string _tab = "", _look = "";
    (string Part, int At)? _out;
    static readonly Dictionary<string, J> Known = [];
    Control _inside = null!;
    readonly Dictionary<string, (Container Cards, Label Count)> _parts = [];
    Container _bar = null!, _swaps = null!, _card = null!;

    public SideBoard() { }
    public SideBoard(string game, Zones first, Zones now)
    {
        (_game, _first) = (game, first);
        // A deck with other cards than the first game's cannot be played in this match.
        Deck = new(Same(first, now) ? now : first);
        this.Fill();
        MouseFilter = MouseFilterEnum.Stop;
    }
    static bool Same(Zones a, Zones b) => a.All.Order(StringComparer.Ordinal).SequenceEqual(b.All.Order(StringComparer.Ordinal));

    public override void _EnterTree() => Play.Online += Line;
    public override void _ExitTree() => Play.Online -= Line;
    void Line(bool open) { if (!Plan) Bar(); }

    /// <summary>The state of the match: whose choice the first turn is, who is ready, the score.</summary>
    public void Room(J room, int me) { (_room, _me) = (room, me); _sent = false; if (IsNodeReady()) Bar(); }

    bool Swap => _game == "ygo";
    bool Plan => Cancel is not null;
    J Seat => _room["seats"].FirstOrDefault(s => s["seat"].Int == _me);
    J Other => _room["seats"].FirstOrDefault(s => s["seat"].Int != _me);
    bool Ready_ => _sent || Seat["ready"].Bool;
    bool Changed => !LobbySide.Alike(_first, Deck);
    int CameIn => DeckBook.SideMoves(_first, Deck).Count(m => DeckBook.IsSide(m.From) && !DeckBook.IsSide(m.To));

    // ---- the parts of a deck ----
    static readonly (string Part, string Side, string Name)[] Pairs = [("main", "sideMain", "Main"), ("stone", "sideStone", "Stones"), ("ruler", "sideRuler", "Ruler"), ("subruler", "sideSub", "Sub-Ruler"),
        ("rune", "sideRune", "Rune"), ("stranger", "sideStranger", "Stranger"), ("extra", "sideExtra", "Extra"), ("ex", "sideEx", "EX")];
    int Count(string part) => Deck.TryGetValue(part, out var ids) ? ids.Count : 0;
    int Had(string part) => _first.TryGetValue(part, out var ids) ? ids.Count : 0;
    /// <summary>Parts that got too small or too large for the rules.</summary>
    List<string> Bad => Swap ? [] : [.. Pairs.Select(p => p.Part).Where(p => Had(p) > 0 && Session.Game(_game)["zones"].FirstOrDefault(z => z["id"].Str == p) is { None: false } z && (Count(p) < z["min"].Int || Count(p) > z["max"].Int))];

    J Info(string id) => Known.GetValueOrDefault(_game + " " + id);
    string NameOf(string id) => Info(id)["name"].Or(id);
    bool IsExtra(string id) => Info(id)["type"].Str is var t && (t.Contains("Fusion") || t.Contains("Synchro") || t.Contains("Xyz") || t.Contains("Link")) && !t.Contains("Spell") && !t.Contains("Trap");
    List<string> Sorted(string part) => Deck.TryGetValue(part, out var ids) ? [.. ids.OrderBy(NameOf, StringComparer.OrdinalIgnoreCase)] : [];

    public override void _Ready() { Build(); Resized += Later; Load(); }
    bool _due;
    void Later() { if (_due) return; _due = true; Callable.From(() => { _due = false; if (IsInsideTree()) Build(); }).CallDeferred(); }

    async void Load()
    {
        var ids = Deck.All.Distinct().Where(id => !Known.ContainsKey(_game + " " + id)).ToList();
        if (ids.Count == 0) return;
        try
        {
            for (var i = 0; i < ids.Count; i += 256)
                foreach (var c in await Api.Post($"/games/{_game}/preview", new Body { ["ids"] = ids.Skip(i).Take(256).ToList() })) Known[_game + " " + c["id"].Str] = c;
        }
        catch (ApiError e) { App.Say(e.Message, true); return; }
        if (IsInstanceValid(this) && IsInsideTree()) Build();
    }

    bool Small => _wide < 700 || _high < 500;
    float _wide, _high;

    void Build()
    {
        this.Clear();
        _parts.Clear();
        var (l, t, r, b) = Over ? App.Safe : default;
        var room = Size - new Vector2(l + r, t + b);
        var frame = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        if (Over)
        {
            AddChild(new ColorRect { Color = new(.02f, .027f, .04f, .72f) }.Fill());
            (_wide, _high) = (Math.Min(1500, room.X), Math.Min(940, room.Y));
            frame.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Bg1, Look.Line));
        }
        else { (_wide, _high) = (room.X, room.Y); frame.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Bg1)); }
        frame.Position = new(l + (room.X - _wide) / 2, t + (room.Y - _high) / 2);
        frame.CustomMinimumSize = frame.Size = new(_wide, _high);
        AddChild(frame);
        _bar = Ui.Col(0); _swaps = Ui.Col(0); _card = Ui.Col(8);
        _inside = Swap ? Stacked() : Beside();
        frame.AddChild(_inside);
        Deal();
    }

    // ---- Yu-Gi-Oh!: the parts under each other ----
    Control Stacked()
    {
        var col = Ui.Col(8);
        // On a phone the Side Deck stands right under the Main Deck it swaps with.
        foreach (var (part, name) in Small ? new[] { ("main", "Main Deck"), ("side", "Side Deck"), ("extra", "Extra Deck") } : [("main", "Main Deck"), ("extra", "Extra Deck"), ("side", "Side Deck")])
            col.AddChild(Part(part, name, false));
        return Ui.Pad(Ui.Col(8, _bar, Ui.Scroll(col)), Small ? 0 : 8, Small ? 0 : 8);
    }

    // ---- Force of Will: a part, what was swapped, and the side deck of that part ----
    Control Beside()
    {
        var shown = Pairs.Where(p => Had(p.Side) > 0 || Count(p.Side) > 0).ToList();
        if (shown.Count == 0) shown = [Pairs[0]];
        if (shown.All(p => p.Part != _tab)) _tab = shown[0].Part;
        var (part, side, name) = shown.First(p => p.Part == _tab);
        Control? tabs = shown.Count > 1 ? Ui.Choice(shown.Select(p => (p.Part, p.Name)), _tab, p => { _tab = p; Later(); }) : null;
        var deck = Part(part, name, true, tabs).Grow(true, 1.7f);
        var other = Part(side, "Side", true).Grow(true);
        if (Small && _wide < _high) return Ui.Col(0, deck, other, _bar);
        if (Small) return Ui.Row(0, deck, other, Bottom(_bar).Wide(200));
        if (_wide < 900) return Ui.Pad(Ui.Col(8, deck, other, _bar), 8, 8);
        var count = Ui.Text("", null, 14, 700);
        _parts["swaps"] = (_swaps, count);
        var middle = Ui.Panel("Swaps", Ui.Col(0, Ui.Scroll(Ui.Pad(_swaps, 12, 8)), _bar), count).Wide(App.Touch ? 230 : 300);
        middle.SizeFlagsHorizontal = SizeFlags.Fill; middle.SizeFlagsVertical = SizeFlags.ExpandFill;
        Control? look = _wide >= 1100 ? Ui.Panel("Card", Ui.Scroll(Ui.Pad(_card, 12, 10))).Wide(App.Touch ? 210 : 250).Do(p => { p.SizeFlagsHorizontal = SizeFlags.Fill; p.SizeFlagsVertical = SizeFlags.ExpandFill; }) : null;
        return Ui.Pad(Ui.Row(8, look, deck, middle, other), 8, 8);
    }
    static Control Bottom(Control c) { var p = Ui.Panel(null, Ui.Col(0, Ui.Space(), c)); p.SizeFlagsHorizontal = SizeFlags.Fill; p.SizeFlagsVertical = SizeFlags.ExpandFill; return p; }

    PanelContainer Part(string part, string name, bool rolls, Control? tabs = null)
    {
        var count = Ui.Text("", rolls ? null : Look.Gold, 14, 700);
        var cards = Ui.Flow(Small ? Swap ? 2 : 4 : Swap ? 4 : 6);
        _parts[part] = (cards, count);
        var inside = Ui.Pad(cards, 8, 6);
        var p = rolls ? Ui.Panel(name, Ui.Scroll(inside), tabs, count) : Ui.Panel(name, inside, count);
        if (!rolls) p.SizeFlagsVertical = SizeFlags.Fill;
        return p;
    }

    Vector2 Tile()
    {
        var shape = CardArt.Tall;
        if (Swap && Small && _wide < _high) { var w = MathF.Floor((_wide - 30 - 14) / 8); return new(w, w * shape); }
        float high = Swap ? Small ? 70 : 96 : Small ? 78 : 104;
        return new(MathF.Round(high / shape), high);
    }

    void Deal()
    {
        var tile = Tile();
        foreach (var (part, (cards, count)) in _parts)
        {
            if (part == "swaps") continue;
            cards.Clear();
            var ids = Swap ? Deck.TryGetValue(part, out var had) ? had : [] : Sorted(part);
            count.Text = ids.Count.ToString();
            for (var i = 0; i < ids.Count; i++) cards.AddChild(new Tile_(this, part, i, ids[i], tile));
        }
        Swaps();
        Bar();
        Look_(_look);
    }

    void Swaps()
    {
        _swaps.Clear();
        if (Swap || !_parts.TryGetValue("swaps", out var at)) return;
        static List<string> Gone(IEnumerable<string> a, IEnumerable<string> b) { var left = b.ToList(); return [.. a.Where(x => !left.Remove(x))]; }
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 10); grid.AddThemeConstantOverride("v_separation", 6);
        grid.AddChild(Ui.Caps("Out").Grow()); grid.AddChild(Ui.Caps("In").Grow());
        var n = 0;
        foreach (var (part, _, _) in Pairs)
        {
            var (had, now) = (_first.TryGetValue(part, out var a) ? a : [], Deck.TryGetValue(part, out var b) ? b : []);
            var (gone, came) = (Gone(had, now).OrderBy(NameOf).ToList(), Gone(now, had).OrderBy(NameOf).ToList());
            for (var i = 0; i < Math.Max(gone.Count, came.Count); i++, n++)
            {
                grid.AddChild(Ui.Text(i < gone.Count ? NameOf(gone[i]) : "", Look.Red2, cut: true).Grow());
                grid.AddChild(Ui.Text(i < came.Count ? NameOf(came[i]) : "", Look.Green, cut: true).Grow());
            }
        }
        at.Count.Text = n.ToString();
        _swaps.AddChild(grid);
    }

    // ---- the match and the buttons ----
    void Bar()
    {
        _bar.Clear();
        var bad = Bad;
        var picks = !Plan && !_room["chooser"].None && _room["chooser"].Int == _me;
        var wins = _room["wins"];
        var words = Plan ? Name_ : $"Game {_room["game"].IntOr(1)} of {Rooms.Games(_room)}";
        var more = Plan ? Changed && Swap ? $"Sided {CameIn}" : "" : $"{wins[_me].Int}-{wins[1 - _me].Int}";
        var turn = picks ? Ui.Choice([(true, "Go First"), (false, "Go Second")], _goFirst, f => _goFirst = f, true) : null;
        var lost = !Plan && !Play.OpenFor(_room["roomId"].Str);
        var waits = lost ? "Reconnecting" : Ready_ && !Other.None ? "Waiting for " + Other["name"].Str : Other.None || Swap ? "" : Other["ready"].Bool ? "Ready" : "Siding";
        var back = Ui.Button(Plan ? "Restore" : "Reset", Reset).Do(b => b.Disabled = !Changed || Ready_);
        var leave = Plan ? Ui.Button("Cancel", () => Cancel!()) : Ui.Button("Surrender", () => Surrender?.Invoke()).Do(b => b.Disabled = lost);
        var go = Ready_ && Unready is not null && !Plan ? Ui.Button("Unready", TakeBack).Do(b => b.Disabled = lost)
            : Ui.Button(Plan ? "Done" : Ready_ ? "Ready" : Swap || Small ? "Ready" : $"Ready for Game {_room["game"].IntOr(1)}", Send, primary: true).Do(b => b.Disabled = lost || Ready_ || bad.Count > 0);
        if (Swap)
        {
            var phone = _wide < 600;
            var head = new PanelContainer();
            var line = Ui.Row(10, Ui.Text(words, null, 14, 700, Plan && phone).Do(l => { if (Plan && phone) l.Grow(); }), more != "" ? Ui.Text(more, Look.Gold, 14, 700) : null, Plan && phone ? null : Ui.Space(), waits != "" ? Ui.Muted(waits) : null);
            if (phone) { foreach (var b in new Control[] { back, leave, go }) b.Grow(); head.AddChild(Ui.Pad(Ui.Col(8, line, Extra?.Invoke(), turn, Ui.Row(6, back, leave, go)), 12, 8)); }
            else { if (Extra?.Invoke() is { } away) line.AddChild(away); if (turn is not null) line.AddChild(turn.Wide(220)); line.With(back, leave, go); head.AddChild(Ui.Pad(line, 12, 8)); }
            _bar.AddChild(head);
            return;
        }
        var col = Ui.Col(8);
        if (!Small && _wide >= 900)
        {
            _bar.AddChild(Ui.Line());
            foreach (var (part, _, name) in Pairs.Where(p => Had(p.Part) > 0)) col.AddChild(Ui.Row(8, Ui.Text(name), Ui.Space(), Ui.Text(Count(part).ToString(), bad.Contains(part) ? Look.Red2 : null, 13, 700)));
        }
        if (!Plan) col.AddChild(Ui.Row(8, Ui.Text(words, null, 13, 700), Ui.Text(more, Look.Gold, 13, 700)));
        col.AddChild(Ui.Row(8, Ui.Chip(bad.Count > 0 ? "Not Legal" : "Legal", bad.Count > 0 ? Ui.Tone.Bad : Ui.Tone.Good), waits == "" ? Ui.Space() : null, waits != "" ? Ui.Text(waits, Look.Muted, 12, 500, true).Do(l => { l.Grow(); l.HorizontalAlignment = HorizontalAlignment.Right; }) : null));
        if (Extra?.Invoke() is { } extra) col.AddChild(extra);
        if (turn is not null) col.AddChild(turn);
        col.AddChild(Ui.Row(8, back.Grow(), leave.Grow()));
        go.CustomMinimumSize = new(0, App.Touch ? 46 : 40);
        col.AddChild(go.Grow());
        _bar.AddChild(Ui.Pad(col, 12, 8, 12, 12));
    }

    void Reset()
    {
        Deck = new(_first); _out = null;
        Restored?.Invoke();
        Moved?.Invoke(Deck);
        Deal();
    }

    async void Send()
    {
        if (_sent) return;
        _sent = true; _out = null;
        Deal();
        try { await Go(new(Deck), !Plan && _room["chooser"].Int == _me && !_room["chooser"].None ? _goFirst : null); }
        catch (ApiError e) { App.Say(e.Message, true); if (IsInstanceValid(this)) { _sent = false; Deal(); } }
    }

    async void TakeBack()
    {
        try { await Unready!(); _sent = false; if (IsInstanceValid(this)) Deal(); } catch (ApiError e) { App.Say(e.Message, true); }
    }

    // ---- cards change places ----
    void Pick(string part, int i, string id)
    {
        if (Ready_) return;
        if (!Swap)
        {
            var pair = Pairs.First(p => p.Part == part || p.Side == part);
            Deck.Part(part).Remove(id);
            Deck.Part(pair.Part == part ? pair.Side : pair.Part).Add(id);
            Moved?.Invoke(Deck);
            Deal();
            return;
        }
        if (part != "side") { _out = _out == (part, i) ? null : (part, i); Marks(); return; }
        if (_out is not { } from || (from.Part == "extra") != IsExtra(id)) return;
        (Deck.Part("side")[i], Deck.Part(from.Part)[from.At]) = (Deck.Part(from.Part)[from.At], id);
        _out = null;
        Moved?.Invoke(Deck);
        Deal();
    }
    void Marks() { foreach (var (cards, _) in _parts.Values) foreach (var c in cards.GetChildren()) if (c is Tile_ t) t.QueueRedraw(); }

    void Look_(string id)
    {
        _look = id;
        if (!_card.IsInsideTree()) return;
        _card.Clear();
        var card = Info(id);
        if (card["image"].Str is not { Length: > 0 } key) return;
        var w = (App.Touch ? 210 : 250) - 32f;
        _card.AddChild(Ui.Card(_game, key, "full").Do(c => c.CustomMinimumSize = new(w, w * CardArt.Tall)));
        _card.AddChild(Ui.Lines(card["name"].Str, null, 15, 700));
        if (card["type"].Str is { Length: > 0 } type) _card.AddChild(Ui.Lines(type, Look.Muted));
        if (card["text"].Str is { Length: > 0 } text) _card.AddChild(new LobbyText(_game, text));
    }

    public override void _UnhandledKeyInput(InputEvent e) { if (Plan && e is InputEventKey { Pressed: true, Keycode: Key.Escape } && !App.Covered) { Cancel!(); GetViewport().SetInputAsHandled(); } }

    /// <summary>A card of a part. A press moves it; held on a touch screen it shows large.</summary>
    partial class Tile_ : Button
    {
        readonly SideBoard _b = null!;
        readonly string _part = "", _id = "";
        readonly int _at;
        double _held = -1;
        bool _large;
        public Tile_() { }
        public Tile_(SideBoard b, string part, int at, string id, Vector2 size)
        {
            (_b, _part, _at, _id) = (b, part, at, id);
            CustomMinimumSize = size; MouseDefaultCursorShape = CursorShape.PointingHand; MouseFilter = MouseFilterEnum.Pass;
            foreach (var s in new[] { "normal", "hover", "pressed", "disabled", "hover_pressed" }) AddThemeStyleboxOverride(s, new StyleBoxEmpty());
            var card = b.Info(id);
            TooltipText = App.Touch ? "" : b.NameOf(id);
            if (card["image"].Str is { Length: > 0 } key) AddChild(Ui.Card(b._game, key).Do(c => { c.CustomMinimumSize = Vector2.Zero; Ui.Quiet(c); }).Fill());
            else AddChild(Ui.Lines(b.NameOf(id), Look.Muted, 10).Do(Ui.Quiet).Fill());
            var frame = new Control { MouseFilter = MouseFilterEnum.Ignore }.Fill();
            frame.Draw += () => { if (Mark is { } c) frame.DrawRect(new Rect2(1, 1, Size.X - 2, Size.Y - 2), c, false, 2); };
            AddChild(frame);
            Draw += frame.QueueRedraw;
            Pressed += () => { if (!_large) _b.Pick(_part, _at, _id); };
            MouseEntered += () => { if (!App.Touch) _b.Look_(_id); };
            ButtonDown += () => { _large = false; _held = App.Touch ? 0 : -1; SetProcess(App.Touch); if (App.Touch) _b.Look_(_id); };
            ButtonUp += () => { _held = -1; SetProcess(false); };
        }
        public override void _Ready() => SetProcess(false);
        Color? Mark => _b._out is not { } o ? null : o == (_part, _at) ? Look.Red2 : _part == "side" && (o.Part == "extra") == _b.IsExtra(_id) ? Look.Gold : null;
        public override void _Process(double delta)
        {
            if (_held < 0 || (_held += delta) < .4) return;
            _held = -1; _large = true;
            SetProcess(false);
            if (_b.Info(_id)["image"].Str is { Length: > 0 } key) LobbyDecks.Zoom(_b._game, key);
        }
    }
}
