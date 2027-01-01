using Godot;

namespace Omnigrave.Screens;

/// <summary>All games: the picked one's name over the scene, its numbers, the games in a row, its recent decks and duels.</summary>
public partial class Library : Screen
{
    static string _picked = "";
    public override Behind Stage => Behind.Open;

    string _of = "";
    J _game;
    (float Ratio, float Round) _shape = (.716f, 0);
    ScrollContainer? _page;
    bool _soon, _noDecks, _noDuels;

    static bool Narrow => App.It.Size.X < 800;
    float Side => Narrow ? 12 : 20;

    public override void _EnterTree() { App.It.Resized += Fit; Rooms.Stale += Seek; Seek(); }
    public override void _ExitTree() { App.It.Resized -= Fit; Rooms.Stale -= Seek; }

    J _mine;
    /// <summary>A duel this player is still in, in whatever game: the large button leads back to it, as after the app was closed.</summary>
    async void Seek()
    {
        if (Rooms.Welcome.None) return;
        J mine;
        try { mine = await Rooms.Own(""); } catch (ApiError) { return; }
        if (mine["phase"].Str is not ("playing" or "siding") || !Rooms.Seated(mine)) mine = default;
        if (!IsInstanceValid(this) || !IsInsideTree() || mine["roomId"].Str == _mine["roomId"].Str) return;
        _mine = mine;
        if (_of != "") Lay();
    }
    void Fit() { if (_soon || _page is null) return; _soon = true; GetTree().CreateTimer(.08).Timeout += () => { if (!IsInstanceValid(this)) return; _soon = false; Lay(); }; }

    public override void Build()
    {
        // Without a pick: the game opened last, else the first of the server's.
        var last = _picked != "" ? _picked : Settings.More.GetValueOrDefault("last.game", "");
        _game = Session.Game(last) is { None: false } g ? g : Session.Games.FirstOrDefault();
        _of = _game["id"].Str;
        Lay();
        if (_of != "") News(_of);
    }

    void Pick(string id) { if (id == _of) return; _picked = id; _noDecks = _noDuels = false; Build(); }

    async void News(string game)
    {
        var shape = await HomeData.Shape(game);
        if (!IsInstanceValid(this) || _of != game) return;
        var news = shape != _shape;
        _shape = shape;
        var (decks, duels) = (HomeData.Decks(), HomeData.Load(game));
        var (was, had) = (_noDecks, _noDuels);
        try { news |= await decks; _noDecks = false; } catch (ApiError) { _noDecks = !DeckBook.Known; }
        try { news |= await duels; _noDuels = false; } catch (ApiError) { _noDuels = HomeData.Duels(game) is null; }
        news |= was != _noDecks || had != _noDuels;
        if (!IsInstanceValid(this) || _of != game) return;
        if (news) Lay();
        // Without an answer it looks again by itself.
        if (_noDecks || _noDuels) GetTree().CreateTimer(15).Timeout += () => { if (IsInstanceValid(this) && IsInsideTree() && _of == game) News(game); };
    }

    void Lay()
    {
        var at = _page is not null && IsInstanceValid(_page) ? _page.ScrollVertical : 0;
        this.Clear();
        if (_game.None) { AddChild(new CenterContainer().Fill().With(Ui.Muted("No games on the server yet"))); return; }
        var decks = DeckBook.Of(_of);
        var duels = HomeData.Duels(_of);
        var week = new DuelWeek(duels ?? []);
        var col = Ui.Col(14, Summary(decks, duels, week), App.Upright ? Ui.Col(8, Games(), Version().Do(v => v.SizeFlagsHorizontal = SizeFlags.ShrinkEnd)) : Games(), Shelf(decks));
        var stacked = App.It.Size.X < 1000;
        Control recent = Recent(duels), stats = Week(duels, week);
        recent.SizeFlagsVertical = stats.SizeFlagsVertical = SizeFlags.Fill;
        if (stacked) col.With(recent, stats); else col.AddChild(Ui.Row(14, recent.Grow(share: 1.5f), stats.Grow()));
        var most = Math.Max(0, (App.It.Size.X - 1800) / 2);
        AddChild(_page = Ui.Scroll(Ui.Pad(col, Side + most, 0, Side + most, 20)).Fill());
        _page.Through();
        if (App.Touch) _page.VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever;
        if (at > 0) Callable.From(() => { if (IsInstanceValid(_page)) _page.ScrollVertical = at; }).CallDeferred();
    }

