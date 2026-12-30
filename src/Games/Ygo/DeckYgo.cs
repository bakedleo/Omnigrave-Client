using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Games.Ygo;

/// <summary>Yu-Gi-Oh! in Decks, the deck builder and Cards.</summary>
public sealed class YgoGame() : CardGame("ygo")
{
    static YgoGame() => Anime.Start();
    public override string Dress => Anime.On ? Anime.Tag : "";
    public override ILibraryPart Library() => new Library();
    public override IBuilderPart Builder(DeckEditor editor) => new DeckBuilding(editor);
    public override string CardBack => "data/card-back.jpg";
    public override IReadOnlyDictionary<string, string> MoreBacks { get; } = new Dictionary<string, string> { ["Anime"] = "data/card-back-anime.jpg" };
    public override (string, Func<Deck, string>)? DeckFile => (".ydk", d => Codes.Ydk(d.Zones, d.Name));
    public override IDeckSource Source { get; } = new OmegaSource();
    public override Action Import(Action done) => () => DeckPick.Import(done);
}

/// <summary>One open deck.</summary>
sealed class DeckBuilding(DeckEditor editor) : IBuilderPart
{
    Catalog _all = null!;
    readonly Filters _f = new();
    readonly CardLook _look = new(Catalog.Game, Find.Sorts, false, "S", "size.builder");
    bool _pool = Keep.Get(Catalog.Game, "pool", "1") == "1";
    List<Card> _found = [];
    Card? _picked;
    /// <summary>The part of the deck the picked card was clicked in, else empty.</summary>
    string _from = "";
    /// <summary>The picture an imported deck came with. Without one, or once its card is out, the first card stands for the deck.</summary>
    string _cover = "";
    string _format = "";
    Dictionary<string, int> _copies = [];
    DeckFrame? _frame;
    readonly Dictionary<string, DeckZone> _zones = [];

    public async Task Load() { _all = await Catalog.Load(); if (_picked is { } p) _picked = _all.Get(p.Id); }

    Format? Format => _all.FormatOf(editor.Deck.Format);
    string First(Zones z) => _all.InOrder([.. z.GetValueOrDefault("extra") ?? [], .. z.GetValueOrDefault("main") ?? []]).Select(id => _all.Get(id)?.Image ?? "").FirstOrDefault("");

    public (string? Cover, string? Line) Face(Zones zones)
    {
        var cover = _cover != "" && zones.All.Any(id => _all.Get(id)?.Image == _cover) ? _cover : First(zones);
        return (cover == "" ? null : cover, null);
    }

    public void Opened()
    {
        var deck = editor.Deck;
        if (deck.Cover is { } c && c != First(deck.Zones)) _cover = c;
        foreach (var part in new[] { "main", "extra", "side" })
            if (_picked is null && deck.Zones.TryGetValue(part, out var ids) && _all.InOrder(ids).Select(_all.Get).FirstOrDefault(x => x is not null) is { } first) (_picked, _from) = (first, part);
    }

    public void Fill(DeckFrame frame)
    {
        _frame = frame;
        frame.Use(_look, Search);
        frame.Grid.Widths = View.Widths;
        frame.Grid.Pick += i => { (_picked, _from) = (_found[i], ""); Card(); Marks(); frame.OpenCard(); };
        frame.Grid.Add += i => editor.Add(_found[i].Home, _found[i].Id);
        _zones.Clear();
        var col = Ui.Col(0);
        foreach (var z in editor.Parts)
        {
            var id = z["id"].Str;
            var part = new DeckZone(_all, id, z["name"].Str);
            part.Pick += c => { (_picked, _from) = (c, id); Card(); Marks(); frame.OpenCard(); };
            part.Remove += c => editor.Remove(id, c);
            part.Drop += (from, c) => { if (Fits(id, c)) editor.Move(from, id, c); };
            _zones[id] = part;
            col.AddChild(part);
        }
        // What is let go below the last part falls into it.
        if (col.GetChildCount() > 0) ((Control)col.GetChild(-1)).SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        col.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        frame.SetDeck(Ui.Scroll(col));
        editor.Changed += Changed;
        frame.TreeExiting += () => editor.Changed -= Changed;
        _format = "";
        Changed();
    }

