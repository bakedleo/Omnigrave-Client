using Godot;

namespace Omnigrave;

public enum Step { Small, Normal, Large }

/// <summary>The parts every screen is made of. Use these before making a new control: they carry the sizes, fonts and colours of the app.</summary>
public static class Ui
{
    public const int Gap = 8;

    // ---- layout ----
    /// <summary>Adds children and returns the parent, so that a screen reads as a tree.</summary>
    public static T With<T>(this T parent, params Node?[] children) where T : Node { foreach (var c in children) if (c is not null) parent.AddChild(c); return parent; }
    /// <summary>Takes the free width (and height with `both`).</summary>
    public static T Grow<T>(this T c, bool both = false, float share = 1) where T : Control { c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; if (both) c.SizeFlagsVertical = Control.SizeFlags.ExpandFill; c.SizeFlagsStretchRatio = share; return c; }
    public static T GrowDown<T>(this T c, float share = 1) where T : Control { c.SizeFlagsVertical = Control.SizeFlags.ExpandFill; c.SizeFlagsStretchRatio = share; return c; }
    public static T Fill<T>(this T c) where T : Control { c.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); return c; }
    public static T Middle<T>(this T c) where T : Control { c.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; return c; }
    public static T Wide<T>(this T c, float width) where T : Control { c.CustomMinimumSize = new(width, c.CustomMinimumSize.Y); return c; }
    public static T High<T>(this T c, float height) where T : Control { c.CustomMinimumSize = new(c.CustomMinimumSize.X, height); return c; }
    public static T Do<T>(this T c, Action<T> with) { with(c); return c; }
    public static T Named<T>(this T c, string name) where T : Node { c.Name = name; return c; }
    /// <summary>Removes and frees all children.</summary>
    public static T Clear<T>(this T parent) where T : Node { foreach (var c in parent.GetChildren()) { parent.RemoveChild(c); c.QueueFree(); } return parent; }

    public static HBoxContainer Row(params Node?[] children) => Row(Gap, children);
    public static HBoxContainer Row(int gap, params Node?[] children) { var b = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass }; b.AddThemeConstantOverride("separation", gap); return b.With(children); }
    public static VBoxContainer Col(params Node?[] children) => Col(Gap, children);
    public static VBoxContainer Col(int gap, params Node?[] children) { var b = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass }; b.AddThemeConstantOverride("separation", gap); return b.With(children); }
    /// <summary>Children side by side that wrap onto new lines.</summary>
    public static HFlowContainer Flow(int gap, params Node?[] children) { var b = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Pass }; b.AddThemeConstantOverride("h_separation", gap); b.AddThemeConstantOverride("v_separation", gap); return b.With(children); }
    public static Control Space() => new() { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
    public static MarginContainer Pad(Control inside, float x, float y) => Pad(inside, x, y, x, y);
    public static MarginContainer Pad(Control inside, float left, float top, float right, float bottom)
    {
        var m = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Pass, SizeFlagsHorizontal = inside.SizeFlagsHorizontal, SizeFlagsVertical = inside.SizeFlagsVertical, SizeFlagsStretchRatio = inside.SizeFlagsStretchRatio };
        m.AddThemeConstantOverride("margin_left", (int)left); m.AddThemeConstantOverride("margin_top", (int)top); m.AddThemeConstantOverride("margin_right", (int)right); m.AddThemeConstantOverride("margin_bottom", (int)bottom);
        return m.With(inside);
    }
    /// <summary>Scrolls downwards (or sideways). Drag with a finger, wheel with a mouse.</summary>
    public static ScrollContainer Scroll(Control inside, bool sideways = false)
    {
        inside.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (sideways) inside.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        // A finger moves the page itself: no bar takes room beside it.
        var on = App.Touch ? ScrollContainer.ScrollMode.ShowNever : ScrollContainer.ScrollMode.Auto;
        return new ScrollContainer { HorizontalScrollMode = sideways ? on : ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = sideways ? ScrollContainer.ScrollMode.Disabled : on,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, ScrollDeadzone = 8 }.With(inside);
    }
    public static Control Line() => new ColorRect { Color = Look.Line.A(.6f), CustomMinimumSize = new(0, 1), MouseFilter = Control.MouseFilterEnum.Ignore };

    // ---- text ----
    /// <summary>One line of text. It is cut with an ellipsis when it has to be narrower and `cut` is set.</summary>
    public static Label Text(string text, Color? color = null, int size = 13, int weight = 500, bool cut = false)
    {
        var l = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontOverride("font", Look.Sans(weight));
        l.AddThemeFontSizeOverride("font_size", Look.Px(size));
        l.AddThemeColorOverride("font_color", color ?? Look.Text);
        if (cut) { l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; l.ClipText = true; l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; }
        return l;
    }
    public static Label Muted(string text, int size = 13) => Text(text, Look.Muted, size);
    /// <summary>Several lines that wrap.</summary>
    public static Label Lines(string text, Color? color = null, int size = 13, int weight = 500) { var l = Text(text, color, size, weight); l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; return l; }
    /// <summary>A small capital label over a field.</summary>
    public static Label Caps(string text, Color? color = null) { var l = Text(text.ToUpperInvariant(), color ?? Look.Muted, 11, 700); l.AddThemeFontOverride("font", Look.Caps()); return l; }
    /// <summary>A heading in the display font. Not for names that players chose.</summary>
    public static Label Title(string text, int size = 17, Color? color = null) { var l = Text(text, color ?? Look.Text, size); l.AddThemeFontOverride("font", Look.Display()); return l; }

    // ---- controls ----
    public static TextureRect Icon(string name, int size = 16, Color? color = null) => new()
        { Texture = Look.Icon(name, size), Modulate = color ?? Look.Text, StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = Control.MouseFilterEnum.Ignore };

    static float High(Step size) => size switch { Step.Small => 28, Step.Large => 40, _ => 32 } + (App.Touch && size != Step.Large ? 4 : 0);

    /// <summary>A button. Title Case, a verb where possible. `icon` is a key of data/icons.json.</summary>
    public static Button Button(string text, Action? press = null, string? icon = null, bool primary = false, Step size = Step.Normal, string? kind = null)
    {
        var b = new Button { Text = text, ThemeTypeVariation = kind ?? (primary ? "Primary" : "Button") + (size == Step.Normal ? "" : size.ToString()), CustomMinimumSize = new(0, High(size)), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, FocusMode = Control.FocusModeEnum.All, MouseFilter = Control.MouseFilterEnum.Pass, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        if (kind is null && !primary && size == Step.Normal) b.ThemeTypeVariation = "";
        if (icon is not null) b.Icon = Look.Icon(icon, size == Step.Small ? 14 : 16);
        if (icon is not null && text != "") Together(b);
        if (press is not null) b.Pressed += press;
        return b;
    }
    // On a button wider than its words Godot leaves the icon at the edge. Here icon and words stand in the middle together.
    static void Together(Button b)
    {
        string[] states = ["normal", "hover", "pressed", "hover_pressed", "focus", "disabled"];
        var colors = new Dictionary<string, Color>();
        b.Ready += () => { foreach (var s in states) { colors[s] = b.GetThemeColor($"icon_{s}_color"); b.AddThemeColorOverride($"icon_{s}_color", Colors.Transparent); } };
        b.Draw += () =>
        {
            if (b.Icon is not { } icon || colors.Count == 0) return;
            var state = b.GetDrawMode() switch { BaseButton.DrawMode.Hover => "hover", BaseButton.DrawMode.Pressed => "pressed", BaseButton.DrawMode.HoverPressed => "hover_pressed", BaseButton.DrawMode.Disabled => "disabled", _ => "normal" };
            var box = b.GetThemeStylebox("normal");
            float sep = b.GetThemeConstant("h_separation"), wide = icon.GetWidth(), left = box.GetMargin(Side.Left), room = b.Size.X - left - box.GetMargin(Side.Right) - wide - sep;
            var words = b.GetThemeFont("font").GetStringSize(b.Text, fontSize: b.GetThemeFontSize("font_size")).X;
            var x = b.Alignment == HorizontalAlignment.Center ? Math.Max(0, (room - words) / 2) : 0;
            // With the icon on the right Godot leaves the room for it there.
            if (b.IconAlignment == HorizontalAlignment.Right) x += words + sep;
            b.DrawTexture(icon, new Vector2(left + x, (b.Size.Y - icon.GetHeight()) / 2).Round(), colors[state]);
        };
    }
    /// <summary>A square button with only an icon. `tip` names it for the pointer and for screen readers.</summary>
    public static Button IconButton(string icon, string tip, Action? press = null, Step size = Step.Normal, string? kind = null)
    {
        var b = Button("", press, icon, false, size, kind);
        b.CustomMinimumSize = new(High(size), High(size));
        b.IconAlignment = HorizontalAlignment.Center;
        b.TooltipText = tip;
        b.AccessibilityName = tip;
        foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "hover_pressed" })
            b.AddThemeStyleboxOverride(state, Slim(Look.Sheet.GetStylebox(state, kind ?? "Button")));
        return b;
    }
    /// <summary>Less room left and right of a button's words, for narrow rows.</summary>
    public static Button Tight(this Button b, float pad = 7)
    {
        foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "hover_pressed" })
            b.AddThemeStyleboxOverride(state, ((StyleBox)b.GetThemeStylebox(state, b.ThemeTypeVariation == "" ? "Button" : b.ThemeTypeVariation).Duplicate()).Do(x => x.ContentMarginLeft = x.ContentMarginRight = pad));
        return b;
    }
    static StyleBox Slim(StyleBox from) { var b = (StyleBox)from.Duplicate(); b.ContentMarginLeft = b.ContentMarginRight = 0; return b; }

    public static LineEdit Input(string placeholder = "", string text = "", Action<string>? changed = null, bool secret = false)
    {
        var e = new LineEdit { PlaceholderText = placeholder, Text = text, Secret = secret, CustomMinimumSize = new(80, High(Step.Normal)), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ContextMenuEnabled = true, SelectAllOnFocus = false };
        if (secret) e.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Password;
        if (changed is not null) e.TextChanged += s => changed(s);
        return e;
    }
    /// <summary>A search box with its icon.</summary>
    public static LineEdit Search(string placeholder, Action<string> changed)
    {
        var e = Input(placeholder, "", changed);
        var icon = Icon("search", 14, Look.Muted);
        icon.MouseFilter = Control.MouseFilterEnum.Ignore;
        e.AddChild(icon);
        icon.AnchorTop = icon.AnchorBottom = .5f;
        (icon.OffsetLeft, icon.OffsetRight, icon.OffsetTop, icon.OffsetBottom) = (10, 24, -7, 7);
        void Room() { foreach (var state in new[] { "normal", "focus", "read_only" }) { var box = (StyleBox)e.GetThemeStylebox(state).Duplicate(); box.ContentMarginLeft = 32; e.AddThemeStyleboxOverride(state, box); } }
        e.Ready += Room;
        return e;
    }
    /// <summary>A label over a control.</summary>
    public static VBoxContainer Field(string label, Control control) => Col(5, Caps(label), control);

    /// <summary>A few choices side by side, one of them on.</summary>
    public static PanelContainer Choice<T>(IEnumerable<(T Value, string Name)> options, T value, Action<T> pick, bool wide = false) where T : notnull
    {
        var frame = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        frame.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Bg0.A(.62f), Look.Line2, 1, 1));
        var row = Row(0);
        var group = new ButtonGroup();
        foreach (var (v, name) in options)
        {
            var b = new Button { Text = name, ThemeTypeVariation = "Choice", ToggleMode = true, ButtonGroup = group, ButtonPressed = EqualityComparer<T>.Default.Equals(v, value), CustomMinimumSize = new(0, High(Step.Normal) - 2), MouseFilter = Control.MouseFilterEnum.Pass, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
            if (wide) b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            b.Pressed += () => pick(v);
            if (row.GetChildCount() > 0) row.AddChild(new ColorRect { Color = Look.Line2, CustomMinimumSize = new(1, 0), MouseFilter = Control.MouseFilterEnum.Ignore });
            row.AddChild(b);
        }
        if (wide) frame.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return frame.With(row);
    }

    /// <summary>A drop-down list.</summary>
    public static OptionButton Select<T>(IEnumerable<(T Value, string Name)> options, T value, Action<T> pick) where T : notnull
    {
        var list = options.ToList();
        var o = new OptionButton { CustomMinimumSize = new(0, High(Step.Normal)), FitToLongestItem = false, ClipText = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = HorizontalAlignment.Left, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        foreach (var (_, name) in list) o.AddItem(name);
        o.Select(list.FindIndex(x => EqualityComparer<T>.Default.Equals(x.Value, value)));
        o.ItemSelected += i => pick(list[(int)i].Value);
        return o;
    }

    public static HSlider Slider(double value, Action<double> change, double min = 0, double max = 1, double step = .01)
    {
        var s = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, CustomMinimumSize = new(100, 24), Scrollable = false };
        s.ValueChanged += v => change(v);
        return s;
    }
    public static Toggle Switch(bool on, Action<bool> change) => new(on, change);

    public enum Tone { Plain, On, Good, Bad }
    /// <summary>A small framed word: a format, a count, a state.</summary>
    public static PanelContainer Chip(string text, Tone tone = Tone.Plain, string? icon = null)
    {
        var (ink, edge, fill) = tone switch { Tone.On => (Look.Gold2, Look.Gold, Look.Wash), Tone.Good => (Look.Green, Look.Green.A(.5f), Look.Green.A(.08f)), Tone.Bad => (Look.Red2, Look.Red.A(.5f), Look.Red.A(.08f)), _ => (Look.Muted, Look.Line, Look.Bg2) };
        var p = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, CustomMinimumSize = new(0, 24), MouseFilter = Control.MouseFilterEnum.Pass };
        p.AddThemeStyleboxOverride("panel", LookTheme.Flat(fill, edge, 8, 1));
        return p.With(Row(5, icon is null ? null : Icon(icon, 13, ink), Text(text, ink, 12, 600)));
    }

    /// <summary>A panel with a title line. `head` stands at the right of the title: counts, buttons.</summary>
    public static PanelContainer Panel(string? title, Control body, params Node?[] head)
    {
        var p = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        var col = Col(0);
        if (title is not null)
        {
            var bar = new PanelContainer { CustomMinimumSize = new(0, 46) };
            bar.AddThemeStyleboxOverride("panel", LookTheme.Pad(new RuleBox(), 16));
            col.AddChild(bar.With(Row(Title(title).Named("Title"), Space()).With(head)));
        }
        body.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        return p.With(col.With(body));
    }

    /// <summary>A row of a list. Give `press` when it can be pressed and `on` when it is the chosen one.</summary>
    public static Button Item(Control inside, Action? press, bool on = false, float height = 44)
    {
        var b = new Button { ThemeTypeVariation = "Item", ToggleMode = on, ButtonPressed = on, CustomMinimumSize = new(0, height), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass, MouseDefaultCursorShape = Control.CursorShape.PointingHand, FocusMode = Control.FocusModeEnum.All };
        if (press is not null) b.Pressed += press;
        var pad = Pad(inside, 12, 0).Fill();
        Quiet(pad);
        // A button does not grow with what lies on it by itself; words that wrap need it to.
        var given = height;
        void Fit()
        {
            // A height given from outside stays.
            if (Math.Abs(b.CustomMinimumSize.Y - given) > .1f || b.Size.X < 1) return;
            given = Math.Max(height, pad.GetCombinedMinimumSize().Y + 10);
            b.CustomMinimumSize = new(b.CustomMinimumSize.X, given);
        }
        pad.MinimumSizeChanged += Fit;
        b.Resized += Fit;
        return b.With(pad);
    }
    /// <summary>Lets presses through to what lies under a control.</summary>
    public static void Quiet(Control c) { if (c is not (Godot.BaseButton or LineEdit or Godot.Range)) c.MouseFilter = Control.MouseFilterEnum.Ignore; foreach (var k in c.GetChildren()) if (k is Control kc) Quiet(kc); }

    /// <summary>A name on the left, its value or control on the right.</summary>
    public static HBoxContainer Pair(string name, Control value) => Row(12, Muted(name).Do(l => l.Grow()), value).High(32);
    public static HBoxContainer Pair(string name, string value) => Pair(name, Text(value, null, 13, 700));

    /// <summary>A card's picture from the server. It fills in when it arrives. `size` is "small" or "full".</summary>
    public static CardArt Card(string game, string key, string size = "small") => new(game, key, size);
}

/// <summary>On or off.</summary>
public partial class Toggle : BaseButton
{
    public Toggle() { }
    public Toggle(bool on, Action<bool> change)
    {
        ToggleMode = true; ButtonPressed = on; CustomMinimumSize = new(38, 22); SizeFlagsVertical = SizeFlags.ShrinkCenter; MouseDefaultCursorShape = CursorShape.PointingHand;
        Toggled += v => { QueueRedraw(); change(v); };
    }
    public override void _Draw()
    {
        var r = new Rect2(0, (Size.Y - 18) / 2, 34, 18);
        DrawRect(r, ButtonPressed ? Look.Gold : Look.Bg2);
        DrawRect(r, ButtonPressed ? Look.GoldHi : Look.Line2, false, 1);
        DrawRect(new(ButtonPressed ? r.End.X - 15 : r.Position.X + 3, r.Position.Y + 3, 12, 12), ButtonPressed ? Look.OnGold : Look.Muted);
        if (HasFocus()) DrawRect(r.Grow(2), Look.Gold2, false, 1);
    }
}
