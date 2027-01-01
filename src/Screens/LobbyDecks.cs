using Godot;

namespace Omnigrave.Screens;

/// <summary>A list that only makes the rows in sight. Each row has its place; a width of 0 fills the list.</summary>
public partial class RowsInSight : ScrollContainer
{
    readonly Control _all = new() { MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    List<(Rect2 At, Func<Control> Make)> _rows = [];
    readonly Dictionary<int, Control> _shown = [];
    readonly bool _sideways;

    public RowsInSight() : this(false) { }
    public RowsInSight(bool sideways)
    {
        _sideways = sideways;
        var on = App.Touch ? ScrollMode.ShowNever : ScrollMode.Auto;
        HorizontalScrollMode = sideways ? on : ScrollMode.Disabled;
        VerticalScrollMode = sideways ? ScrollMode.Disabled : on;
        SizeFlagsHorizontal = SizeFlags.ExpandFill; SizeFlagsVertical = SizeFlags.ExpandFill; ScrollDeadzone = 8;
        AddChild(_all);
        GetVScrollBar().ValueChanged += _ => Look_();
        GetHScrollBar().ValueChanged += _ => Look_();
        Resized += Look_;
        _all.Resized += Look_;
    }

    /// <summary>Other rows. The place in the list stays.</summary>
    public void Show(List<(Rect2 At, Func<Control> Make)> rows)
    {
        _rows = rows;
        foreach (var c in _shown.Values) c.QueueFree();
        _shown.Clear();
        _all.CustomMinimumSize = rows.Count == 0 ? Vector2.Zero : _sideways ? new(rows.Max(r => r.At.End.X), rows.Max(r => r.At.End.Y)) : new(0, rows.Max(r => r.At.End.Y));
        Look_();
    }

    /// <summary>Rows of one height under each other.</summary>
    public void Show(IEnumerable<(float High, Func<Control> Make)> rows)
    {
        var y = 0f;
        Show([.. rows.Select(r => { var at = new Rect2(0, y, 0, r.High); y += r.High; return (at, r.Make); })]);
    }

    /// <summary>Brings a row into sight.</summary>
    public void Reveal(int i)
    {
        if (i < 0 || i >= _rows.Count) return;
        var at = _rows[i].At;
        if (_sideways) { if (at.Position.X < ScrollHorizontal || at.End.X > ScrollHorizontal + Size.X) SetDeferred("scroll_horizontal", (int)Math.Max(0, at.Position.X - Math.Max(0, (Size.X - at.Size.X) / 2))); }
        else if (at.Position.Y < ScrollVertical || at.End.Y > ScrollVertical + Size.Y) SetDeferred("scroll_vertical", (int)Math.Max(0, at.Position.Y - Size.Y / 2));
    }

    void Look_()
    {
        const float more = 160;
        var sight = new Rect2(ScrollHorizontal - more, ScrollVertical - more, Size.X + 2 * more, Size.Y + 2 * more);
        for (var i = 0; i < _rows.Count; i++)
        {
            var at = _rows[i].At;
            if (at.Size.X == 0) at.Size = new(_all.Size.X, at.Size.Y);
            var seen = at.Intersects(sight);
            if (_shown.TryGetValue(i, out var c))
            {
                if (seen) c.Size = at.Size; else { c.QueueFree(); _shown.Remove(i); }
            }
            else if (seen)
            {
                c = _rows[i].Make();
                _all.AddChild(c);
                c.Position = at.Position;
                c.Size = at.Size;
                _shown[i] = c;
            }
        }
    }
}

/// <summary>Choosing a deck for a table: the player's decks, and what is in the chosen one.</summary>
public partial class LobbyDecks : Control
{
    public enum Shape { Beside, Stacked, Page }

    readonly string _game;
    readonly Shape _shape;
    readonly TableFit _fit;
    readonly Label _count = Ui.Text("", Look.Text, 13, 700);
    RowsInSight _list = null!, _cards = null!;
    PanelContainer _browse = null!;
    VBoxContainer _detail = null!;
    string _search = "", _zone = "", _filter = "", _focus = "", _face = "";
    static readonly Dictionary<string, J> Previews = [];
    List<MyDeck> _decks = [];
    bool _locked, _loaded;