    static Control Version() => HomeParts.Plate(Ui.Text("App " + App.Version, null, 12), 8, 2, .7f);

    // ---- the picked game ----
    Control Summary(List<J> decks, List<DuelRecord>? duels, DuelWeek week)
    {
        var size = App.Upright ? 34 : (int)Mathf.Clamp(App.It.Size.X * .043f, 40, 68);
        if (App.It.Size.Y < 500) size = 34;
        var name = Ui.Title(_game["name"].Str, size).Lit(12);
        // Its line is as high as its letters, not as high as the font would make it.
        var line = new Control { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new(name.GetCombinedMinimumSize().X, Look.Px(size) * 1.05f) }.With(name.Fill());
        name.GrowVertical = GrowDirection.Both;
        var words = Ui.Col(8, line, Ui.Text("Pack " + _game["version"].Str, null, 14).Lit().High(20), duels is { Count: > 0 } ? Ui.Text("Last Played · " + HomeData.Ago(duels[0].At), null, 14).Lit().High(20) : null);
        words.Alignment = BoxContainer.AlignmentMode.Center;
        // A wide logo takes the width it needs.
        var mark = (CardArt)Shell.GameMark(_of, App.Upright ? 74 : 92);
        mark.ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional;
        var open = HomeParts.Open(_mine.None ? "Open" : "Return to Duel", "play", () => Route.Go(_mine.None ? $"/{_of}/home" : Rooms.At(_mine)));
        if (App.Upright) open.Grow(); else open.Wide(190).SizeFlagsHorizontal = SizeFlags.ShrinkBegin;

        // Four in a row; with larger text on a phone two over two.
        var pairs = App.Upright && Look.Type > 1;
        Container numbers = pairs ? new GridContainer { Columns = 2 } : Ui.Row(0);
        numbers.MouseFilter = MouseFilterEnum.Ignore;
        if (pairs) numbers.AddThemeConstantOverride("v_separation", 6);
        void Number(string label, string value, Color? ink = null)
        {
            if (numbers.GetChildCount() > 0 && !Narrow) numbers.AddChild(new ColorRect { Color = Look.Gold.A(.35f), CustomMinimumSize = new(1, 0), MouseFilter = MouseFilterEnum.Ignore });
            numbers.AddChild(Ui.Pad(Ui.Col(0, Ui.Text(label, Look.Text.A(.9f), App.Upright ? 11 : 13).Lit(), Ui.Text(value, ink, App.Upright ? 20 : 24, 700).Lit()), App.Upright ? 8 : Narrow ? 12 : 18, 0).Grow());
        }
        Number("Cards", HomeData.Number(_game["cards"].Int));
        Number("Decks", DeckBook.Known ? HomeData.Number(decks.Count) : "–");
        Number("Duels This Week", duels is null ? "–" : HomeData.Number(week.Duels.Count));
        Number("Weekly Win Rate", week.All.Percent, week.All.Rate >= 50 ? Look.Green : null);
        var plate = HomeParts.Plate(numbers, 0, App.Upright ? 11 : 8);
        if (Narrow) plate.Grow();

        var top = Ui.Row(20, mark, words);
        var all = Ui.Col(14, top, open, plate);
        all.Alignment = BoxContainer.AlignmentMode.End;
        var box = Ui.Pad(all, 0, 0).High(Mathf.Clamp(App.It.Size.Y * .27f, 210, 360));
        if (App.Upright) return box;
        // The version stands in the scene's corner.
        var over = new Control { MouseFilter = MouseFilterEnum.Ignore }.With(Version().Do(v => { v.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight); v.GrowHorizontal = GrowDirection.Begin; v.OffsetTop = 4; }));
        return new MarginContainer { MouseFilter = MouseFilterEnum.Ignore }.With(over, box);
    }

    Control Games()
    {
        var row = Ui.Row(App.Upright ? 8 : 12);
        foreach (var g in Session.Games)
        {
            var id = g["id"].Str;
            var tile = new GameTile(g, id == _of);
            tile.Pressed += () => Pick(id);
            row.AddChild(tile.Grow());
        }
        return row;
    }

    // ---- decks and duels ----
    Control Shelf(List<J> decks)
    {
        Control body;
        if (decks.Count == 0) body = HomeParts.None(_noDecks ? "Decks unavailable" : DeckBook.Known ? "No decks yet" : "Loading");
        else
        {
            var h = App.It.Size.Y;
            var art = !Narrow && h >= 1000 ? h * .20f : Mathf.Clamp(h * .145f, 118, 230);
            var shelf = new TileShelf(App.Upright ? 80 * HomeParts.Type : Math.Max(112, art * _shape.Ratio), art, App.Upright ? 12 : 22, Narrow ? 8 : 0);
            foreach (var d in decks.Take(12))
            {
                var t = new DeckTile(_of, d, _shape, HomeData.Of(_of, d), dash: true).Drags();
                t.Pressed += () => Route.Go($"/{_of}/deck/{d["id"].Str}");
                shelf.AddChild(t);
            }
            body = Ui.Pad(shelf, App.Upright ? 12 : 16, 10);
        }
        return Headed("Recent Decks", "deck", body, decks.Count > 0 ? Ui.Text("Wins – Losses", null, 12) : null);
    }

    static PanelContainer Headed(string title, string icon, Control body, Control? right = null)
    {
        var p = Ui.Panel(title, body, right);
        var row = p.FindChild("Title", true, false).GetParent();
        row.AddChild(Ui.Icon(icon, 16, Look.Gold));
        row.MoveChild(row.GetChild(-1), 0);
        p.SizeFlagsVertical = SizeFlags.Fill;
        return p;
    }

    Control Recent(List<DuelRecord>? duels)
    {
        if (duels is not { Count: > 0 }) return Headed("Recent Duels", "swords", HomeParts.None(_noDuels ? "Duels unavailable" : duels is null ? "Loading" : "No duels yet"));
        var list = Ui.Col(0);
        var (first, last) = ((App.Upright ? 50f : 62f), App.Upright ? 78f : 90f);
        Control Line(Control a, Control b, Control c, Control d) => Ui.Pad(Ui.Row(12, a, b, c, d), 16, 0).High(32);
        Label Head(string s) { var l = Ui.Caps(s); l.Grow(); l.ClipText = true; return l; }
        list.AddChild(Line(Head("Result").Wide(first * HomeParts.Type).Do(l => l.SizeFlagsHorizontal = SizeFlags.Fill), Head("Opponent"), Head("Deck"), Head("Played").Wide(last * HomeParts.Type).Do(l => { l.SizeFlagsHorizontal = SizeFlags.Fill; l.HorizontalAlignment = HorizontalAlignment.Right; })));
        foreach (var r in duels.Take(4))
        {
            if (r != duels[0]) list.AddChild(Ui.Line());
            list.AddChild(Line(HomeParts.Cell(r.Won ? "Win" : r.Lost ? "Loss" : "Draw", first, r.Won ? Look.Green : r.Lost ? Look.Red2 : null), Ui.Text(r.Opponent, cut: true), Ui.Text(r.Deck, Look.Muted, cut: true), HomeParts.Cell(HomeData.Ago(r.At), last, Look.Muted, right: true)));
        }
        return Headed("Recent Duels", "swords", Ui.Pad(list, 0, 2, 0, 8));
    }

    Control Week(List<DuelRecord>? duels, DuelWeek week)
    {
        if (week.Duels.Count == 0) return Headed("This Week", "trophy", HomeParts.None(_noDuels ? "Stats unavailable" : duels is null ? "Loading" : "No duels this week"));
        var n = week.Duels.Count;
        return Headed("This Week", "trophy", Ui.Col(0,
            Ui.Pad(Ui.Row(Ui.Text($"{n} {(n == 1 ? "duel" : "duels")}", null, 13, 700), Ui.Space(), Ui.Muted($"{week.Players} vs players · {week.Bots} vs bots")), 16, 8),
            Ui.Pad(new WeekBars(week.Days, true).High(94), 12, 0, 12, 4).Do(c => c.SizeFlagsVertical = SizeFlags.ExpandFill),
            Ui.Line(),
            Ui.Pad(Ui.Row(12, Ui.Text("Best Deck"), Ui.Text(week.Best ?? "–", null, 13, 700, cut: true).Do(l => l.HorizontalAlignment = HorizontalAlignment.Right)), 16, 8)));
    }
}

