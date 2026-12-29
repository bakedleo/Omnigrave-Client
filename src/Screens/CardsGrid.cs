using Godot;

namespace Omnigrave.Screens;

/// <summary>A list of cards of any length. It keeps controls only for the rows in sight and fills them again as they scroll.</summary>
public partial class CardGrid : ScrollContainer
{
    readonly string _game = "";
    readonly Control _sheet = new() { MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    readonly Dictionary<int, CardTile> _shown = [];
    readonly Stack<CardTile> _spare = [];
    readonly Label _none = Ui.Muted("No cards");
    Action<int, CardTile> _fill = (_, _) => { };
    int _count, _cols = 1;
    float _wide, _row;
    double _keep = -1;
    bool _ever;

    /// <summary>Narrowest a card gets in each size.</summary>
    public (float S, float M, float L) Widths = (78, 130, 190);
    public float Gap = 12;
    string _size = "M";
    bool _names;
    /// <summary>A card was clicked or tapped.</summary>
    public event Action<int>? Pick;
    /// <summary>The plus, a double-click or a right-click. Without a handler there is no plus.</summary>
    public event Action<int>? Add;

    public CardGrid() { }
    public CardGrid(string game)
    {
        _game = game;
        HorizontalScrollMode = ScrollMode.Disabled;
        SizeFlagsHorizontal = SizeFlagsVertical = SizeFlags.ExpandFill;
        ScrollDeadzone = 8;
        ClipContents = true;
        AddChild(_sheet);
        _none.HorizontalAlignment = HorizontalAlignment.Center;
        _none.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        _none.OffsetTop = 24;
        _sheet.AddChild(_none);
        _none.Visible = false;
        _sheet.Resized += () => Lay();
        Resized += () => Lay();
        GetVScrollBar().ValueChanged += _ => Lay();
    }

    /// <summary>How far down the player is. The frame sets it again when the player comes back.</summary>
    public double Place { get => GetVScrollBar().Value; set { _keep = value; Lay(); } }

    /// <summary>Shows `count` cards; `fill` puts the card of a place into a tile. The list goes back to the top unless `stay`.</summary>
    public void Show(int count, Action<int, CardTile> fill, CardLook look, bool stay = false)
    {
        (_count, _fill, _size, _names) = (count, fill, look.Size, look.Names);
        _none.Visible = count == 0;
        _row = 0;
        if (!stay && _ever) { _keep = -1; GetVScrollBar().Value = 0; }
        _ever = true;
        Lay();
    }

    /// <summary>Fills the tiles in sight again: copies in the deck or the picked card changed.</summary>
    public void Again() { foreach (var (i, t) in _shown) Put(i, t); }

    void Put(int i, CardTile t) { t.Begin(); _fill(i, t); t.Adds = Add is not null; t.Plus &= t.Adds; t.End(_names); }

    void Lay()
    {
        if (!IsInsideTree() || _sheet.Size.X < 20 || !_ever) return;
        const float side = 2;
        var min = _size switch { "S" => Widths.S, "L" => Widths.L, _ => Widths.M } * (App.Upright ? .88f : 1);
        var room = _sheet.Size.X - 2 * side;
        var cols = Math.Max(1, (int)((room + Gap) / (min + Gap)));
        var wide = MathF.Floor((room - (cols - 1) * Gap) / cols);
        var row = MathF.Round(wide * CardShape.Of(_game).Tall) + (_names ? 20 : 0) + Gap;
        if (cols != _cols || wide != _wide || row != _row)
        {
            // The first card in sight stays in sight.
            var first = _row > 0 ? (int)(GetVScrollBar().Value / _row) * _cols : 0;
            (_cols, _wide, var old, _row) = (cols, wide, _row, row);
            foreach (var t in _shown.Values) { t.Visible = false; _spare.Push(t); }
            _shown.Clear();
            if (old > 0 && _keep < 0 && first > 0) _keep = first / cols * row;
        }
        var high = (_count + cols - 1) / cols * row + 12;
        if (_sheet.CustomMinimumSize.Y != high) _sheet.CustomMinimumSize = new(0, high);
        if (_keep >= 0)
        {
            var bar = GetVScrollBar();
            bar.MaxValue = Math.Max(bar.MaxValue, high);
            var to = _keep;
            _keep = -1;
            bar.Value = to;
            if (Math.Abs(bar.Value - to) > 1) CallDeferred(nameof(Later), to);
        }
        var top = GetVScrollBar().Value;
        var from = Math.Max(0, (int)(top / row) - 1) * cols;
        var to_ = Math.Min(_count, ((int)((top + Size.Y) / row) + 2) * cols);
        foreach (var i in _shown.Keys.Where(i => i < from || i >= to_).ToList()) { _shown[i].Visible = false; _spare.Push(_shown[i]); _shown.Remove(i); }
        for (var i = from; i < to_; i++)
        {
            if (_shown.ContainsKey(i)) continue;
            if (!_spare.TryPop(out var t)) { t = new CardTile(_game); t.Pick += x => Pick?.Invoke(x.At); t.Add += x => Add?.Invoke(x.At); t.Step += Step_; _sheet.AddChild(t); }
            _shown[i] = t;
            t.At = i;
            t.Position = new(side + i % cols * (wide + Gap), 2 + i / cols * row);
            t.Size = new(wide, row - Gap);
            Put(i, t);
            t.Visible = true;
        }
        while (_spare.Count > 3 * cols) _spare.Pop().QueueFree();
    }
    /// <summary>An arrow key goes to a card beside or under this one and brings it into sight.</summary>
    void Step_(CardTile t, Vector2I by)
    {
        var to = t.At + by.X + by.Y * _cols;
        if (to < 0 || to >= _count) return;
        var (y, bar) = (to / _cols * _row, GetVScrollBar());
        if (y < bar.Value) bar.Value = y; else if (y + _row > bar.Value + Size.Y) bar.Value = y + _row - Size.Y;
        Lay();
        if (_shown.TryGetValue(to, out var next)) next.GrabFocus();
    }
    void Later(double to) => GetVScrollBar().Value = to;
}

/// <summary>A card in a list. A press shows it; in a deck builder the plus, a double-click or a right-click adds it. Set its fields, then Redraw.</summary>
public partial class CardTile : Control
{
    readonly string _game = "";
    readonly CardArt _art = new("");
    readonly Control _over = new() { MouseFilter = MouseFilterEnum.Ignore };
    readonly Label _name = Ui.Text("", null, 12, 500, true);
    string _path = "";
    double _wait;
    Vector2 _pressed = new(-1, -1);
    bool _names, _onPlus, _hover;

