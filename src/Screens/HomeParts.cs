using Godot;

namespace Omnigrave.Screens;

/// <summary>Small parts that the first page and a game's home share.</summary>
static class HomeParts
{
    /// <summary>Words that stand over the scene: a soft dark glow keeps them readable on any picture.</summary>
    public static Label Lit(this Label l, int size = 6)
    {
        var look = new LabelSettings { Font = l.GetThemeFont("font"), FontSize = l.GetThemeFontSize("font_size"), FontColor = l.GetThemeColor("font_color"), LineSpacing = l.GetThemeConstant("line_spacing") };
        for (var i = 0; i < 6; i++)
        {
            look.AddStackedShadow(i);
            look.SetStackedShadowColor(i, Look.Bg0.A(.11f)); look.SetStackedShadowOutlineSize(i, (int)(size * (i + 1) / 3f)); look.SetStackedShadowOffset(i, new(0, 1));
        }
        l.LabelSettings = look;
        return l;
    }

    public static PanelContainer Plate(Control inside, float x, float y, float dark = .62f)
    {
        var p = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin, MouseFilter = Control.MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Bg0.A(dark), null, x, y));
        return p.With(inside);
    }

    /// <summary>A small gold diamond between two facts.</summary>
    public static Control Diamond()
    {
        var c = new Control { CustomMinimumSize = new(7, 7), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        c.Draw += () => c.DrawColoredPolygon([new(3.5f, 0), new(7, 3.5f), new(3.5f, 7), new(0, 3.5f)], Look.Gold);
        return c;
    }

    /// <summary>What a panel says while it has nothing to show.</summary>
    public static Control None(string text) => Ui.Pad(Ui.Text(text, Look.Dim).Do(l => l.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin), 16, 14);

    /// <summary>A main button with its icon right beside the word, both in the middle.</summary>
    public static Button Open(string text, string icon, Action press)
    {
        var b = Ui.Button("", press, primary: true, size: Step.Large).High(46);
        b.AccessibilityName = text;
        var inside = Ui.Row(8, Ui.Icon(icon, 18, Look.OnGold), Ui.Text(text, Look.OnGold, 16, 700)).Fill();
        inside.Alignment = BoxContainer.AlignmentMode.Center;
        Ui.Quiet(inside);
        return b.With(inside);
    }

    /// <summary>Lets a finger that starts on a button scroll what the button lies in.</summary>
    public static T Drags<T>(this T c) where T : Control { c.MouseFilter = Control.MouseFilterEnum.Pass; return c; }

    /// <summary>Lets a finger that starts anywhere on these panels scroll the page they lie on: a panel of its own keeps every touch.</summary>
    public static T Through<T>(this T c) where T : Control
    {
        if (c is PanelContainer or Godot.BaseButton && c.MouseFilter == Control.MouseFilterEnum.Stop) c.MouseFilter = Control.MouseFilterEnum.Pass;
        foreach (var k in c.GetChildren()) if (k is Control kc) kc.Through();
        return c;
    }

    /// <summary>How much longer words are than in the usual text size. Smaller text keeps the usual places.</summary>
    public static float Type => Math.Max(1, Look.Type);

    /// <summary>One cell of a table: a label of a fixed width.</summary>
    public static Label Cell(string text, float width, Color? color = null, int weight = 500, bool right = false, int size = 13)
    {
        var l = Ui.Text(text, color, size, weight, cut: true).Wide(width * Type);
        l.SizeFlagsHorizontal = Control.SizeFlags.Fill;
        if (right) l.HorizontalAlignment = HorizontalAlignment.Right;
        return l;
    }
}

/// <summary>A deck's cover in the shape of the game's cards, as the top of a small pile.</summary>
public partial class DeckFace : Control
{
    readonly DeckArt _art = null!;
    readonly int _sheets;
    bool _chosen;
    public float Round;
    public bool Chosen { get => _chosen; set { if (_chosen == value) return; _chosen = value; QueueRedraw(); } }