    bool Fits(string part, string id) => _all.Get(id) is { } c && (part == "side" ? c.Frame != Frame.Skill : part == c.Home);

    void Changed()
    {
        var deck = editor.Deck;
        _copies = [];
        foreach (var id in deck.Zones.All) { var name = _all.Get(id)?.Name ?? id; _copies[name] = _copies.GetValueOrDefault(name) + 1; }
        foreach (var (id, part) in _zones)
        {
            var ids = editor.Part(id);
            var most = Most(id);
            part.Visible = most > 0 || ids.Count > 0;
            part.Show(ids, Format, most);
        }
        if (_format != deck.Format) { _format = deck.Format; Bar(); } else _frame!.Grid.Again();
        Card(); Marks();
    }
    int Most(string part) => Format?.Most.TryGetValue(part, out var n) == true ? n : editor.Parts.FirstOrDefault(z => z["id"].Str == part)["max"].IntOr(99);

    void Bar()
    {
        _frame!.SetFilters(View.Bar(_look, _all, _f, Format, false, Format?.Most.GetValueOrDefault("skill") > 0 ? [("skill", "Skill")] : [], Search, Bar));
        _frame.SetTools(Format is { Any: false } f ? CardUi.Chip(f.Name, _pool, on => { _pool = on; Keep.Set(Catalog.Game, "pool", on ? "1" : "0"); Search(); }) : null);
        Search();
    }

    void Search()
    {
        _found = Find.Cards(_all, _f, _look.Sort, _pool ? Format : null, Format);
        _frame!.Tally = _found.Count.ToString();
        _picked ??= _found.FirstOrDefault();
        _frame.Grid.Show(_found.Count, (i, t) => { var c = _found[i]; View.Tile(t, _all, Format, c); t.Count = _copies.GetValueOrDefault(c.Name); t.Picked = _picked?.Name == c.Name; t.Plus = App.Touch; }, _look);
        Card();
    }

    void Marks() { foreach (var (id, part) in _zones) part.Picked = _from == id ? _picked?.Id ?? "" : ""; _frame!.Grid.Again(); }

    void Card()
    {
        Control? acts = null;
        if (_picked is { } c)
        {
            // Where the card covers the deck, the buttons say how many are in.
            string In(string part) => editor.PartName(part) + (!_frame!.Aside && editor.Part(part).Count(id => _all.Get(id)?.Name == c.Name) is > 0 and var n ? $" · {n}" : "");
            var row = Ui.Flow(6, Ui.Button(In(c.Home), () => editor.Add(c.Home, c.Id), primary: true, size: Step.Small));
            if (c.Home != "skill" && Most("side") > 0) row.AddChild(Ui.Button(In("side"), () => editor.Add("side", c.Id), size: Step.Small));
            if (editor.Deck.Zones.All.Any(id => id != c.Id && _all.Get(id)?.Name == c.Name)) row.AddChild(Ui.Button("Use Artwork", UseArt, size: Step.Small));
            if (_from != "" && editor.Part(_from).Contains(c.Id)) row.AddChild(Ui.Button("Remove", () => editor.Remove(_from, c.Id), size: Step.Small));
            acts = row;
        }
        View.Show(_frame!.Pane, _all, _picked, editor.Deck.Format, a => { _picked = a; Card(); Marks(); }, acts);
    }

    /// <summary>Gives every copy in the deck the picture that is shown.</summary>
    void UseArt()
    {
        var c = _picked!;
        editor.Set(new(editor.Deck.Zones.Select(p => KeyValuePair.Create(p.Key, p.Value.Select(id => _all.Get(id)?.Name == c.Name ? c.Id : id).ToList()))));
    }

