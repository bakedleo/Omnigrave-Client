using Godot;

namespace Omnigrave.Screens;

/// <summary>Decks as tiles or rows under each other, the player's own and the synced ones. Drag one to put it elsewhere, with a finger after holding it. Pictures load as they come into sight.</summary>
public partial class DeckShelf : ScrollContainer
{
    readonly string _game = "";
    readonly bool _fixed;
    readonly Sheet _sheet = new();
    readonly Dictionary<string, DeckCard> _cards = [];
    List<(string Title, List<DeckCard> Cards)> _groups = [];
    readonly List<(Rect2 At, string Text)> _heads = [];
    readonly NewDeck _new = null!;
    string _view = "S";
    bool _plain;
    float _keep = -1;

    // ---- the drag ----
    DeckCard? _held;
    Control? _ghost;
    Vector2 _down, _at, _grip;
    ulong _since;
    List<DeckCard>? _before;

    /// <summary>Room left and right of the tiles.</summary>
    public float Inset = 22;
    public event Action? New;
    public event Action<J>? Open;
    public event Action<J, Control>? Menu;
    /// <summary>The ids of a group in their new order.</summary>
    public event Action<List<string>>? Arranged;

    sealed partial class Sheet : Control { public Action Paint = () => { }; public Sheet() { MouseFilter = MouseFilterEnum.Pass; SizeFlagsHorizontal = SizeFlags.ExpandFill; } public override void _Draw() => Paint(); }

    public DeckShelf() { }
    public DeckShelf(string game, bool fixed_)
    {
        (_game, _fixed) = (game, fixed_);
        HorizontalScrollMode = ScrollMode.Disabled;
        ScrollDeadzone = 8;
        SizeFlagsHorizontal = SizeFlagsVertical = SizeFlags.ExpandFill;
        AddChild(_sheet);
        _sheet.AddChild(_new = new NewDeck(_fixed ? "Import Deck" : "New Deck", _fixed ? "up" : "plus"));
        _new.Pressed += () => New?.Invoke();
        _sheet.Paint = () => { foreach (var (r, t) in _heads) { _sheet.DrawString(Look.Sans(700), r.Position + new Vector2(0, 16), t, HorizontalAlignment.Left, -1, 14, Look.Text); var w = Look.Sans(700).GetStringSize(t, HorizontalAlignment.Left, -1, 14).X + 12; _sheet.DrawRect(new(r.Position + new Vector2(w, 11), new(Math.Max(0, r.Size.X - w), 1)), Look.Line); } };
        _sheet.Resized += Lay;
        Resized += Sight;
        GetVScrollBar().ValueChanged += _ => Sight();
        SetProcess(false);
    }

    public double Place { get => GetVScrollBar().Value; set { _keep = (float)value; } }

    public void Show(List<J> decks, string view, bool all)
    {
        if (_ghost is not null) return;
        (_view, _plain) = (view, !all);
        var had = _cards.ToDictionary();
        _cards.Clear();
        _groups = [];
        foreach (var (title, some) in new[] { ("My Decks", decks.Where(d => d["syncedFrom"].None)), ("Synced Decks", decks.Where(d => !d["syncedFrom"].None)) })
        {
            List<DeckCard> cards = [];
            foreach (var d in some)
            {
                var id = d["id"].Str;
                if (had.Remove(id, out var c) && c.View != view) { c.QueueFree(); c = null; }
                if (c is null)
                {
                    c = new DeckCard(_game, view);
                    c.Open += x => Open?.Invoke(x.Deck);
                    c.Menu += (x, from) => Menu?.Invoke(x.Deck, from);
                    c.GuiInput += e => Hold(c, e);
                    _sheet.AddChild(c);
                }
                c.Show(d);
                _cards[id] = c;
                cards.Add(c);
            }
            _groups.Add((title, cards));
        }
        foreach (var c in had.Values) c.QueueFree();
        _new.Visible = all;
        _new.Row = view == "list";
        Lay();
    }

