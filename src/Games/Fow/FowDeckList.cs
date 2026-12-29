using Godot;

namespace Omnigrave.Games.Fow;

/// <summary>
/// The deck panel's cards: Main and Side, each with its parts, as names or as pictures. Rows can be dragged into another order or to the same part of the other section;
/// with Ctrl a copy is made. On a touch screen a held row starts the drag.
/// </summary>
public partial class FowDeckList : VBoxContainer
{
    static readonly string[] MainParts = ["ruler", "subruler", "main", "stone"], SideBase = ["sideRuler", "sideSub", "sideMain", "sideStone"], SideMore = ["sideRune", "sideStranger", "sideExtra", "sideEx"];

    readonly FowCatalog _cards = null!;
    readonly FowDeckView _view = FowDeckView.Load();
    readonly List<Part> _parts = [];
    Dictionary<string, List<string>> _zones = [];
    readonly VBoxContainer _list = Ui.Col(0), _head = Ui.Col(0);
    readonly Control _tools = Ui.Row();
    ScrollContainer _scroll = null!;
    Carried? _drag;
    (string Zone, string? Before)? _over;

    public Action<FowCard> Pick = _ => { };
    public Action<string, string> Plus = (_, _) => { }, Minus = (_, _) => { };
    public Action<Dictionary<string, List<string>>> Change = _ => { };

    sealed record Carried(string Zone, string Id, bool One);
    sealed record Part(string Section, string Zone, Control Head, Control End, Drop Slot);

