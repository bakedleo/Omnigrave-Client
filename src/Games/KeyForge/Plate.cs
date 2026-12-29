using Godot;

namespace Omnigrave.Games.KeyForge;

/// <summary>What stands in a player's plate: name, houses with the active one lit, æmber against the cost of a key, the keys, and chains, tide and token creature when there are any.</summary>
partial class Plate : BoxContainer
{
    /// <summary>The æmber count, where flying æmber lands.</summary>
    public Control Pool { get; private set; } = null!;
    /// <summary>The player looks at the token creature's card.</summary>
    public event Action<string>? Looked;
    static readonly Dictionary<string, Color> Inks = new() { ["red"] = new("ff5d55"), ["blue"] = new("56a8ff"), ["yellow"] = new("ffd34f") };

    /// <summary>The colour of a key.</summary>
    public static Color Ink(string key) => !Inks.TryGetValue(key, out var ink) ? Look.Text : Look.Light ? ink.Darkened(key == "yellow" ? .35f : .2f) : ink;

    readonly Label _name = null!, _pool = null!, _cost = null!;
    readonly HBoxContainer _houses = null!, _keys = null!, _more = null!, _token = null!;
    readonly Label _away = null!, _time = null!;
    /// <summary>Held sideways, a phone's rail has no line to spare for the token creature.</summary>
    readonly bool _tokenAbove;
    readonly bool _flat, _roomy;
    string _shown = "";
    int _forged = -1, _count = -1;
    Tween? _later;

    public Plate() { }
    /// <param name="flat">Small, as on a phone. `bar`: all in one line, over or under the table of a phone held upright. `roomy`: the same on a tablet.</param>
    public Plate(bool flat, bool bar, bool roomy = false)
    {
        _roomy = roomy;
        _flat = flat;
        Vertical = true;
        AddThemeConstantOverride("separation", flat ? 2 : 4);
        MouseFilter = MouseFilterEnum.Ignore;
        _name = Ui.Text("", Look.Gold, roomy ? 15 : flat ? 12 : 13, 600, true);
        _name.AddThemeFontOverride("font", Look.Display());
        _away = Ui.Text("Away", Look.Red2, 11, 700).Do(l => l.Visible = false);
        _houses = Ui.Row(flat && !roomy ? 0 : 3);
        _pool = Ui.Text("0", Look.Bright, roomy ? 25 : flat ? 20 : 27, 700);
        _cost = Ui.Text("", Look.Muted, roomy ? 14 : flat ? 12 : 13, 600);
        _keys = Ui.Row(flat && !roomy ? 0 : 4);
        Pool = Ui.Row(flat ? 3 : 5, Symbols.Icon("aember", roomy ? 22 : flat ? 16 : 25), _pool, _cost.Do(l => l.SizeFlagsVertical = SizeFlags.ShrinkEnd));
        _token = Ui.Row(0).Do(t => t.Visible = flat && !bar);
        // On a phone held upright the houses stand in the second line, so that the name has room.
        _time = Ui.Text("", Look.Muted, 12, 700);
        var top = roomy ? Ui.Row(10, _name, _away, _time, _houses) : Ui.Row(flat ? 6 : 8, _name.Grow(), _away, _time, _token, bar ? null : _houses);
        var low = Ui.Row(flat ? 6 : 8, Pool, bar ? null : Ui.Space(), _keys);
        _more = Ui.Row(bar ? 10 : 14);
        _tokenAbove = flat && !bar;
        if (roomy)
        {
            AddChild(Ui.Pad(Ui.Col(0, Ui.Row(18, top, low, Ui.Space()), _more), 16, 0, 12, 0));
        }
        else if (bar) AddChild(Ui.Pad(Ui.Col(0, Ui.Row(6, top.Grow(), low), Ui.Row(10, _houses, _more.Grow())), 10, 0, 8, 0));
        else if (flat) { AddChild(Ui.Pad(Ui.Col(1, top, low), 10, 2, 8, 2)); AddChild(Ui.Pad(_more, 10, 0, 8, 0)); }
        else this.With(top, low, _more);
        if (flat) Alignment = AlignmentMode.Center;
        foreach (var c in GetChildren().OfType<Control>()) Pass(c);
    }
    static void Pass(Control c) { c.MouseFilter = MouseFilterEnum.Pass; foreach (var k in c.GetChildren().OfType<Control>()) Pass(k); }