    /// <summary>The chosen deck, or null.</summary>
    public MyDeck? Selected { get; private set; }
    public event Action? Picked;
    public IReadOnlyList<MyDeck> All => _decks;
    public List<MyDeck> Playable => [.. _decks.Where(_fit.Playable)];
    public bool Fits(MyDeck d) => _fit.Playable(d);
    public string Why(MyDeck d) => _fit.Why(d);

    public LobbyDecks() : this("", "", false, Shape.Beside) { }
    public LobbyDecks(string game, string format, bool locked, Shape shape)
    {
        (_game, _shape, _locked) = (game, shape, locked);
        _fit = new(game, () => { if (IsInstanceValid(this)) Again(); }) { Format = format };
        MouseFilter = MouseFilterEnum.Pass;
        SizeFlagsHorizontal = SizeFlags.ExpandFill; SizeFlagsVertical = SizeFlags.ExpandFill;
    }

    public override void _EnterTree() { DeckBook.Changed += Again; }
    public override void _ExitTree() { DeckBook.Changed -= Again; }

    public override void _Ready()
    {
        var search = Ui.Input("Search Decks", "", s => { _search = s.Trim(); List(); });
        var manage = Ui.Button("Manage Decks", () => Route.Go($"/{_game}/decks"), size: Step.Small);
        _list = new(_shape != Shape.Beside);
        // Long names take a second line, which the width of the list decides.
        var was = 0f;
        _list.Resized += () => { if (_shape == Shape.Beside && _list.Size.X != was) { was = _list.Size.X; Callable.From(() => { if (IsInstanceValid(this) && IsInsideTree()) List(); }).CallDeferred(); } };
        _browse = Ui.Panel(null, new Control());
        Container all;
        if (_shape == Shape.Beside)
        {
            var library = Ui.Panel("Decks", Ui.Col(0, Ui.Pad(search, 10, 10), _list, App.It.Size.Y < 500 ? null : Ui.Pad(manage.Do(b => b.SizeFlagsHorizontal = SizeFlags.ExpandFill), 10, 10)), _count);
            library.SizeFlagsHorizontal = SizeFlags.Fill;
            all = Ui.Row(10, library.Wide(Mathf.Clamp(App.It.Size.X * .22f, 200, 320)), _browse.Grow(true));
        }
        else
        {
            var library = Ui.Panel(null, Ui.Col(6, Ui.Pad(Ui.Row(8, search, manage), 10, 8, 10, 0).Finger(), _list.High(StripHigh)));
            library.SizeFlagsVertical = SizeFlags.Fill;
            all = Ui.Col(10, library, _browse.Grow(true).High(_shape == Shape.Page ? App.It.Size.X < 600 ? 400 : 300 : 0));
        }
        AddChild(all.Fill());
        all.MinimumSizeChanged += () => CustomMinimumSize = new(0, _shape == Shape.Page ? all.GetCombinedMinimumSize().Y : 0);
        CustomMinimumSize = new(0, _shape == Shape.Page ? all.GetCombinedMinimumSize().Y : 0);
        var timer = new Timer { WaitTime = 60, Autostart = true };
        timer.Timeout += () => Load(true);
        AddChild(timer);
        if (DeckBook.Known) Again();
        else { List(); Browse(); }
        Load(false);
    }

    const float StripRow = 58, StripHigh = 3 * StripRow + 8;

    async void Load(bool quiet)
    {
        try { await DeckBook.Load(); } catch (ApiError e) { if (!quiet) App.Say(e.Message, true); }
        if (IsInstanceValid(this) && !_loaded) Again();
    }

    /// <summary>Another format, or the seat got ready.</summary>
    public void Set(string format, bool locked)
    {
        if (_fit.Format == format && _locked == locked) return;
        _fit.Format = format; _locked = locked;
        Again();
    }

    void Again()
    {
        if (!IsNodeReady()) return;
        _loaded = DeckBook.Known;
        _decks = MyDecks.Of(_game);
        _fit.Ask(_decks);
        if (Selected is not null && !_locked) Selected = MyDecks.Get(Selected.Id) is { } now && Fits(now) ? now : null;
        // The deck shown on Home is the one chosen here, until the player takes another. Home shows the first one when none was ever picked.
        if (Selected is null && !_locked && ((MyDecks.Get(Settings.More.GetValueOrDefault(_game + ".home.deck", "")) is { } had && had.Game == _game ? had : _decks.FirstOrDefault()) is { } last) && Fits(last)) Selected = last;
        List();
        Browse();
        Picked?.Invoke();
    }