/// <summary>A game to pick: its logo and name on a plate, folded at the corner when it is the picked one.</summary>
public partial class GameTile : BaseButton
{
    static readonly PlateBox Plate = new();
    readonly bool _on;
    public GameTile() { }
    public GameTile(J game, bool on)
    {
        _on = on;
        var name = game["name"].Str;
        MouseDefaultCursorShape = CursorShape.PointingHand; FocusMode = FocusModeEnum.All; AccessibilityName = name;
        var up = App.Upright;
        CustomMinimumSize = new(up ? 96 : 160, up ? 84 : 68);
        var text = Ui.Text(name, null, up ? 13 : 16, 700, cut: true);
        if (up) text.HorizontalAlignment = HorizontalAlignment.Center;
        var mark = Shell.GameMark(game["id"].Str, 44);
        Control inside = up ? Ui.Pad(Ui.Col(6, mark.Do(m => m.SizeFlagsHorizontal = SizeFlags.ShrinkCenter), text).Do(c => c.Alignment = BoxContainer.AlignmentMode.Center), 4, 6) : Ui.Pad(Ui.Row(16, mark, text), 18, 0);
        AddChild(inside.Fill());
        Ui.Quiet(inside);
        this.Drags();
        MouseEntered += QueueRedraw; MouseExited += QueueRedraw; FocusEntered += QueueRedraw; FocusExited += QueueRedraw; Resized += QueueRedraw;
    }
    public override void _Draw()
    {
        var all = new Rect2(Vector2.Zero, Size);
        var on = GetCanvasItem();
        DrawStyleBox(Plate, all);
        if (_on)
        {
            Brush.Quad(on, all.Position, new(all.End.X, 0), all.End, new(0, all.End.Y), Look.Wash, Look.Wash.A(0), Look.Wash.A(0), Look.Wash);
            Brush.Frame(on, all, Look.Gold);
            Brush.Corner(on, all, 18, Look.Gold);
        }
        else if (IsHovered()) Brush.Fill(on, all, Look.Wash);
        if (HasFocus(true)) Brush.Frame(on, all, Look.Gold2);
    }
}