    /// <summary>The next board has nothing to do with this one: no gain is shown.</summary>
    public void Forget() { _count = _forged = -1; _later?.Kill(); }

    /// <param name="house">The active house, on the plate of the player whose turn it is.</param>
    /// <param name="late">Seconds until the æmber that is on its way has landed: only then the count rises.</param>
    public void Show(Side s, Board b, string name, bool away, string time, bool runs, bool turn, string house, float late = 0)
    {
        _name.Text = name.ToUpperInvariant();
        if (_roomy) _name.CustomMinimumSize = new(Math.Min(_name.GetThemeFont("font").GetStringSize(_name.Text, fontSize: _name.GetThemeFontSize("font_size")).X + 2, 260), 0);
        _name.AddThemeColorOverride("font_color", turn ? Look.Gold2 : Look.Gold);
        _away.Visible = away;
        _time.Visible = time != "";
        _time.Text = time;
        _time.AddThemeColorOverride("font_color", runs ? Look.Text : Look.Muted);
        _cost.Text = "/ " + s.KeyCost;
        // Told again while the æmber is still on its way.
        var waits = _later?.IsRunning() == true && _count == s.Aember;
        var before = _count;
        _count = s.Aember;
        if (!waits) _later?.Kill();
        if (waits) { }
        else if (late > 0 && _count > before && before >= 0) { _later = CreateTween(); _later.TweenInterval(late); _later.TweenCallback(Callable.From(Count)); } else Count();
        void Count()
        {
            _pool.Text = _count.ToString();
            _pool.AddThemeColorOverride("font_color", _count >= s.KeyCost ? Look.Gold2 : Look.Bright);
            if (before >= 0 && before != _count && Settings.Motion) Rise(_count - before);
        }

        var flat = _flat;
        var now = $"{string.Join(',', s.Houses)} {house} {string.Join(',', s.Plate)} {s.Chains} {b.Tides} {b.High} {s.Token} {App.Scale}";
        if (now == _shown) return;
        _shown = now;
        _houses.Clear();
        foreach (var h in s.Houses) _houses.AddChild(new Badge(h, h == house, flat && !_roomy ? 21 : 26));
        _keys.Clear();
        var many = s.KeysToWin > 3;
        var forged = s.Keys.Count;
        foreach (var (color, done, cost) in s.Plate)
        {
            var size = flat && !_roomy ? 16 : many ? 17 : 20;
            var key = Symbols.Icon("key", size, false, done ? Ink(color) : cost is null ? Look.Line2 : Ink(color).Lerp(Look.Line2, .45f));
            key.MouseFilter = MouseFilterEnum.Pass;
            key.TooltipText = $"{Names.Capital(color)} Key{(cost is not null && !done ? $" · {cost}" : "")}";
            key.CustomMinimumSize = new(flat && !_roomy ? 16 : many ? 22 : 26, 26);
            if (cost is not null && !done) { var n = Ui.Text(cost.Value.ToString(), Colors.White, 11, 700); n.AddThemeConstantOverride("outline_size", 4); n.AddThemeColorOverride("font_outline_color", Colors.Black); n.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight); n.GrowHorizontal = GrowDirection.Begin; n.GrowVertical = GrowDirection.Begin; key.AddChild(n); }
            _keys.AddChild(key);
        }
        if (_forged >= 0 && forged > _forged && Settings.Motion && _keys.GetChildren().OfType<TextureRect>().ElementAtOrDefault(Array.IndexOf(Names.Keys, s.Keys[^1])) is { } just)
        {
            just.PivotOffset = just.CustomMinimumSize / 2;
            just.Scale = Vector2.One * 2.6f; just.Modulate = new(3, 3, 3);
            var t = just.CreateTween().SetParallel().SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
            t.TweenProperty(just, "scale", Vector2.One, .9); t.TweenProperty(just, "modulate", Colors.White, .9);
        }
        _forged = forged;