    public DeckFace() { }
    /// <summary>`sheets` is how many cards show under the cover.</summary>
    public DeckFace(string game, J deck, int sheets = 1, string size = "full")
    {
        _sheets = sheets;
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_art = new DeckArt(game, deck, size));
        _art.Draw += QueueRedraw;
        Resized += Fit;
    }
    public override void _Ready() => Fit();
    void Fit() { if (_art is null) return; _art.Size = Size; QueueRedraw(); }

    static StyleBoxFlat Sheet(Color fill, float round) => new() { BgColor = fill, CornerRadiusTopLeft = (int)round, CornerRadiusTopRight = (int)round, CornerRadiusBottomLeft = (int)round, CornerRadiusBottomRight = (int)round, CornerDetail = 6 };

    public override void _Draw()
    {
        var round = Round * Size.X;
        var all = new Rect2(Vector2.Zero, Size);
        var under = Sheet(Look.Pn2, round);
        under.ShadowColor = _chosen ? Look.Gold.A(.4f) : Colors.Black.A(Look.Light ? .22f : .45f); under.ShadowSize = _chosen ? 14 : 10 + 4 * _sheets; under.ShadowOffset = _chosen ? Vector2.Zero : new(0, 6);
        DrawStyleBox(under, all);
        if (_chosen) DrawStyleBox(Sheet(Look.Gold, round + 2), all.Grow(2));
        else for (var i = _sheets; i > 0; i--)
        {
            var at = new Rect2(new(i * 3.5f - 1, i * 3.5f - 1), Size);
            DrawStyleBox(Sheet(i == 1 ? Look.Line2 : Look.Metal2, round), at.Grow(.5f));
            DrawStyleBox(Sheet(Look.Pn2, round), new(at.Position - Vector2.One, at.Size));
        }
        if (_art?.Texture is not null) return;
        DrawStyleBox(Sheet(Look.Bg1, round), all);
        var icon = Look.Icon("deck", 28);
        DrawTexture(icon, (Size - icon.GetSize()) / 2, Look.Dim);
    }
}

/// <summary>A deck as a cover with its name, format and record under it.</summary>
public partial class DeckTile : BaseButton
{
    /// <summary>What stands under the cover takes this much.</summary>
    public static float Words => 11 + 51 * HomeParts.Type;
    public readonly J Deck;
    readonly DeckFace _face = null!;
    readonly Label _name = null!, _format = null!, _record = null!;
    readonly float _shape;
    bool _chosen;
    float _lift;

    public DeckTile() { }
    /// <summary>`shape` is the ratio and the round corner of the game's cards.</summary>
    public DeckTile(string game, J deck, (float Ratio, float Round) shape, Tally? record, bool dash = false)
    {
        Deck = deck; _shape = shape.Ratio;
        MouseDefaultCursorShape = CursorShape.PointingHand; FocusMode = FocusModeEnum.All; TooltipText = deck["name"].Str; AccessibilityName = deck["name"].Str;
        _face = new DeckFace(game, deck) { Round = shape.Round };
        _name = Ui.Lines(deck["name"].Str, null, 13, 700);
        _name.AutowrapMode = TextServer.AutowrapMode.WordSmart; _name.MaxLinesVisible = 2; _name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; _name.VerticalAlignment = VerticalAlignment.Top;
        _name.AddThemeConstantOverride("line_spacing", 0);
        _format = Ui.Text(HomeData.Format(game, deck["format"].Str), Look.Muted, 12, 500, cut: true);
        _record = Ui.Text(record?.ToString() ?? (dash ? "–" : ""), Look.Muted, 12);
        this.With(_face, _name, _format, _record);
        Resized += Fit;
        MouseEntered += () => Lift(4); MouseExited += () => Lift(0);
        FocusEntered += QueueRedraw; FocusExited += QueueRedraw;
    }

    public bool Chosen { get => _chosen; set { _chosen = value; _face.Chosen = value; _name.AddThemeColorOverride("font_color", value ? Look.Gold2 : Look.Text); } }
    /// <summary>The height of the cover for a tile of this height.</summary>
    public static float Cover(float tile) => tile - Words;

    void Lift(float to)
    {
        if (App.Touch) return;
        CreateTween().TweenMethod(Callable.From<float>(v => { _lift = v; _face.Position = new(0, 5 - v); }), _lift, to, .14);
    }

    void Fit()
    {
        var w = Size.X;
        var tall = Math.Min(Cover(Size.Y) - 6, (w - 4) / _shape);
        _face.Position = new(0, 5 - _lift);
        _face.Size = new(tall * _shape, tall);
        // A word wider than the tile is cut at its end, not broken into two lines.
        var font = _name.GetThemeFont("font"); var px = _name.GetThemeFontSize("font_size");
        _name.AutowrapMode = _name.Text.Split(' ').Any(x => font.GetStringSize(x, fontSize: px).X > w) ? TextServer.AutowrapMode.Off : TextServer.AutowrapMode.WordSmart;
        _name.ClipText = _name.AutowrapMode == TextServer.AutowrapMode.Off;
        _name.Position = new(0, tall + 13); _name.Size = new(w, 34 * HomeParts.Type);
        float line = 17 * HomeParts.Type, y = tall + 13 + (_name.GetLineCount() > 1 ? 2 : 1) * line;
        var side = _record.Text == "" ? 0 : _record.GetCombinedMinimumSize().X;
        _record.Position = new(w - side, y); _record.Size = new(side, line);
        _format.Position = new(0, y); _format.Size = new(Math.Max(0, w - side - 6), line);
    }