    // ---- import and export ----
    public string Placeholder => Codes.Placeholder;
    public string[] Endings => Codes.Endings;
    public async Task<List<string>?> Read(string text) => await Take(Codes.Read(_all, text));
    public async Task<List<string>?> Read(List<CardFile> files)
    {
        var got = Codes.Read(_all, files);
        if (got.Count < 2) return await Take(got.FirstOrDefault());
        App.Uncover();
        DeckPick.Show(_all, got, () => Route.Go("/ygo/decks"));
        return null;
    }
    async Task<List<string>?> Take(ReadDeck? got)
    {
        if (got is null) { App.Say(Codes.Nothing, true); return null; }
        if (got.Zones.Cards == 0) return got.Unknown;
        if (!await editor.Replace(got.Zones, got.Name)) return null;
        _cover = got.Saved?.Cover ?? _all.Get(got.Cover)?.Image ?? "";
        return got.Unknown;
    }
    public List<DeckForm> Write()
    {
        var z = new Zones(editor.Deck.Zones.Select(p => KeyValuePair.Create(p.Key, _all.InOrder(p.Value))));
        return [new("ydke", Codes.Ydke(z)), new(".ydk", Codes.Ydk(z, editor.Deck.Name), ".ydk"), new("YGO Omega", Omega.Write(z, editor.Deck.Cover ?? ""))];
    }
}

/// <summary>One part of a deck as small pictures in deck order. A press shows a card, a right-click takes one out, and cards can be dragged to another part.</summary>
partial class DeckZone : PanelContainer
{
    readonly Catalog _all = null!;
    readonly string _id = "";
    readonly Label _count = Ui.Text("", Look.Muted, 12, 700), _kinds = Ui.Muted("", 12);
    readonly PictureRows _rows = new();
    readonly StyleBoxFlat _box = LookTheme.Flat(Colors.Transparent, null, 12, 8);
    string _picked = "";
    public event Action<Card>? Pick;
    public event Action<string>? Remove;
    /// <summary>A card was dropped here: the part it came from and its id.</summary>
    public event Action<string, string>? Drop;

    public DeckZone() { }
    public DeckZone(Catalog all, string id, string name)
    {
        (_all, _id) = (all, id);
        _box.BorderColor = Look.Line; _box.BorderWidthTop = 1; _box.ContentMarginBottom = 12;
        AddThemeStyleboxOverride("panel", _box);
        MouseFilter = MouseFilterEnum.Pass;
        AddChild(Ui.Col(6, Ui.Row(8, Ui.Caps(name, Look.Text), _count, Ui.Space(), _kinds), _rows));
        MouseExited += () => Over(false);
    }

    public string Picked { set { if (_picked == value) return; _picked = value; foreach (var c in _rows.GetChildren().OfType<DeckPicture>()) c.Mark(value); } }

    public void Show(List<string> ids, Format? f, int most)
    {
        var order = _all.InOrder(ids);
        _count.Text = ids.Count.ToString();
        _count.AddThemeColorOverride("font_color", ids.Count > most ? Look.Red2 : Look.Muted);
        int s = ids.Count(id => _all.Get(id)?.Frame == Frame.Spell), t = ids.Count(id => _all.Get(id)?.Frame == Frame.Trap);
        _kinds.Text = _id is "extra" or "skill" || ids.Count == 0 ? "" : $"{ids.Count - s - t} M · {s} S · {t} T";
        while (_rows.GetChildCount() > order.Count) { var last = _rows.GetChild(_rows.GetChildCount() - 1); _rows.RemoveChild(last); last.QueueFree(); }
        while (_rows.GetChildCount() < order.Count) _rows.AddChild(new DeckPicture(_all, _id, c => Pick?.Invoke(c), id => Remove?.Invoke(id)));
        for (var i = 0; i < order.Count; i++) ((DeckPicture)_rows.GetChild(i)).Show(order[i], f, _picked);
    }