    void Lay()
    {
        var room = _sheet.Size.X - 2 * Inset;
        if (room < 60 || _groups.Count == 0) return;
        var tall = CardShape.Of(_game).Tall;
        var rows = _view == "list";
        // Today's sizes; a finger gets a little more of them on one line.
        var gap = rows ? (App.Upright ? 4f : 6) : _view == "M" ? 18 : _view == "S" ? App.Touch ? 10 : 14 : 20;
        float w, h;
        int cols;
        if (rows) { cols = Math.Max(1, (int)((room + gap) / ((App.Upright ? 460 : 300) + gap))); w = (room - gap * (cols - 1)) / cols; h = 58; }
        else
        {
            var least = _view switch { "M" => 148f, "L" => 188f, _ => App.Upright ? 96f : App.Touch ? 100 : 112 };
            cols = Math.Max(1, (int)((room + gap) / (least + gap)));
            w = MathF.Floor((room - gap * (cols - 1)) / cols);
            h = DeckCard.High(w, tall, _view);
        }
        _heads.Clear();
        var y = 4f;
        var two = _groups[1].Cards.Count > 0;
        for (var g = 0; g < 2; g++)
        {
            var cards = _groups[g].Cards;
            if (g == 1 && !two) break;
            if (two) { _heads.Add((new(Inset, y, room, 24), $"{_groups[g].Title}  {cards.Count}")); y += 34; }
            var n = 0;
            var first = g == 0 && !_plain;
            // A line of small tiles is lower while all its names fit on one line.
            float High(int line) => _view == "S" && !cards.Skip(line * cols - (first ? 1 : 0)).Take(cols - (first && line == 0 ? 1 : 0)).Any(c => c.Long(w)) ? h - 17 : h;
            var tallest = High(0);
            Rect2 At()
            {
                if (n > 0 && n % cols == 0) { y += tallest + gap; tallest = High(n / cols); }
                return new(Inset + n++ % cols * (w + gap), y, w, h);
            }
            if (first)
            {
                var r = At();
                if (rows && cols == 1) { r.Size = new(w, 44); y -= h - 44; }
                else if (!rows) r.Size = new(w - 6, MathF.Round((w - 6) * tall));
                (_new.Position, _new.Size) = (r.Position, r.Size);
            }
            foreach (var c in cards) { var r = At(); (c.Position, c.Size) = (r.Position, r.Size); }
            y += (n > 0 ? tallest + gap : 0) + (two ? 8 : 0);
        }
        _sheet.CustomMinimumSize = new(0, y + 8);
        _sheet.QueueRedraw();
        if (_keep > 0) { var to = _keep; _keep = -1; GetVScrollBar().MaxValue = Math.Max(GetVScrollBar().MaxValue, y); Callable.From(() => { if (IsInstanceValid(this)) GetVScrollBar().Value = to; }).CallDeferred(); }
        Sight();
    }

    void Sight()
    {
        var top = (float)GetVScrollBar().Value;
        foreach (var c in _cards.Values) c.InSight = c.Position.Y + c.Size.Y > top - 200 && c.Position.Y < top + Size.Y + 200;
    }

    void Hold(DeckCard c, InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            if (b.Pressed && c.OnMenu(b.Position)) return;
            if (b.Pressed) { (_held, _down, _at, _grip, _since) = (c, b.GlobalPosition, b.GlobalPosition, b.Position, Time.GetTicksMsec()); SetProcess(!_plain); }
            else if (_held is not null) End(true);
        }
        else if (e is InputEventMouseMotion m) _at = m.GlobalPosition;
        else if (e is InputEventKey { Pressed: true, CtrlPressed: true } k && k.Keycode is Key.Left or Key.Right && !_plain)
        {
            var cards = _groups.First(g => g.Cards.Contains(c)).Cards;
            var to = cards.IndexOf(c) + (((InputEventKey)e).Keycode == Key.Left ? -1 : 1);
            if (to >= 0 && to < cards.Count) { cards.Remove(c); cards.Insert(to, c); Lay(); Arranged?.Invoke([.. cards.Select(x => x.Deck["id"].Str)]); }
            c.AcceptEvent();
        }
    }

    public override void _Process(double delta)
    {
        if (_held is null || !IsInstanceValid(_held)) { _held = null; SetProcess(false); return; }
        if (_ghost is null)
        {
            var far = _at.DistanceTo(_down) > 6;
            // A finger that moves at once scrolls; one that rests takes the deck up.
            if (App.Touch) { if (far) { _held = null; SetProcess(false); return; } if (Time.GetTicksMsec() - _since < 350) return; }
            else if (!far) return;
            Take();
        }
        _ghost!.GlobalPosition = _at - _grip;
        var cards = _groups.First(g => g.Cards.Contains(_held)).Cards;
        if (cards.Find(c => c != _held && c.GetGlobalRect().HasPoint(_at)) is { } onto) { var to = cards.IndexOf(onto); cards.Remove(_held); cards.Insert(to, _held); Lay(); }
        var r = GetGlobalRect();
        if (_at.Y < r.Position.Y + 48) ScrollVertical -= (int)(700 * delta); else if (_at.Y > r.End.Y - 48) ScrollVertical += (int)(700 * delta);
    }

    void Take()
    {
        _before = [.. _groups.First(g => g.Cards.Contains(_held!)).Cards];
        _held!.Dragged = true;
        _held.MouseFilter = MouseFilterEnum.Stop;
        _held.Modulate = Colors.White.A(.35f);
        var twin = new DeckCard(_game, _view) { MouseFilter = MouseFilterEnum.Ignore };
        twin.Show(_held.Deck); twin.InSight = true;
        twin.TopLevel = true; twin.ZIndex = 20; twin.Size = _held.Size;
        AddChild(twin);
        _ghost = twin;
    }

    void End(bool keep)
    {
        SetProcess(false);
        var c = _held; _held = null;
        if (_ghost is null || c is null) return;
        _ghost.QueueFree(); _ghost = null;
        c.Modulate = Colors.White; c.MouseFilter = MouseFilterEnum.Pass;
        var cards = _groups.First(g => g.Cards.Contains(c)).Cards;
        if (cards.SequenceEqual(_before!)) return;
        if (keep) { Arranged?.Invoke([.. cards.Select(x => x.Deck["id"].Str)]); return; }
        cards.Clear(); cards.AddRange(_before!); Lay();
    }
    public override void _UnhandledKeyInput(InputEvent e) { if (_ghost is not null && e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { End(false); GetViewport().SetInputAsHandled(); } }
}