    public override void _Draw() { if (HasFocus(true)) DrawRect(new(Vector2.Zero, Size), Look.Gold2, false, 1); }
}

/// <summary>Decks in one row that scrolls sideways, each as tall as the row. Drag one, or hold it with a finger, to put it elsewhere.</summary>
public partial class DeckStrip : Container
{
    readonly int _gap = 18;
    /// <summary>Free above the tiles, so that the glow of the chosen one isn't cut.</summary>
    const float Top = 12;
    readonly float _least, _ratio;
    readonly List<Control> _tiles = [];
    readonly Action<List<string>>? _arrange;
    DeckTile? _held;
    Control? _ghost;
    Vector2 _down, _grip, _at;
    List<Control>? _before;
    ulong _downAt;
    bool _pressed;
    /// <summary>A deck is being dragged: leave the row alone.</summary>
    public bool Busy => _ghost is not null;
    /// <summary>A tile was just dragged: its press opens nothing.</summary>
    public bool Dragged { get; private set; }

    public DeckStrip() { }
    public DeckStrip(float ratio, int gap, float least, Action<List<string>>? arrange) { _ratio = ratio; _gap = gap; _least = least; _arrange = arrange; MouseFilter = MouseFilterEnum.Pass; this.Grow(true); Resized += UpdateMinimumSize; }

    public void Put(Control c)
    {
        _tiles.Add(c);
        c.Drags();
        AddChild(c);
        if (c is DeckTile t && _arrange is not null) t.GuiInput += e => Hold(t, e);
    }
    public IEnumerable<DeckTile> Decks => _tiles.OfType<DeckTile>();

    float Wide => Math.Max(_least, (DeckTile.Cover(Size.Y - Top) - 6) * _ratio + 4);
    /// <summary>"New Deck" stands first and stays narrow in a tall window; on a phone it is as wide as a deck.</summary>
    float First => App.Upright ? Wide : _least;
    float Saved => _tiles.Count > 0 && _tiles[0] is not DeckTile ? Wide - First : 0;
    public override Vector2 _GetMinimumSize() => new(_tiles.Count * (Wide + _gap) - _gap + 4 - Saved, 0);
    Rect2 Place(int i) => new(i * (Wide + _gap) - (i > 0 ? Saved : 0), Top, i > 0 ? Wide : Wide - Saved, Size.Y - Top);

    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren) return;
        for (var i = 0; i < _tiles.Count; i++)
        {
            var at = Place(i);
            if (_tiles[i] is not DeckTile) { at.Position += new Vector2(0, 5); at.Size = new(at.Size.X, Math.Max(60, DeckTile.Cover(Size.Y - Top) - 6)); }
            FitChildInRect(_tiles[i], at);
        }
        if (_ghost is not null) _ghost.Size = _held!.Size;
    }

    void Hold(DeckTile t, InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            if (b.Pressed) { _pressed = true; Dragged = false; _held = t; _down = _at = b.GlobalPosition; _grip = b.Position; _downAt = Time.GetTicksMsec(); SetProcess(true); }
            else { _pressed = false; End(true); }
        }
        else if (e is InputEventMouseMotion m) _at = m.GlobalPosition;
        else if (e is InputEventKey { Pressed: true, CtrlPressed: true, Keycode: Key.Left or Key.Right } key)
        {
            var decks = _tiles.OfType<DeckTile>().ToList();
            var to = decks.IndexOf(t) + (key.Keycode == Key.Left ? -1 : 1);
            if (to >= 0 && to < decks.Count && Same(t, decks[to])) { Shift(t, decks[to]); _arrange!(Ids()); }
            t.AcceptEvent();
        }
    }

    static bool Same(DeckTile a, DeckTile b) => a.Deck["syncedFrom"].None == b.Deck["syncedFrom"].None;
    List<string> Ids() => Decks.Select(d => d.Deck["id"].Str).ToList();
    void Shift(DeckTile t, DeckTile onto) { var at = _tiles.IndexOf(onto); _tiles.Remove(t); _tiles.Insert(at, t); QueueSort(); }

    void Begin()
    {
        _before = [.. _tiles];
        Dragged = true;
        _held!.MouseFilter = MouseFilterEnum.Stop;
        _ghost = new DeckFace(Route.Now?.Game ?? "", _held.Deck) { Size = _held.GetChild<DeckFace>(0).Size, Round = _held.GetChild<DeckFace>(0).Round, TopLevel = true, ZIndex = 20 };
        AddChild(_ghost);
        _held.Modulate = new(1, 1, 1, .35f);
    }

    void End(bool keep)
    {
        SetProcess(false);
        if (_ghost is not null)
        {
            _ghost.QueueFree(); _ghost = null;
            _held!.Modulate = Colors.White;
            _held.MouseFilter = MouseFilterEnum.Pass;
            var moved = !_tiles.SequenceEqual(_before!);
            if (moved && keep) _arrange!(Ids());
            else if (moved) { _tiles.Clear(); _tiles.AddRange(_before!); QueueSort(); }
        }
        _held = null;
    }

    public override void _Ready() => SetProcess(false);

    public override void _Process(double delta)
    {
        if (_held is null || !IsInstanceValid(_held) || !_pressed) { SetProcess(false); return; }
        var at = _at;
        if (_ghost is null)
        {
            var far = at.DistanceTo(_down) > 6;
            // A finger that moves at once scrolls; one that rests takes the deck up.
            if (App.Touch) { if (far) { _held = null; SetProcess(false); } else if (Time.GetTicksMsec() - _downAt > 350) Begin(); }
            else if (far) Begin();
            return;
        }
        _ghost.GlobalPosition = at - _grip;
        if (Decks.FirstOrDefault(d => d != _held && Same(d, _held) && d.GetGlobalRect().HasPoint(at)) is { } onto) Shift(_held, onto);
        if (GetParent() is ScrollContainer s)
        {
            var r = s.GetGlobalRect();
            if (at.X < r.Position.X + 48) s.ScrollHorizontal -= (int)(600 * delta); else if (at.X > r.End.X - 48) s.ScrollHorizontal += (int)(600 * delta);
        }
    }

    public override void _UnhandledKeyInput(InputEvent e) { if (_ghost is not null && e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { _pressed = false; End(false); AcceptEvent(); } }
}