    public FowDeckList() { }
    public FowDeckList(FowCatalog cards)
    {
        _cards = cards;
        this.Grow(true);
        AddThemeConstantOverride("separation", 0);
        // A phone has no height to spare: there the choices scroll away with the cards.
        _scroll = Ui.Scroll(App.Phone ? Ui.Col(0, _tools, _list) : _list);
        // The names of the section and part in sight stay at the top.
        var top = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore }.Fill().With(_head.Do(h => { h.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); h.MouseFilter = MouseFilterEnum.Ignore; }));
        var hold = new Control { MouseFilter = MouseFilterEnum.Pass, ClipContents = true }.Grow(true).With(_scroll.Fill(), top);
        this.With(App.Phone ? null : _tools, hold);
        _scroll.GetVScrollBar().ValueChanged += _ => Stick();
        _scroll.Resized += Stick;
        Tools();
    }

    /// <summary>The zones in the order on the screen, which is what an export writes.</summary>
    public Dictionary<string, List<string>> Shown() => _zones.ToDictionary(z => z.Key, z => _view.Order(_cards, z.Value));

    public void Show(IReadOnlyDictionary<string, List<string>> zones)
    {
        _zones = zones.ToDictionary(z => z.Key, z => z.Value);
        Fill();
    }

    void Set(Action change) { change(); _view.Save(); Tools(); Fill(); }

    void Tools()
    {
        _tools.Clear();
        var row = Ui.Flow(8,
            Ui.Row(6, Ui.Muted("Sort", 12), Ui.Select(FowDeckView.Sorts, _view.Sort, v => Set(() => _view.Sort = v)).Wide(100)).Grow(),
            Ui.Row(6, Ui.Muted("Group", 12), Ui.Select(FowDeckView.Groups, _view.Group, v => Set(() => _view.Group = v)).Wide(100)).Grow(),
            Ui.Choice([(false, "Names"), (true, "Art")], _view.Art, v => Set(() => _view.Art = v)),
            FowParts.Press("Stack", _view.Stack, () => Set(() => _view.Stack = !_view.Stack)),
            _view.Art ? Ui.Choice([("S", "S"), ("M", "M"), ("L", "L")], _view.Zoom, v => Set(() => _view.Zoom = v)) : null);
        _tools.AddChild(Ui.Pad(row.Grow(), 12, 4, 12, 8));
    }

    string Text(string zone) => string.Join('\n', _zones.GetValueOrDefault(zone, []).Select(id => _cards.Get(id)?.Text ?? ""));

    void Fill()
    {
        var at = _scroll.ScrollVertical;
        _list.Clear();
        _parts.Clear();
        _over = null;
        // A ruler or sub-ruler opens the special decks. They also show while they hold cards.
        var leaders = Text("ruler") + "\n" + Text("subruler");
        bool Opens(string zone) => zone switch { "rune" => leaders.Contains("[Divinity]"), "stranger" => leaders.Contains("[Stranger]"), "extra" => leaders.Contains("[Grimoire]"), "ex" => leaders.Contains("EX Deck ("), _ => false };
        bool Holds(string zone) => _zones.GetValueOrDefault(zone) is { Count: > 0 };
        var known = Session.Game("fow")["zones"].Select(z => z["id"].Str).ToList();
        Section("Main", [.. MainParts, .. known.Where(z => !MainParts.Contains(z) && !z.StartsWith("side") && (Holds(z) || Opens(z)))]);
        Section("Side", [.. SideBase, .. SideMore.Where(z => Holds(z) || Opens(FowDeckView.Partner(z)!))]);
        _list.AddChild(new Control { CustomMinimumSize = new(0, 12), MouseFilter = MouseFilterEnum.Ignore });
        Callable.From(() => { if (IsInstanceValid(this)) { _scroll.ScrollVertical = at; Stick(); } }).CallDeferred();
    }

    void Section(string name, List<string> zones)
    {
        _list.AddChild(SectionHead(name));
        foreach (var zone in zones) Zone(name, zone);
    }

    Control SectionHead(string name)
    {
        var count = _zones.Where(z => z.Key.StartsWith("side") == (name == "Side")).Sum(z => z.Value.Count);
        var p = new PanelContainer { CustomMinimumSize = new(0, 32), MouseFilter = MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", new SectionBox());
        return p.With(Ui.Pad(Ui.Row(Ui.Title(name.ToUpperInvariant(), 13, Look.Gold), Ui.Space(), Ui.Title(count.ToString(), 15, Look.Gold2)), 12, 0));
    }

    Control ZoneHead(string zone)
    {
        var info = Session.Game("fow")["zones"].FirstOrDefault(z => z["id"].Str == zone);
        int n = _zones.GetValueOrDefault(zone)?.Count ?? 0, min = info["min"].Int, max = info["max"].Int;
        // One ruler counts, three only with Tag or Partner.
        var single = zone == "ruler" && Text("ruler") is var t && !t.Contains("[Tag]") && !t.Contains("[Partner]");
        if (single) max = 1;
        var size = single ? "of 1" : max >= 1000 ? "no limit" : min == max ? $"of {max}" : $"of {min}-{max}";
        var name = zone switch
        {
            "ruler" or "sideRuler" => "Ruler", "subruler" or "sideSub" => "Sub-Ruler", "main" or "sideMain" => "Deck", "stone" or "sideStone" => "Magic Stones", "rune" or "sideRune" => "Rune Deck",
            "stranger" or "sideStranger" => "Stranger Deck", "extra" or "sideExtra" => "Extra Deck", "ex" or "sideEx" => "EX Deck", _ => info["name"].Str
        };
        var head = new Drop(this, zone, null) { CustomMinimumSize = new(0, 30) };
        head.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Bg2));
        return head.With(Ui.Pad(Ui.Row(Ui.Caps(name), Ui.Space(), Ui.Text(n.ToString(), n < min || n > max ? Look.Red2 : Look.Text, 13, 700), Ui.Text(size, Look.Dim)), 12, 0).Do(Ui.Quiet));
    }

    void Zone(string section, string zone)
    {
        var head = ZoneHead(zone);
        _list.AddChild(head);
        var groups = _view.Shown(_cards, _zones.GetValueOrDefault(zone, []));
        foreach (var g in groups)
        {
            if (g.Title != "" && (groups.Count > 1 || zone is "main" or "sideMain"))
            {
                var line = new PanelContainer { CustomMinimumSize = new(0, 24), MouseFilter = MouseFilterEnum.Ignore };
                line.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Bg1.A(.6f)));
                _list.AddChild(line.With(Ui.Pad(Ui.Row(Ui.Caps(g.Title, Look.Dim), Ui.Space(), Ui.Text(g.Rows.Sum(r => r.Copies).ToString(), null, 11, 700)), 22, 0, 12, 0)));
            }
            if (_view.Art) _list.AddChild(Ui.Pad(Ui.Flow(6, [.. g.Rows.Select(r => Tile(zone, r))]).Grow(), 12, 6, 12, 8));
            else foreach (var r in g.Rows) _list.AddChild(Line(zone, r));
        }
        var slot = new Drop(this, zone, null) { CustomMinimumSize = new(0, 28), Visible = false, Dashed = true };
        var pad = Ui.Pad(slot, 12, 4);
        pad.Visible = false;
        _list.AddChild(pad);
        _parts.Add(new(section, zone, head, pad, slot));
    }

    Drop Line(string zone, FowRow r)
    {
        var card = _cards.Get(r.Id);
        var name = card?.Name ?? r.Id;
        var flips = zone is "ruler" or "sideRuler" ? string.Join(", ", _cards.Backs(r.Id).Where(b => b.JRuler).Select(b => b.Name)) : "";
        var words = Ui.Col(0, Ui.Text(name, null, 13, 600, true), flips == "" ? null : Ui.Text("J: " + flips, Look.Muted, 12, 500, true)).Grow().Middle();
        var row = new Drop(this, zone, r) { CustomMinimumSize = new(0, flips != "" ? 46 : App.Touch ? 40 : 32), MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = App.Touch ? "" : name };
        row.AddThemeStyleboxOverride("panel", new RowBox());
        row.Press = () => { if (card is not null) Pick(card); };
        return row.With(Ui.Pad(Ui.Row(6, Ui.Text(r.Copies.ToString(), Look.Gold, 13, 700).Quieted(), words.Quieted(), Small("min", "Remove One", () => Minus(zone, r.Id)), Small("plus", "Add One", () => Plus(zone, r.Id))), 12, 0));
    }

    static Button Small(string icon, string tip, Action press) => Ui.IconButton(icon, tip, press, Step.Small);

    Drop Tile(string zone, FowRow r)
    {
        var card = _cards.Get(r.Id);
        var width = _view.TileWidth;
        var tile = new Drop(this, zone, r) { CustomMinimumSize = new(width, width * 670 / 480), Upright = true, MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = App.Touch ? "" : card?.Name ?? r.Id };
        tile.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        tile.Press = () => { if (card is not null) Pick(card); };
        var count = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ShrinkEnd, SizeFlagsVertical = SizeFlags.ShrinkEnd };
        count.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Bg0, Look.Gold, 5));
        var picture = card is { Image: not "" } ? Ui.Card("fow", card.Image) : new CardArt(FowFaces.Back);
        var keys = Ui.Row(0, Small("min", "Remove One", () => Minus(zone, r.Id)), Ui.Space(), Small("plus", "Add One", () => Plus(zone, r.Id)));
        keys.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        keys.Visible = false;
        tile.Hover = on => { if (IsInstanceValid(keys)) keys.Visible = on && !App.Touch; };
        return tile.With(picture, count.With(Ui.Text("x" + r.Copies, Look.Gold, 12, 700)).Quieted(), keys);
    }

    // ---- the head that stays ----
    string _stuck = "";
    void Stick()
    {
        if (_parts.Count == 0) return;
        var y = _scroll.ScrollVertical - (App.Phone ? _list.Position.Y : 0);
        var part = _parts.LastOrDefault(p => p.Head.Position.Y <= y + 32) ?? _parts[0];
        var key = part.Zone + " " + GetInstanceId() + " " + string.Join(',', _zones.GetValueOrDefault(part.Zone, []).Count, _zones.Sum(z => z.Value.Count));
        _head.Visible = y > 0;
        if (key != _stuck) { _stuck = key; _head.Clear(); _head.With(SectionHead(part.Section), ZoneHead(part.Zone)); }
        // The next head pushes this one away.
        var next = _parts.FirstOrDefault(p => p.Head.Position.Y > y + 32);
        var room = next is null ? 62 : next.Head.Position.Y - y - (next.Section != part.Section ? 32 : 0);
        _head.Position = new(0, next?.Section != part.Section ? Math.Min(0, room - 62) : 0);
        if (_head.GetChildCount() > 1 && _head.GetChild(1) is Control z) z.Modulate = new(1, 1, 1, next?.Section == part.Section && room < 62 ? 0 : 1);
    }

    // ---- dragging ----
    bool Takes(string zone) => _drag is { } d && (zone == d.Zone || FowDeckView.Partner(d.Zone) == zone);

    void Lift(string zone, FowRow r)
    {
        _drag = new(zone, r.Id, r.Copies == 1 && _zones[zone].Count(x => x == r.Id) > 1);
        foreach (var p in _parts) p.End.Visible = p.Slot.Visible = Takes(p.Zone);
    }

    void Over(string zone, string? before) { if (_over == (zone, before)) return; _over = (zone, before); Redraw(); }
    void Redraw() { foreach (var d in _list.FindChildren("*", "PanelContainer", true, false).OfType<Drop>()) d.QueueRedraw(); }

    void Put(string zone, string? before)
    {
        if (_drag is not { } d) return;
        if (before == d.Id && zone == d.Zone) return;
        var next = FowDeckView.Move(Shown(), d.Zone, d.Id, zone, before, Input.IsKeyPressed(Key.Ctrl), d.One);
        if (zone == d.Zone && _view.Sort != "custom") { _view.Sort = "custom"; _view.Save(); Tools(); }
        _drag = null;
        Callable.From(() => { if (IsInstanceValid(this)) Change(next); }).CallDeferred();
    }

    public override void _Notification(int what)
    {
        if (what != NotificationDragEnd) return;
        _drag = null; _over = null;
        foreach (var p in _parts) if (IsInstanceValid(p.End)) p.End.Visible = p.Slot.Visible = false;
        Redraw();
    }

    /// <summary>A row, a picture, a head or an empty place that a card can be dropped on. Rows and pictures can also be dragged and pressed.</summary>
    public partial class Drop : PanelContainer
    {
        readonly FowDeckList _of = null!;
        readonly string _zone = "";
        readonly FowRow? _row;
        /// <summary>The line that shows where a card lands stands on the left instead of above.</summary>
        public bool Upright, Dashed;
        public Action? Press;
        public Action<bool>? Hover;
        Vector2? _down;
        SceneTreeTimer? _held;

        public Drop() { }
        public Drop(FowDeckList of, string zone, FowRow? row)
        {
            _of = of; _zone = zone; _row = row;
            MouseFilter = MouseFilterEnum.Pass;
            MouseEntered += () => Hover?.Invoke(true);
            MouseExited += () => { if (!new Rect2(Vector2.Zero, Size).HasPoint(GetLocalMousePosition())) Hover?.Invoke(false); };
        }

        public override void _GuiInput(InputEvent e)
        {
            if (_row is null) return;
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
            {
                if (b.Pressed)
                {
                    _down = b.GlobalPosition;
                    if (!App.Touch) return;
                    var held = _held = GetTree().CreateTimer(.4);
                    held.Timeout += () => { if (IsInstanceValid(this) && _held == held && _down is not null) { _down = null; Input.VibrateHandheld(20); ForceDrag(Lifted(), Ghost()); } };
                }
                else
                {
                    if (_down is { } at && at.DistanceTo(b.GlobalPosition) < 8) Press?.Invoke();
                    _down = null; _held = null;
                }
            }
            else if (e is InputEventMouseMotion m && _down is { } from && from.DistanceTo(m.GlobalPosition) >= 8 && App.Touch) { _down = null; _held = null; }
        }

        Variant Lifted() { _of.Lift(_zone, _row!); return _row!.Id; }
        Control Ghost()
        {
            var card = _of._cards.Get(_row!.Id);
            return new Control().With(new CardArt("fow", card?.Image ?? "", "small") { Size = new(84, 117), Position = new(-42, -58), Modulate = new(1, 1, 1, .9f) });
        }

        public override Variant _GetDragData(Vector2 at)
        {
            if (_row is null || App.Touch) return default;
            _down = null;
            SetDragPreview(Ghost());
            return Lifted();
        }
        string? Before(Vector2 at) => _row?.Id;
        public override bool _CanDropData(Vector2 at, Variant data) { if (!_of.Takes(_zone)) return false; _of.Over(_zone, Before(at)); return true; }
        public override void _DropData(Vector2 at, Variant data) => _of.Put(_zone, Before(at));

        public override void _Draw()
        {
            if (_of._drag is not { } d) { Modulate = Colors.White; return; }
            Modulate = new(1, 1, 1, _row is not null && d.Zone == _zone && d.Id == _row.Id ? .35f : 1);
            if (_row is null && _of.Takes(_zone) && (Dashed || _zone != d.Zone)) DrawDashedFrame(_of._over == (_zone, null) ? Look.Gold2 : Look.Gold.A(.6f));
            if (_row is null || _of._over != (_zone, _row.Id)) return;
            DrawRect(Upright ? new(-4, 0, 2, Size.Y) : new(8, 0, Size.X - 20, 2), Look.Gold);
        }
        void DrawDashedFrame(Color c)
        {
            Vector2 a = new(.5f, .5f), b = Size - a;
            DrawDashedLine(a, new(b.X, a.Y), c, 1, 4); DrawDashedLine(new(b.X, a.Y), b, c, 1, 4); DrawDashedLine(b, new(a.X, b.Y), c, 1, 4); DrawDashedLine(new(a.X, b.Y), a, c, 1, 4);
        }
    }
}