/// <summary>The dashed place that starts a new deck.</summary>
public partial class NewDeck : BaseButton
{
    readonly string _text = "", _icon = "";
    bool _row;
    public bool Row { set { _row = value; QueueRedraw(); } }
    public NewDeck() { }
    public NewDeck(string text, string icon)
    {
        (_text, _icon) = (text, icon);
        AccessibilityName = text; FocusMode = FocusModeEnum.All; MouseFilter = MouseFilterEnum.Pass; MouseDefaultCursorShape = CursorShape.PointingHand;
        MouseEntered += QueueRedraw; MouseExited += QueueRedraw; FocusEntered += QueueRedraw; FocusExited += QueueRedraw;
    }
    public override void _Draw()
    {
        var on = IsHovered() && !App.Touch || HasFocus(true);
        DrawRect(new(Vector2.Zero, Size), on ? Look.Wash : Look.Pn.A(.72f));
        var c = on ? Look.Gold2 : Look.Gold.A(.7f);
        foreach (var (a, b) in new[] { (new Vector2(.5f, .5f), new Vector2(Size.X, .5f)), (new(.5f, Size.Y - .5f), new(Size.X, Size.Y - .5f)), (new(.5f, .5f), new(.5f, Size.Y)), (new(Size.X - .5f, .5f), new(Size.X - .5f, Size.Y)) }) DrawDashedLine(a, b, c, 1, 4);
        var font = Look.Sans(700);
        var size = _row || Size.X > 130 ? 14 : 13;
        var w = font.GetStringSize(_text, HorizontalAlignment.Left, -1, size).X;
        var icon = Look.Icon(_icon, 14);
        if (_row || Size.X > 130)
        {
            var x = (Size.X - w - 24) / 2;
            DrawTexture(icon, new(MathF.Round(x), MathF.Round(Size.Y / 2 - 7)), Look.Gold2);
            DrawString(font, new(x + 24, Size.Y / 2 + size * .36f), _text, HorizontalAlignment.Left, -1, size, Look.Gold2);
        }
        else
        {
            DrawTexture(icon, new(MathF.Round(Size.X / 2 - 7), MathF.Round(Size.Y / 2 - 20)), Look.Gold2);
            DrawString(font, new(0, Size.Y / 2 + 12), _text, HorizontalAlignment.Center, Size.X, size, Look.Gold2);
        }
    }
}