/// <summary>Tiles of one size in as many columns as fit: one row, or on a phone as many as `most` tiles need.</summary>
public partial class TileShelf : Container
{
    readonly float _least, _art, _gap;
    readonly int _most;
    public TileShelf() { }
    public TileShelf(float least, float art, float gap, int most) { (_least, _art, _gap, _most) = (least, art, gap, most); MouseFilter = MouseFilterEnum.Pass; this.Grow(); Resized += UpdateMinimumSize; }
    int Columns => Math.Max(1, (int)((Size.X + _gap) / (_least + _gap)));
    int Shown => Math.Min(GetChildCount(), _most > 0 ? _most : Columns);
    float Tall => _art + DeckTile.Words;
    public override Vector2 _GetMinimumSize() { var rows = (int)Math.Ceiling(Shown / (double)Columns); return new(0, rows * Tall + Math.Max(0, rows - 1) * 10); }
    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren) return;
        var (n, wide) = (Columns, (Size.X - _gap * (Columns - 1)) / Columns);
        for (var i = 0; i < GetChildCount(); i++)
        {
            var c = GetChild<Control>(i);
            c.Visible = i < Shown;
            if (c.Visible) FitChildInRect(c, new(i % n * (wide + _gap), i / n * (Tall + 10), wide, Tall));
        }
    }
}