    /// <summary>Takes a deck without asking, for a lobby that was already ready when it was opened again.</summary>
    public void Choose(MyDeck d)
    {
        Settings.More[_game + ".home.deck"] = d.Id;
        Settings.Save();
        Selected = d; _zone = _filter = _focus = _face = "";
        if (!IsNodeReady()) return;
        List();
        Browse();
        Picked?.Invoke();
    }

    // ---- the list ----
    bool _revealed;
    int _chosen = -1;
    void List()
    {
        var shown = _decks.OrderBy(d => !Fits(d)).Where(d => $"{d.Name} {Games.For(_game).DeckLine(d.Data)}".Contains(_search, StringComparison.OrdinalIgnoreCase)).ToList();
        _count.Text = _decks.Count(Fits).ToString();
        var synced = _decks.Any(d => d.Source != "");
        List<(Rect2, Func<Control>)> rows = [];
        float x = 0, y = 0;
        _chosen = -1;
        foreach (var (title, items) in new[] { ("My Decks", shown.Where(d => d.Source == "").ToList()), ("Synced Decks", shown.Where(d => d.Source != "").ToList()) })
        {
            if (items.Count == 0) continue;
            if (synced)
            {
                if (_shape == Shape.Beside) { rows.Add((new(0, y, 0, 30), () => Head(title, items.Count))); y += 30; }
                else { rows.Add((new(x, 0, 116, StripHigh - 8), () => Head(title, items.Count))); x += 116; }
            }
            for (var i = 0; i < items.Count; i++)
            {
                var d = items[i];
                if (d.Id == Selected?.Id) _chosen = rows.Count;
                if (_shape == Shape.Beside) { var high = Long(d) ? 66 : 53; rows.Add((new(0, y, 0, high), () => Row(d))); y += high; }
                else { rows.Add((new(x + i / 3 * 196, i % 3 * StripRow, 196, StripRow), () => Row(d))); if (i == items.Count - 1) x += (i / 3 + 1) * 196; }
            }
        }
        if (rows.Count == 0) rows.Add((new(0, 0, _shape == Shape.Beside ? 0 : 200, 40), () => Ui.Pad(Ui.Muted(_loaded ? "No decks" : "Loading"), 12, 8)));
        _list.Show(rows);
        if (_chosen >= 0 && !_revealed) { _revealed = true; GetTree().CreateTimer(.1).Timeout += () => { if (IsInstanceValid(this)) _list.Reveal(_chosen); }; }
    }