        _more.Clear();
        _token.Clear();
        if (s.Chains > 0) _more.AddChild(Ui.Row(5, Symbols.Icon("chain", 15, true, Look.Light ? Look.Muted : null), Ui.Text(s.Chains.ToString(), Look.Muted, 13, 700)));
        if (b.Tides)
        {
            var (word, ink) = b.High is null ? ("Neutral", Look.Muted) : b.High == s.Seat ? ("High", new Color(Look.Light ? "0b6f8c" : "bfeaff")) : ("Low", Look.Dim);
            _more.AddChild(Ui.Row(5, Symbols.Icon("tide", 15, true, ink), Ui.Text(word, ink, 13, 700)).Do(r => r.TooltipText = word + " Tide"));
        }
        if (s.Token != "")
        {
            var token = new Button { CustomMinimumSize = new(24, 24), TooltipText = "Token Creature", AccessibilityName = "Token Creature", Icon = Symbols.Get("token", 16), IconAlignment = HorizontalAlignment.Center, ThemeTypeVariation = "Ghost" };
            token.Pressed += () => Looked?.Invoke(s.Token);
            token.MouseEntered += () => Looked?.Invoke(s.Token);
            if (_tokenAbove) _token.AddChild(token); else _more.With(Ui.Space(), token);
        }
        _more.Visible = _more.GetChildCount() > 0;
    }

    Label? _rise;
    int _risen;
    /// <summary>A gain or a loss beside the count.</summary>
    void Rise(int by)
    {
        // Gains right after each other add up in one number.
        if (_rise is not null && IsInstanceValid(_rise) && !_rise.IsQueuedForDeletion()) { if (_risen > 0 == by > 0) by += _risen; _rise.QueueFree(); }
        _risen = by;
        var l = Ui.Text(by > 0 ? "+" + by : by.ToString(), by > 0 ? Look.Green : Look.Red2, 14, 800);
        _rise = l;
        l.MouseFilter = MouseFilterEnum.Ignore;
        // It hangs on the count and moves along when the panel does. There is room under it on an upright phone, after the cost on one held sideways, over the cost elsewhere.
        _pool.AddChild(l);
        var at = _tokenAbove ? new Vector2(_pool.Size.X + _cost.Size.X + 12, 5) : _flat ? new Vector2(-1, _roomy ? 27 : 23) : new Vector2(_pool.Size.X + 4, -5);
        l.Position = at + new Vector2(0, 6);
        var t = l.CreateTween();
        t.TweenProperty(l, "position", at, .18);
        t.TweenInterval(.7);
        t.TweenProperty(l, "position", at - new Vector2(0, _flat ? 5 : 14), .37);
        t.Parallel().TweenProperty(l, "modulate:a", 0, .37);
        t.TweenCallback(Callable.From(l.QueueFree));
    }

    sealed partial class Badge : TextureRect
    {
        readonly bool _on;
        public Badge() { }
        public Badge(string house, bool on, int size)
        {
            _on = on;
            Texture = Symbols.Get(house, size - 4);
            StretchMode = StretchModeEnum.KeepCentered;
            CustomMinimumSize = new(size, size);
            TooltipText = Names.House(house);
            SelfModulate = Colors.White.A(on ? 1 : .6f);
            MouseFilter = MouseFilterEnum.Pass;
        }
        public override void _Draw() { if (_on) { DrawRect(new(Vector2.Zero, Size), Look.Text.A(.12f)); DrawRect(new Rect2(Vector2.Zero, Size).Grow(-.5f), Look.Gold, false, 1); } }
    }
}