    /// <summary>Its place in the list.</summary>
    public int At;
    /// <summary>The picture's key; empty for a card without one.</summary>
    public string Image = "";
    public string Title = "";
    /// <summary>Copies in the deck, 0 shows nothing.</summary>
    public int Count;
    /// <summary>A word on the picture, such as the version of the card.</summary>
    public string Badge = "";
    public bool Scripted = true, Picked, Plus;
    internal bool Adds;
    /// <summary>The count at the lower right corner instead of the upper left one, for a game with a mark there.</summary>
    public bool CountRight;
    /// <summary>The game's own marks: draw on the control, whose size is that of the picture.</summary>
    public Action<Control, Vector2>? Marks;
    /// <summary>Drawn in place of a missing picture. Without it the name stands on a plain card.</summary>
    public Action<Control, Vector2>? Blank;

    public event Action<CardTile>? Pick, Add;
    /// <summary>An arrow key was pressed on it: right and down count up.</summary>
    public event Action<CardTile, Vector2I>? Step;
    /// <summary>Which way an arrow key goes, or zero.</summary>
    public static Vector2I Way(InputEvent e) => e.IsActionPressed("ui_left", true, true) ? new(-1, 0) : e.IsActionPressed("ui_right", true, true) ? new(1, 0) : e.IsActionPressed("ui_up", true, true) ? new(0, -1) : e.IsActionPressed("ui_down", true, true) ? new(0, 1) : default;