    void Over(bool on) { _box.BgColor = on ? Look.Gold.A(.08f) : Colors.Transparent; }
    internal bool Can(Variant data) { var ok = data.VariantType == Variant.Type.String && data.AsString().Split(':') is { Length: 2 } w && w[0] != _id; Over(ok); return ok; }
    internal void Take(Variant data) { Over(false); var w = data.AsString().Split(':'); Drop?.Invoke(w[0], w[1]); }
    public override bool _CanDropData(Vector2 at, Variant data) => Can(data);
    public override void _DropData(Vector2 at, Variant data) => Take(data);
    public override void _Notification(int what) { if (what == NotificationDragEnd) Over(false); }
}

/// <summary>Rows of small pictures that fill the width.</summary>
partial class PictureRows : Container
{
    const float Gap = 3;
    static float Least => App.Touch && !(App.Phone && !App.Upright) ? 58 : 52;
    float _high = 40;
    public PictureRows() { MouseFilter = MouseFilterEnum.Pass; SizeFlagsHorizontal = SizeFlags.ExpandFill; }
    public override Vector2 _GetMinimumSize() => new(Least, _high);
    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren) return;
        var cols = Math.Max(1, (int)((Size.X + Gap) / (Least + Gap)));
        var w = (Size.X - Gap * (cols - 1)) / cols;
        var h = MathF.Round(w * CardShape.Of(Catalog.Game).Tall);
        for (var i = 0; i < GetChildCount(); i++) FitChildInRect(GetChild<Control>(i), new(i % cols * (w + Gap), i / cols * (h + Gap), w, h));
        var high = Math.Max(40, (GetChildCount() + cols - 1) / cols * (h + Gap) - Gap);
        if (high != _high) { _high = high; UpdateMinimumSize(); }
    }
}

partial class DeckPicture : Control
{
    readonly Catalog _all = null!;
    readonly string _part = "";
    readonly CardArt _art = CardUi.Picture(Catalog.Game, "");
    readonly Control _over = new Control { MouseFilter = MouseFilterEnum.Ignore }.Fill();
    readonly Action<Card> _pick = _ => { };
    readonly Action<string> _remove = _ => { };
    string _id = "";
    Card? _card;
    Action<Control, Vector2>? _mark;
    bool _on;
    Vector2 _down = new(-1, -1), _at;
    ulong _since;
    bool _carried;

    public DeckPicture() { }
    public DeckPicture(Catalog all, string part, Action<Card> pick, Action<string> remove)
    {
        (_all, _part, _pick, _remove) = (all, part, pick, remove);
        MouseFilter = MouseFilterEnum.Pass;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        FocusMode = FocusModeEnum.All;
        FocusEntered += _over.QueueRedraw; FocusExited += _over.QueueRedraw;
        AddChild(_art.Fill()); AddChild(_over);
        SetProcess(false); SetProcessInput(false);
        _over.Draw += () =>
        {
            _mark?.Invoke(_over, Size);
            if (_card is null) _over.DrawRect(new Rect2(Vector2.Zero, Size).Grow(-.5f), Look.Red2, false, 1);
            if (_card is { Scripted: false }) _over.DrawRect(new(Size.X - 10, 2, 8, 8), Look.Red);
            if (_on || HasFocus(true)) _over.DrawRect(new Rect2(Vector2.Zero, Size).Grow(.5f), HasFocus(true) ? Look.Bright : Look.Gold, false, 2);
        };
    }

    public void Show(string id, Format? f, string picked)
    {
        _id = id;
        _card = _all.Get(id);
        _mark = _card is null ? null : View.Mark(_all, f, _card);
        _art.Show(_card is { Image: not "" } c ? DeckArt.CardPath(Catalog.Game, c.Image, "small") : "");
        TooltipText = App.Touch ? "" : _card?.Name ?? id;
        AccessibilityName = _card?.Name ?? id;
        QueueRedraw();
        Mark(picked);
    }
    public void Mark(string picked) { _on = picked == _id && picked != ""; _over.QueueRedraw(); }