    Control Head(string title, int count)
    {
        var p = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Pn2, null, 12));
        return p.With(_shape == Shape.Beside ? Ui.Row(Ui.Text(title, null, 13, 700), Ui.Space(), Ui.Muted(count.ToString()))
            : Ui.Col(4, Ui.Text(title, null, 13, 700), Ui.Muted(count.ToString())).Do(c => c.Alignment = BoxContainer.AlignmentMode.Center));
    }

    /// <summary>A name that needs two lines in the list beside the cards. The mark of the chosen deck takes its room from every row.</summary>
    bool Long(MyDeck d)
    {
        if (_list.Size.X < 120 || d.Name.Length < 14) return false;
        var l = Ui.Text(d.Name, null, 13, 700);
        AddChild(l);
        var wide = l.GetMinimumSize().X;
        RemoveChild(l); l.Free();
        return wide > _list.Size.X - 94;
    }

    Control Row(MyDeck d)
    {
        var (on, why, can) = (d.Id == Selected?.Id, _fit.Why(d), Fits(d));
        var under = why != "" ? why : d.Source != "" ? "Synced · " + d.Source : Games.For(_game).DeckLine(d.Data) is { Length: > 0 } line ? line : d.Zones.Cards + " cards";
        var words = Ui.Col(1, _shape == Shape.Beside && !Long(d) ? Ui.Text(d.Name, on ? Look.Gold2 : null, 13, 700, true) : TwoLines(d.Name, on ? Look.Gold2 : null, 700, _shape != Shape.Beside && (d.Source != "" || why != "") ? 1 : 2),
            _shape == Shape.Beside || d.Source != "" ? Ui.Text(under, Look.Muted, 12, 500, true) : why != "" ? TwoLines(under, Look.Muted, 500).Do(l => l.AddThemeFontSizeOverride("font_size", Look.Px(11))) : null).Grow().Middle();
        var row = Ui.Item(Ui.Row(10, Cover(d, _shape == Shape.Beside ? 32 : 28), words, on ? Ui.Icon("check", 15, Look.Gold) : null), () => { if (!_locked && Fits(d)) Choose(d); }, on);
        row.Disabled = !can || _locked && !on;
        if (!can) row.Modulate = new(1, 1, 1, .5f); else if (_locked && !on) row.Modulate = new(1, 1, 1, .65f);
        row.TooltipText = why;
        row.Draw += () => row.DrawRect(new(0, row.Size.Y - 1, row.Size.X, 1), Look.Line.A(.6f));
        return row;
    }

    /// <summary>Up to two lines, then an ellipsis.</summary>
    static Label TwoLines(string text, Color? color, int weight, int most = 2) => Ui.Lines(text, color, 13, weight).Do(l => { l.MaxLinesVisible = most; l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimWordEllipsis; });

    static Control Cover(MyDeck d, float wide)
    {
        var none = d.Data["cover"].Str == "" && !Games.For(d.Game).DrawsDecks;
        var box = new PanelContainer { CustomMinimumSize = new(wide, wide * CardArt.Tall), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeStyleboxOverride("panel", none ? LookTheme.Flat(Look.Bg1) : new StyleBoxEmpty());
        return box.With(none ? Ui.Icon("deck", 16, Look.Dim) : new DeckArt(d.Game, d.Data));
    }

    // ---- what is in it ----
    /// <summary>An entry may say more after the card, as ID@...: the card is what comes before.</summary>
    static string CardOf(string entry) => entry.IndexOf('@') is > 0 and var at ? entry[..at] : entry;

    void Browse()
    {
        _browse.Clear();
        var d = Selected;
        var side = d is not null && _game != "keyforge" && MyDecks.HasSide(d);
        var head = Ui.Row(8);
        if (d is null) head.AddChild(Ui.Title("Deck Preview", 17)); else head.AddChild(Ui.Text(d.Name, null, 14, 700, true));
        if (d is null) head.AddChild(Ui.Space());
        if (d is not null && side)
        {
            if (d.Sided is not null)
            {
                head.AddChild(Ui.Chip("Sided " + DeckBook.SidedBy(d.Data), Ui.Tone.On));
                head.AddChild(Ui.Button("Restore", () => { if (!_locked) App.Try(() => MyDecks.KeepSide(d, null)); }, "undo", size: Step.Small).Do(b => b.Disabled = _locked));
            }
            head.AddChild(Ui.Button("Side Deck", () => LobbySide.Open(d.Data), "swap", size: Step.Small).Do(b => b.Disabled = _locked));
        }
        if (Size.X > 500 || Size.X == 0) head.AddChild(Ui.Row(5, Ui.Icon("lock", 12, Look.Muted), Ui.Muted("Only You", 11)));
        var bar = new PanelContainer { CustomMinimumSize = new(0, 46) };
        bar.AddThemeStyleboxOverride("panel", LookTheme.Pad(new RuleBox(), 16));
        var col = Ui.Col(0, bar.With(head));
        _browse.AddChild(col);
        if (d is null) { col.AddChild(new CenterContainer { MouseFilter = MouseFilterEnum.Pass }.Grow(true).With(Ui.Text("Choose a Deck", null, 19, 650))); return; }

        var zones = d.Played.Where(z => z.Value.Count > 0).Select(z => (z.Key, Cards: z.Value.Select(CardOf).ToList())).ToList();
        if (zones.All(z => z.Key != _zone)) _zone = "";
        var tabs = Ui.Flow(5);
        var group = new ButtonGroup();
        void Tab(string id, string name) => tabs.AddChild(Ui.Button(name, () => { _zone = id; _focus = _face = ""; Cards(zones); }, size: Step.Small).Do(b => { b.ToggleMode = true; b.ButtonGroup = group; b.ButtonPressed = _zone == id; }));
        Tab("", "All " + zones.Sum(z => z.Cards.Count));
        foreach (var z in zones) Tab(z.Key, $"{Session.Game(_game)["zones"].FirstOrDefault(x => x["id"].Str == z.Key)["name"].Or(z.Key)} {z.Cards.Count}");
        _cards = new();
        _detail = Ui.Col(6).Grow();
        var scroll = Ui.Scroll(_detail);
        // A phone held sideways has room for the cards and little else.
        var low = _shape == Shape.Beside && App.It.Size.Y < 500;
        if (!low) col.AddChild(Ui.Pad(tabs, 10, 9)); else { tabs.QueueFree(); _filter = ""; }
        col.AddChild(Ui.Pad(Ui.Row(12, Ui.Col(7, low ? null : Ui.Input("Search Cards", _filter, s => { _filter = s.Trim(); Cards(zones); }), _cards).Grow(true, 1), scroll.Grow(true, .93f)), 12, 0, 12, 12).GrowDown());
        Cards(zones);
        Preview(d, [.. zones.SelectMany(z => z.Cards).Distinct().Where(id => !Previews.ContainsKey(_game + " " + id))], zones);
    }

    J Info(string id) => Previews.GetValueOrDefault(_game + " " + id);

    async void Preview(MyDeck d, List<string> ids, List<(string Key, List<string> Cards)> zones)
    {
        if (ids.Count == 0) return;
        try
        {
            for (var i = 0; i < ids.Count; i += 256)
                foreach (var c in await Api.Post($"/games/{_game}/preview", new Body { ["ids"] = ids.Skip(i).Take(256).ToList() })) Previews[_game + " " + c["id"].Str] = c;
        }
        // The numbers of the cards still show.
        catch (ApiError) { return; }
        if (IsInstanceValid(this) && Selected?.Id == d.Id) Cards(zones);
    }

    void Cards(List<(string Key, List<string> Cards)> zones)
    {
        var counts = zones.Where(z => _zone == "" || z.Key == _zone).SelectMany(z => z.Cards).GroupBy(id => id).Select(g => (Id: g.Key, N: g.Count()))
            .Where(c => $"{c.Id} {Info(c.Id)["name"].Str}".Contains(_filter, StringComparison.OrdinalIgnoreCase)).ToList();
        if (counts.All(c => c.Id != _focus)) { _focus = counts.FirstOrDefault().Id ?? ""; _face = ""; }
        var pictures = App.It.Size is { X: > 640, Y: >= 500 };
        if (counts.Count == 0) _cards.Show([(40f, () => Ui.Pad(Ui.Muted("No cards"), 0, 8))]);
        else _cards.Show(counts.Select(c => (44f, (Func<Control>)(() =>
        {
            var info = Info(c.Id);
            var on = c.Id == _focus;
            var art = pictures && info["image"].Str != "" ? Ui.Card(_game, info["image"].Str) : null;
            if (art is not null) { art.CustomMinimumSize = new(28, 40); art.SizeFlagsVertical = SizeFlags.ShrinkCenter; }
            var b = Ui.Item(Ui.Row(7, art, TwoLines(info["name"].Or(c.Id), on ? Look.Gold2 : null, 500), Ui.Text("×" + c.N, on ? Look.Gold2 : null, 13, 700)), () => { _focus = c.Id; _face = ""; Cards(zones); }, on);
            b.Draw += () => b.DrawRect(new(0, b.Size.Y - 1, b.Size.X, 1), Look.Line.A(.6f));
            return b;
        }))));
        Detail();
    }

    void Detail()
    {
        _detail.Clear();
        if (_focus == "") return;
        var front = Info(_focus);
        List<J> faces = front["faces"].Count > 0 ? [front, .. front["faces"]] : [];
        var card = faces.FirstOrDefault(f => f["id"].Str == _face) is { None: false } f ? f : front;
        if (faces.Count > 0)
            _detail.AddChild(new CenterContainer { MouseFilter = MouseFilterEnum.Pass }.With(Ui.Choice(faces.Select((x, i) => (x["id"].Str, i == 0 ? "Front" : x["type"].Str + (faces.Count > 2 ? " " + i : ""))), card["id"].Str, id => { _face = id; Callable.From(Detail).CallDeferred(); })));
        if (card["image"].Str is { Length: > 0 } key)
        {
            var big = new Button { ThemeTypeVariation = "Ghost", MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = "Enlarge", SizeFlagsHorizontal = SizeFlags.ShrinkCenter }.With(Ui.Card(_game, key, "full").Fill());
            foreach (var state in new[] { "normal", "hover", "pressed" }) big.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
            big.Pressed += () => Zoom(_game, key);
            void Fit()
            {
                var room = _detail.GetParent<Control>().Size;
                var w = Math.Max(70, Math.Min(Math.Min(room.X - 4, room.Y * .6f), App.It.Size.Y * .32f));
                big.CustomMinimumSize = new(w, w * CardArt.Tall);
            }
            _detail.AddChild(big);
            Fit();
            var scroll = _detail.GetParent<Control>();
            scroll.Resized += Fit;
            big.TreeExiting += () => scroll.Resized -= Fit;
        }
        Label Middle(Label l) { l.HorizontalAlignment = HorizontalAlignment.Center; return l; }
        _detail.AddChild(Middle(Ui.Lines(card["name"].Or(_focus), null, 15, 700)));
        _detail.AddChild(Middle(Ui.Lines(Games.For(_game).CardLine(card), Look.Muted)));
        var stats = string.Join("   ", new[] { card["atk"].Str is { Length: > 0 } a ? "ATK " + a : "", card["def"].Str is { Length: > 0 } df ? "DEF " + df : "" }.Where(x => x != ""));
        if (stats != "") _detail.AddChild(Middle(Ui.Lines(stats, null, 12, 700)));
        if (card["text"].Str is { Length: > 0 } text) _detail.AddChild(Games.For(_game).CardWords(text) ?? new LobbyText(_game, text));
    }

    /// <summary>One card, as large as the screen allows. A press closes it.</summary>
    public static void Zoom(string game, string key)
    {
        var room = App.It.Size - new Vector2(32, 40);
        var w = Math.Min(Math.Min(room.X, room.Y / CardArt.Tall), 620);
        Action close = () => { };
        var b = new Button { CustomMinimumSize = new(w, w * CardArt.Tall), MouseDefaultCursorShape = CursorShape.PointingHand }.With(Ui.Card(game, key, "full").Fill());
        foreach (var state in new[] { "normal", "hover", "pressed", "focus" }) b.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        b.Pressed += () => close();
        close = App.Dialog(null, b, w);
        if (b.GetParent()?.GetParent() is PanelContainer p) p.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
    }
}