    public CardTile() { }
    public CardTile(string game)
    {
        _game = game;
        MouseFilter = MouseFilterEnum.Pass;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        FocusMode = FocusModeEnum.All;
        FocusEntered += () => _over.QueueRedraw(); FocusExited += () => _over.QueueRedraw();
        _art.StretchMode = TextureRect.StretchModeEnum.Scale;
        _art.Material = CardShape.Of(game).Cut;
        _name.HorizontalAlignment = HorizontalAlignment.Center;
        AddChild(_art); AddChild(_over); AddChild(_name);
        _over.Draw += Over;
        Resized += Place;
        MouseEntered += () => { _hover = true; _over.QueueRedraw(); };
        MouseExited += () => { _hover = false; _over.QueueRedraw(); };
        SetProcess(false);
    }

    Vector2 Face => new(Size.X, MathF.Round(Size.X * CardShape.Of(_game).Tall));
    void Place() { _art.Size = _over.Size = Face; _name.Position = new(0, Face.Y + 3); _name.Size = new(Size.X, 17); QueueRedraw(); _over.QueueRedraw(); }

    internal void Begin() { Image = Title = Badge = ""; Count = 0; Scripted = true; Picked = Plus = CountRight = false; Marks = Blank = null; }
    internal void End(bool names) { _names = names; Redraw(); }

    /// <summary>Call after its fields were set.</summary>
    public void Redraw()
    {
        _name.Text = Title;
        _name.Visible = _names;
        TooltipText = App.Touch ? "" : Title;
        AccessibilityName = Title;
        var path = Image == "" ? "" : DeckArt.CardPath(_game, Image, "small");
        if (path != _path)
        {
            _path = path;
            // A card that only flies past asks for no picture.
            if (path == "" || Art.Had(path) is not null) { _art.Show(path); SetProcess(false); }
            else { _art.Show(""); _wait = .09; SetProcess(true); }
        }
        QueueRedraw();
        _over.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if ((_wait -= delta) > 0) return;
        SetProcess(false);
        if (Visible) { _art.Show(_path); QueueRedraw(); } else _path = "";
    }

    static readonly StyleBoxFlat Shade = new() { DrawCenter = false, ShadowColor = Colors.Black.A(.42f), ShadowSize = 7, ShadowOffset = new(0, 4), AntiAliasing = true };

    public override void _Draw()
    {
        var f = Face;
        var r = (int)(CardShape.Of(_game).Round * f.X);
        Shade.SetCornerRadiusAll(r);
        DrawStyleBox(Shade, new(Vector2.Zero, f));
        // The picture covers the rest.
        if (_path != "" && Art.Had(_path) is not null) return;
        if (Blank is not null) { Blank(this, f); return; }
        var plain = LookTheme.Flat(Look.Pn2, Look.Line2);
        plain.SetCornerRadiusAll(r); plain.AntiAliasing = true;
        DrawStyleBox(plain, new(Vector2.Zero, f));
        // Nobody reads the name of a card that flies past.
        if (IsProcessing()) return;
        var font = Look.Sans(700);
        var size = f.X < 60 ? 9 : f.X < 110 ? 11 : 13;
        var high = font.GetMultilineStringSize(Title, HorizontalAlignment.Center, f.X - 12, size).Y;
        DrawMultilineString(font, new(6, Math.Max(size + 6, (f.Y - high) / 2 + size)), Title, HorizontalAlignment.Center, f.X - 12, size, (int)(f.Y / (size * 1.3f)), Look.Text);
    }