static class FowFaces
{
    /// <summary>The back of the game's cards, as a path on the server.</summary>
    public static string Back => $"/content/games/fow/{Session.Game("fow")["version"].Str}/data/card-back.webp";
    public static T Quieted<T>(this T c) where T : Control { Ui.Quiet(c); return c; }
}

/// <summary>Under the name of Main or Side: a dark band with the gold rule below it.</summary>
public partial class SectionBox : StyleBox
{
    public override void _Draw(Rid on, Rect2 r)
    {
        Brush.Fill(on, r, Look.Bg1);
        Brush.Fill(on, new(r.Position, new(r.Size.X, 1)), Look.Edge);
        Brush.Quad(on, new(r.Position.X, r.End.Y - 1), new(r.End.X, r.End.Y - 1), r.End, new(r.Position.X, r.End.Y), Look.Gold.A(.75f), Look.Gold.A(.1f), Look.Gold.A(.1f), Look.Gold.A(.75f));
    }
}

/// <summary>A row of the deck: a thin line below, lighter under the pointer.</summary>
public partial class RowBox : StyleBox
{
    public override void _Draw(Rid on, Rect2 r) => Brush.Fill(on, new(r.Position.X, r.End.Y - 1, r.Size.X, 1), Look.Line.A(.6f));
}