/// <summary>One deck: its picture on a small pile with its name under it, or a row.</summary>
public partial class DeckCard : Control
{
    readonly string _game = "";
    public string View { get; } = "S";
    public J Deck { get; private set; }
    /// <summary>It was just dragged: letting go opens nothing.</summary>
    public bool Dragged;
    readonly DeckArt _art = null!;
    readonly Label _name = null!, _line = null!, _foot = null!;
    readonly Label _flag = Ui.Text("", Look.Gold2, 11, 700);
    readonly PanelContainer _flagBox = new() { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
    readonly Button _menu = null!;
    bool _hover, _seen;
    Vector2 _down = new(-1, -1);

    public event Action<DeckCard>? Open;
    public event Action<DeckCard, Control>? Menu;

    public DeckCard() { }
    public DeckCard(string game, string view)
    {
        (_game, View) = (game, view);
        MouseFilter = MouseFilterEnum.Pass; FocusMode = FocusModeEnum.All; MouseDefaultCursorShape = CursorShape.PointingHand;
        _art = new DeckArt { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Ignore };
        var list = view == "list";
        _name = Ui.Text("", null, list || view == "L" ? 14 : 13, 700, true);
        if (view == "S")
        {
            _name.AutowrapMode = TextServer.AutowrapMode.WordSmart; _name.MaxLinesVisible = 2; _name.VerticalAlignment = VerticalAlignment.Top;
            _name.AddThemeConstantOverride("line_spacing", -1);
        }
        _line = Ui.Text("", Look.Muted, 12, 500, true);
        _foot = Ui.Text("", Look.Muted, 12, 500, true);
        _flagBox.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Shade, null, 6, 2));
        _flag.ClipText = true; _flag.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _menu = Ui.IconButton("chev", "Deck Menu", null, list ? Step.Normal : Step.Small);
        _menu.Pressed += () => Menu?.Invoke(this, _menu);
        _menu.Visible = Always;
        this.With(_art, _name, _line, _foot, _flagBox.With(_flag), _menu);
        Resized += Place;
        MouseEntered += () => { _hover = true; _menu.Visible = true; QueueRedraw(); };
        MouseExited += () => { _hover = false; _menu.Visible = Always; QueueRedraw(); };
        // The pointer over the menu button is still over the deck.
        _menu.MouseFilter = MouseFilterEnum.Pass;
        FocusEntered += QueueRedraw; FocusExited += QueueRedraw;
    }
    /// <summary>Small tiles show the menu under the pointer only; a finger can't hover.</summary>
    public bool OnMenu(Vector2 at) => _menu.Visible && _menu.GetRect().HasPoint(at);
    bool Always => View != "S" || App.Touch;

    public static float High(float w, float tall, string view) => view == "S" ? MathF.Round((w - 6) * tall) + 45 : MathF.Round(w * tall) + 70;
    /// <summary>Its name takes two lines at this width.</summary>
    public bool Long(float w) => Look.Sans(700).GetStringSize(_name.Text, HorizontalAlignment.Left, -1, _name.GetThemeFontSize("font_size")).X > w - 6;

    public bool InSight { set { if (_seen == value) return; _seen = value; Picture(); } }
    void Picture() { if (_seen) _art.Show(_game, Deck, View == "list" || View == "S" && App.Scale * Size.X < 200 ? "small" : "full"); }

    public void Show(J d)
    {
        Deck = d;
        var format = Session.Game(_game)["formats"].FirstOrDefault(f => f["id"].Str == d["format"].Str)["name"].Or(d["format"].Str);
        var line = Games.For(_game).DeckLine(d);
        if (line == format) line = "";
        var day = (d["changedAt"].Time ?? DateTimeOffset.Now).ToLocalTime();
        var when = day.Year == DateTime.Now.Year ? day.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture) : day.ToString("MMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture);
        List<string> flags = [];
        if (d["syncedFrom"].Str is { Length: > 0 } from) flags.Add("Synced · " + from);
        if (DeckBook.SidedBy(d) is > 0 and var n) flags.Add($"Sided {n}");
        _name.Text = d["name"].Str;
        _line.Text = line;
        _foot.Text = View == "list" ? string.Join(" · ", flags.Append(line).Append(format).Append(when).Where(s => s != "")) : $"{format} · {when}";
        _flag.Text = string.Join(" · ", flags);
        _flagBox.Visible = flags.Count > 0 && View != "list";
        TooltipText = App.Touch ? "" : d["name"].Str;
        AccessibilityName = d["name"].Str;
        if (_seen) Picture();
        Place();
    }

    void Place()
    {
        var tall = CardShape.Of(_game).Tall;
        if (View == "list")
        {
            var h = Size.Y - 10;
            (_art.Position, _art.Size) = (new(8, 5), new(h / tall, h));
            var x = 8 + h / tall + 12;
            var b = _menu.CustomMinimumSize;
            (_menu.Position, _menu.Size) = (new(Size.X - b.X - 8, (Size.Y - b.Y) / 2), b);
            var w = Size.X - x - b.X - 16;
            (_name.Position, _name.Size) = (new(x, 10), new(w, 19));
            (_foot.Position, _foot.Size) = (new(x, 30), new(w, 17));
            _line.Visible = false;
            return;
        }
        var face = new Vector2(Size.X - 6, MathF.Round((Size.X - 6) * tall));
        (_art.Position, _art.Size) = (Vector2.Zero, face);
        (_name.Position, _name.Size) = (new(View == "S" ? 2 : 0, face.Y + (View == "S" ? 11 : 15)), new(View == "S" ? face.X : Size.X, View == "S" ? 36 : 18));
        var m = _menu.CustomMinimumSize;
        if (View == "S") (_menu.Position, _menu.Size) = (new(face.X - m.X - 4, face.Y - m.Y - 4), m);
        else
        {
            var y = face.Y + 34;
            _line.Visible = _line.Text != "";
            (_line.Position, _line.Size) = (new(0, y), new(Size.X - m.X - 6, 17));
            (_foot.Position, _foot.Size) = (new(0, _line.Visible ? y + 17 : y), new(Size.X - m.X - 6, 17));
            (_menu.Position, _menu.Size) = (new(Size.X - m.X, y + 2), m);
        }
        _line.Visible &= View != "S"; _foot.Visible = View != "S";
        var fw = Math.Min(face.X - 8, Look.Sans(700).GetStringSize(_flag.Text, HorizontalAlignment.Left, -1, 11).X + 14);
        (_flagBox.Position, _flagBox.Size) = (new(4, 4), new(fw, 20));
        QueueRedraw();
    }

    public override void _Draw()
    {
        var tall = CardShape.Of(_game).Tall;
        if (View == "list")
        {
            DrawRect(new(Vector2.Zero, Size), Look.Pn.A(.82f));
            DrawRect(new(.5f, .5f, Size.X - 1, Size.Y - 1), _hover || HasFocus(true) ? Look.Gold : Look.Line, false, 1);
            if (_art.Texture is null) { DrawRect(new(_art.Position, _art.Size), Look.Pn2); DrawTexture(Look.Icon("deck", 16), _art.Position + _art.Size / 2 - new Vector2(8, 8), Look.Dim); }
            return;
        }
        var face = new Rect2(_art.Position, _art.Size);
        var round = (int)(CardShape.Of(_game).Round * face.Size.X);
        var sheet = new StyleBoxFlat { BgColor = Look.Pn2, BorderColor = Look.Line2, AntiAliasing = true };
        sheet.BorderWidthBottom = sheet.BorderWidthRight = sheet.BorderWidthLeft = sheet.BorderWidthTop = 1;
        sheet.SetCornerRadiusAll(round);
        sheet.ShadowColor = Colors.Black.A(.45f); sheet.ShadowSize = 10; sheet.ShadowOffset = new(0, 5);
        for (var i = 2; i >= 0; i--) { DrawStyleBox(sheet, new(face.Position + new Vector2(i * 3, i * 3), face.Size)); sheet.ShadowSize = 0; }
        if (_art.Texture is null) DrawTexture(Look.Icon("deck", 28), face.GetCenter() - new Vector2(14, 14), Look.Dim);
        if (!_hover && !HasFocus(true)) return;
        var ring = new StyleBoxFlat { DrawCenter = false, BorderColor = Look.Gold, AntiAliasing = true };
        ring.BorderWidthBottom = ring.BorderWidthRight = ring.BorderWidthLeft = ring.BorderWidthTop = 2;
        ring.SetCornerRadiusAll(round + 1);
        DrawStyleBox(ring, face.Grow(2));
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e.IsActionPressed("ui_accept") && HasFocus()) { Open?.Invoke(this); AcceptEvent(); return; }
        if (e is not InputEventMouseButton m) return;
        if (m is { ButtonIndex: MouseButton.Right, Pressed: true } && !App.Touch) { Menu?.Invoke(this, _menu); AcceptEvent(); }
        if (m.ButtonIndex != MouseButton.Left) return;
        if (m.Pressed) { _down = OnMenu(m.Position) ? new(-1, -1) : m.GlobalPosition; Dragged = false; return; }
        var tap = !Dragged && _down.X >= 0 && _down.DistanceTo(m.GlobalPosition) <= 8;
        _down = new(-1, -1);
        if (tap) Open?.Invoke(this);
    }
}