    Rect2 PlusBox { get { var f = Face; var s = App.Touch ? (f.X < 100 ? 30 : 34) : 26; return new(f.X - 4 - s, f.Y - 4 - s, s, s); } }

    void Over()
    {
        var f = Face;
        var font = Look.Sans(700);
        var here = HasFocus(true);
        if (Picked || here)
        {
            var ring = LookTheme.Flat(Colors.Transparent, here ? Look.Bright : Look.Gold);
            ring.DrawCenter = false; ring.AntiAliasing = true;
            ring.BorderWidthBottom = ring.BorderWidthLeft = ring.BorderWidthRight = ring.BorderWidthTop = 2;
            ring.SetCornerRadiusAll((int)(CardShape.Of(_game).Round * f.X) + 1);
            _over.DrawStyleBox(ring, new Rect2(Vector2.Zero, f).Grow(1.5f));
        }
        Marks?.Invoke(_over, f);
        void Box(string text, Vector2 at, bool right, bool low, Color ink, Color fill, Color? edge, int size)
        {
            var w = MathF.Ceiling(font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X) + 10;
            var h = size + 8;
            w = Math.Min(Math.Max(w, h), f.X - 8);
            var r = new Rect2(right ? f.X - at.X - w : at.X, low ? f.Y - at.Y - h : at.Y, w, h);
            _over.DrawRect(r, fill);
            if (edge is { } e) _over.DrawRect(r.Grow(-.5f), e, false, 1);
            _over.DrawString(font, new(r.Position.X + 2, r.Position.Y + h - 5 - size * .12f), text, HorizontalAlignment.Center, w - 4, size, ink);
        }
        if (!Scripted) Box("No Script", new(4, 4), false, true, Look.Red, Look.Shade, Look.Red, 10);
        if (Count > 0 && CountRight) Box(Count.ToString(), new(4, 4), true, !Plus, Look.OnGold, Look.Gold, null, 12);
        else if (Count > 0) Box(Count.ToString(), new(4, 4), false, false, Look.Gold2, Look.Shade, Look.Gold, 13);
        if (Badge != "") Box(Badge, new(4, 4), true, false, Look.OnGold, Look.Gold, null, 11);
        if (Plus)
        {
            var b = PlusBox;
            _over.DrawRect(b, _hover && _onPlus ? Look.Gold2 : Look.Gold);
            _over.DrawTextureRect(Look.Icon("plus", 16), new(b.GetCenter() - new Vector2(8, 8), new(16, 16)), false, Look.OnGold);
        }
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion move)
        {
            var on = Plus && PlusBox.HasPoint(move.Position);
            if (on != _onPlus) { _onPlus = on; _over.QueueRedraw(); }
            return;
        }
        if (e is InputEventKey or InputEventJoypadButton)
        {
            // The first Enter shows the card, the next ones add it.
            if (e.IsActionPressed("ui_accept")) { if (Picked && Adds) Add?.Invoke(this); else Pick?.Invoke(this); AcceptEvent(); }
            else if (Way(e) is var way && way != default) { Step?.Invoke(this, way); AcceptEvent(); }
            return;
        }
        if (e is not InputEventMouseButton m) return;
        if (m is { ButtonIndex: MouseButton.Right, Pressed: true } && !App.Touch) { Add?.Invoke(this); AcceptEvent(); return; }
        if (m.ButtonIndex != MouseButton.Left) return;
        if (m.Pressed) { _pressed = m.GlobalPosition; if (m.DoubleClick && !App.Touch) { Add?.Invoke(this); _pressed = new(-1, -1); } return; }
        // A finger that moved scrolls the list.
        if (_pressed.X < 0 || _pressed.DistanceTo(m.GlobalPosition) > 8 || !new Rect2(Vector2.Zero, Size).HasPoint(m.Position)) return;
        if (Plus && PlusBox.Grow(App.Touch ? 6 : 0).HasPoint(m.Position)) Add?.Invoke(this); else Pick?.Invoke(this);
    }
}