/// <summary>Seven days: wins over losses in colours, or plain counts with today in gold.</summary>
public partial class WeekBars : Control
{
    readonly (string Day, int Wins, int Losses)[] _days = [];
    readonly bool _counts;
    public WeekBars() { }
    public WeekBars((string, int, int)[] days, bool counts) { _days = days; _counts = counts; MouseFilter = MouseFilterEnum.Ignore; this.Grow(); Resized += QueueRedraw; }

    public override void _Draw()
    {
        if (_days.Length == 0) return;
        var font = Look.Sans();
        var gap = _counts ? 0 : 8;
        var wide = (Size.X - gap * 6) / 7;
        float foot = Size.Y - 20, room = foot - (_counts ? 20 : 0);
        var peak = Math.Max(1, _days.Max(d => d.Wins + d.Losses));
        void Word(string s, float x, float y, Color c) => DrawString(font, new(x, y), s, HorizontalAlignment.Center, wide, 12, c);
        for (var i = 0; i < 7; i++)
        {
            var (day, wins, losses) = _days[i];
            var x = i * (wide + gap);
            Word(day, x, Size.Y - 3, Look.Muted);
            if (_counts)
            {
                var h = MathF.Round(room * (wins + losses) / peak);
                var bar = new Rect2(MathF.Round(x + wide * .16f), foot - h, MathF.Round(wide * .68f), h);
                Word((wins + losses).ToString(), x, foot - h - 5, Look.Muted);
                if (h < 1) continue;
                if (i == 6) Brush.Fold(GetCanvasItem(), bar);
                else Brush.Quad(GetCanvasItem(), bar.Position, new(bar.End.X, bar.Position.Y), bar.End, new(bar.Position.X, bar.End.Y), Look.Line2, Look.Line2, Look.Pn2, Look.Pn2);
            }
            else
            {
                float w = MathF.Round(room * wins / peak), l = MathF.Round(room * losses / peak);
                if (w > 0) DrawRect(new(x, foot - w, wide, w), Look.Green.A(.75f));
                if (l > 0) DrawRect(new(x, foot - w - l, wide, l), Look.Red2.A(.75f));
                if (wins + losses == 0) DrawRect(new(x, foot - 1, wide, 1), Look.Line);
            }
        }
    }
}