    public override void _Draw()
    {
        DrawStyleBox(LookTheme.Flat(Look.Pn2, Look.Line), new(Vector2.Zero, Size));
        if (_card is not { Image: not "" }) DrawMultilineString(Look.Sans(700), new(3, 12), _card?.Name ?? "Not Found", HorizontalAlignment.Center, Size.X - 6, 9, 6, _card is null ? Look.Red2 : Look.Text);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true } k)
        {
            if (e.IsActionPressed("ui_accept")) { if (_card is not null) _pick(_card); }
            else if (k.Keycode == Key.Delete) _remove(_id);
            else if (CardTile.Way(e) is var way && way != default) Step(way);
            else return;
            AcceptEvent();
            return;
        }
        if (e is not InputEventMouseButton m) return;
        if (m is { ButtonIndex: MouseButton.Right, Pressed: true } && !App.Touch) { _remove(_id); AcceptEvent(); }
        if (m.ButtonIndex != MouseButton.Left) return;
        if (m.Pressed) { (_down, _at, _since) = (m.GlobalPosition, m.GlobalPosition, Time.GetTicksMsec()); SetProcess(App.Touch); SetProcessInput(true); return; }
        SetProcess(false); SetProcessInput(false);
        if (_down.X >= 0 && _down.DistanceTo(m.GlobalPosition) <= 8 && _card is not null) _pick(_card);
        _down = new(-1, -1);
    }

    /// <summary>To the picture beside, above or below, in this part of the deck or the next one.</summary>
    void Step(Vector2I way)
    {
        var from = GetGlobalRect().GetCenter();
        Node? page = this; while (page is not null and not ScrollContainer) page = page.GetParent();
        if (page is null) return;
        DeckPicture? best = null;
        var least = float.MaxValue;
        foreach (var p in page.FindChildren("*", nameof(Control), true, false).OfType<DeckPicture>())
        {
            var d = p.GetGlobalRect().GetCenter() - from;
            var (ahead, aside) = way.X != 0 ? (d.X * way.X, Math.Abs(d.Y)) : (d.Y * way.Y, Math.Abs(d.X));
            if (ahead < 4 || way.X != 0 && aside > 4) continue;
            var far = way.X != 0 ? ahead : ahead * 100 + aside;
            if (far < least) (best, least) = (p, far);
        }
        if (best is null) return;
        best.GrabFocus();
        ((ScrollContainer)page).EnsureControlVisible(best);
    }

    /// <summary>A finger that moves at once scrolls; one that rests takes the card up.</summary>
    public override void _Process(double delta)
    {
        if (_down.X < 0 || _down.DistanceTo(_at) > 8) { SetProcess(false); return; }
        if (Time.GetTicksMsec() - _since < 350) return;
        // From here on the page under it keeps still.
        MouseFilter = MouseFilterEnum.Stop;
        ForceDrag(Carry(out var shown), shown);
    }
    public override void _Input(InputEvent e) { if (e is InputEventMouseMotion m) _at = m.GlobalPosition; }
    public override void _Notification(int what) { if (what != NotificationDragEnd || !_carried) return; _carried = false; SetProcess(false); SetProcessInput(false); MouseFilter = MouseFilterEnum.Pass; }

    DeckZone? Zone { get { Node? n = this; while (n is not null and not DeckZone) n = n.GetParent(); return n as DeckZone; } }
    public override Variant _GetDragData(Vector2 at)
    {
        if (App.Touch) return default;
        var data = Carry(out var shown);
        SetDragPreview(shown);
        return data;
    }
    string Carry(out Control shown)
    {
        _down = new(-1, -1); _carried = true; SetProcess(false);
        var p = CardUi.Picture(Catalog.Game, _card?.Image ?? "");
        p.Size = Size; p.Position = -Size / 2;
        shown = new Control { MouseFilter = MouseFilterEnum.Ignore }.With(p);
        return $"{_part}:{_id}";
    }
    public override bool _CanDropData(Vector2 at, Variant data) => Zone?.Can(data) == true;
    public override void _DropData(Vector2 at, Variant data) => Zone?.Take(data);
}