/// <summary>A card's text with the game's symbols, such as {W}, as pictures.</summary>
public partial class LobbyText : RichTextLabel
{
    public LobbyText() { }
    public LobbyText(string game, string text)
    {
        FitContent = true; ScrollActive = false; SizeFlagsHorizontal = SizeFlags.ExpandFill; MouseFilter = MouseFilterEnum.Pass;
        AddThemeColorOverride("default_color", Look.Muted);
        AddText(text);
        if (text.Contains('{')) Symbols(game, text);
    }

    static readonly Dictionary<string, Texture2D?> Known = [];

    async void Symbols(string game, string text)
    {
        List<(string Text, Texture2D? Sign)> parts = [];
        try
        {
            var signs = (await Content.Json(game, "client/skin.json"))["symbols"];
            var end = 0;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, @"\{([A-Za-z0-9]+)\}"))
            {
                var code = signs.Pairs.FirstOrDefault(p => p.Name == m.Groups[1].Value || p.Value.Str == m.Groups[1].Value).Name;
                if (code is null) continue;
                var key = $"{game} {code}";
                if (!Known.ContainsKey(key))
                    try { Known[key] = Art.Decode(await Content.Bytes(game, $"data/symbols/{Api.Part(code)}.webp")) is { } image ? ImageTexture.CreateFromImage(image) : null; }
                    catch (ApiError) { Known[key] = null; }
                parts.Add((text[end..m.Index], null));
                parts.Add((signs[code].Str, Known[key]));
                end = m.Index + m.Length;
            }
            parts.Add((text[end..], null));
        }
        catch (ApiError) { return; }
        if (!IsInstanceValid(this)) return;
        Clear();
        foreach (var (words, sign) in parts) if (sign is null) AddText(words); else AddImage(sign, 15, 15, null, InlineAlignment.Center);
    }
}
