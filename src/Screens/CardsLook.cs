using Godot;

namespace Omnigrave.Screens;

/// <summary>How a list of cards is shown: names under the cards, their size and the order. Remembered for each game on this device; none of it is a filter.</summary>
public sealed class CardLook
{
    readonly string _game, _sizeKey;
    public (string Id, string Name)[] Sorts { get; }
    public bool Names { get; private set; }
    /// <summary>S, M or L.</summary>
    public string Size { get; private set; }
    public string Sort { get; private set; }
    /// <summary>One of them changed. Set by <see cref="CardFrame.Use"/>, so that only the frame in sight hears it.</summary>
    public Action Changed = () => { };

    /// <param name="sizeKey">Keeps a screen's size apart from the others', such as "size.builder".</param>
    public CardLook(string game, (string Id, string Name)[] sorts, bool names = true, string size = "M", string sizeKey = "size")
    {
        _game = game; _sizeKey = sizeKey; Sorts = sorts;
        Names = Keep.Get(game, "names", names ? "1" : "0") == "1";
        Size = Keep.Get(game, sizeKey, size);
        if (Size is not ("S" or "M" or "L")) Size = size;
        var sort = Keep.Get(game, "sort");
        Sort = sorts.Any(x => x.Id == sort) ? sort : sorts[0].Id;
    }

    public void SetNames(bool on) { Names = on; Keep.Set(_game, "names", on ? "1" : "0"); Changed(); }
    public void SetSize(string size) { Size = size; Keep.Set(_game, _sizeKey, size); Changed(); }
    public void SetSort(string sort) { Sort = sort; Keep.Set(_game, "sort", sort); Changed(); }
}

/// <summary>Small things a game's screens remember on this device.</summary>
public static class Keep
{
    public static string Get(string game, string key, string other = "") => Settings.More.GetValueOrDefault($"{game}.{key}", other);
    public static void Set(string game, string key, string value) { if (Get(game, key, "\0") == value) return; Settings.More[$"{game}.{key}"] = value; Settings.Save(); }
}

/// <summary>Controls the card screens add to <see cref="Ui"/>.</summary>
public static class CardUi
{
    /// <summary>A small framed word that is on or off.</summary>
    public static Button Chip(string text, bool on, Action<bool> change, Texture2D? icon = null)
    {
        var b = Ui.Button(text);
        b.ToggleMode = true;
        b.SetPressedNoSignal(on);
        b.AddThemeFontSizeOverride("font_size", (int)MathF.Round(12 * Look.Type));
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" }) b.AddThemeStyleboxOverride(state, new ChipBox { On = state.Contains("pressed"), Over = state.Contains("hover"), ContentMarginLeft = 9, ContentMarginRight = 9 });
        b.AddThemeColorOverride("font_color", Look.Muted);
        if (icon is not null) { b.Icon = icon; foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" }) b.AddThemeColorOverride($"icon_{s}_color", Colors.White); }
        b.Toggled += v => change(v);
        return b;
    }

    /// <summary>A panel with a count or controls right beside its title, and more at the right.</summary>
    public static PanelContainer Panel(string title, Control body, Node?[] beside, params Node?[] right)
    {
        var p = Ui.Panel(title, body, right);
        var name = (Label)p.FindChild("Title", true, false);
        var row = name.GetParent();
        for (var i = 0; i < beside.Length; i++) if (beside[i] is { } n) { row.AddChild(n); row.MoveChild(n, name.GetIndex() + 1 + i); }
        if (title == "") name.Visible = false;
        return p;
    }

    /// <summary>The line with a panel's title, by which it is dragged.</summary>
    public static Control? HeadOf(Control panel) => (panel.FindChild("Title", true, false)?.GetParent() as Control)?.GetParent() as Control;

    /// <summary>A card's picture with its corners cut.</summary>
    public static CardArt Picture(string game, string key, string size = "small")
    {
        var a = new CardArt(key == "" ? "" : DeckArt.CardPath(game, key, size)) { StretchMode = TextureRect.StretchModeEnum.Scale, Material = CardShape.Of(game).Cut };
        return a;
    }

    /// <summary>A card's full picture over the whole window.</summary>
    public static void Zoom(string game, string key)
    {
        var s = CardShape.Of(game);
        var box = App.Clear.Size - new Vector2(32, 32);
        var h = Math.Min(Math.Min(box.Y, box.X * s.Tall), 1000);
        CardOver.Show(new CenterContainer().With(Picture(game, key, "full").Do(p => p.CustomMinimumSize = new(h / s.Tall, h))));
    }

    /// <summary>A short whole number, null when empty.</summary>
    public static LineEdit Number(string name, int? value, Action<int?> change, float width = 74, int digits = 2)
    {
        var e = Ui.Input(name, value?.ToString() ?? "").Wide(width);
        e.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        e.MaxLength = digits; e.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number; e.TooltipText = name;
        e.TextChanged += t =>
        {
            var only = string.Concat(t.Where(char.IsAsciiDigit));
            if (only != t) { var at = e.CaretColumn; e.Text = only; e.CaretColumn = Math.Max(0, at - 1); }
            change(only == "" ? null : int.Parse(only));
        };
        return e;
    }
}

/// <summary>The frame of <see cref="CardUi.Chip"/>.</summary>
public partial class ChipBox : StyleBox
{
    public bool On, Over;
    public override void _Draw(Rid on, Rect2 r)
    {
        Brush.Fill(on, r, On ? Look.Wash : Look.Bg2.A(.8f));
        Brush.Frame(on, r, On || Over ? Look.Gold : Look.Line2);
        if (On) Brush.Corner(on, r, 6, Look.Gold);
    }
}

/// <summary>The top of a list of cards: search, order, names and size, the same in every game. The game's own filters come below, on a small screen behind a button.</summary>
public partial class CardFilters : VBoxContainer
{
    readonly CardLook _look = null!;
    readonly Control? _more;
    readonly List<Control> _hides = [];
    readonly Button? _open;
    readonly bool _folded;
    readonly Timer _typed = new() { OneShot = true, WaitTime = .07 };
    public LineEdit Search { get; } = null!;
    static readonly HashSet<string> Opened = [];

    /// <summary>A narrow window or an upright or low touch screen: names, size and the game's filters wait behind Filters.</summary>
    public static bool Tight => App.It.Size.X < 1100 || App.Touch && (App.It.Size.Y > App.It.Size.X || App.It.Size.Y < 500);

    public CardFilters() { }
    /// <param name="words">What was typed, a moment after the last key.</param>
    /// <param name="quick">Filters that always show, in a row of their own.</param>
    /// <param name="style">How the game's cards look, beside Names and the size.</param>
    /// <param name="more">The other filters: one or more rows.</param>
    /// <param name="folded">Keeps them behind the button on every screen.</param>
    public CardFilters(CardLook look, string placeholder, string text, Action<string> words, Control? quick = null, Control? style = null, Control? more = null, bool folded = false, string key = "")
    {
        _look = look; _more = more; _folded = folded;
        AddThemeConstantOverride("separation", 8);
        AddChild(_typed);
        Search = Ui.Search(placeholder, _ => _typed.Start()).Wide(120);
        Search.Text = text;
        Search.SizeFlagsStretchRatio = 2;
        Search.TextSubmitted += _ => { Search.ReleaseFocus(); };
        _typed.Timeout += () => words(Search.Text);
        var tight = Tight;
        var sort = Ui.Select(look.Sorts, look.Sort, look.SetSort);
        sort.TooltipText = "Sort";
        sort.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        sort.CustomMinimumSize = new(tight ? 118 : 132, sort.CustomMinimumSize.Y);
        var names = CardUi.Chip("Names", look.Names, look.SetNames);
        var size = Ui.Choice([("S", "S"), ("M", "M"), ("L", "L")], look.Size, look.SetSize);
        if (more is not null && (folded || tight))
        {
            _open = Ui.Button("Filters");
            _open.ToggleMode = true;
            _open.SetPressedNoSignal(Opened.Contains(key));
            _open.Toggled += on => { if (on) Opened.Add(key); else Opened.Remove(key); Fold(); };
        }
        var low = App.It.Size.Y < 500 && _open is not null;
        if (low)
        {
            // A phone on its side: one row, and the rest behind Filters.
            var kinds = quick is null ? null : Sideways(quick).Do(s => s.SizeFlagsStretchRatio = 3);
            AddChild(Ui.Row(6, Search, kinds, _open));
            var second = Ui.Flow(6, sort, names, style, size);
            _hides.Add(second);
            AddChild(second);
        }
        else if (tight)
        {
            var first = Ui.Row(6, Search, sort, style);
            AddChild(first);
            var second = Ui.Flow(6, names, size);
            _hides.Add(second);
            var filters = quick is null ? null : Ui.Row(6, Sideways(quick), _open);
            if (filters is not null) AddChild(filters); else if (_open is not null) first.AddChild(_open);
            AddChild(second);
        }
        else
        {
            // A narrow list takes a second line for them.
            AddChild(Ui.Flow(6, Search, sort, names, style, size));
            if (quick is not null || _open is not null) AddChild(Ui.Row(6, quick, Ui.Space(), _open));
        }
        if (more is not null)
        {
            // Low screens: the filters scroll, so the cards keep some room.
            if (tight) { var most = App.It.Size.Y * .4f; var s = Ui.Scroll(more).Do(x => x.SizeFlagsVertical = SizeFlags.Fill); void Fit() => s.CustomMinimumSize = new(0, Math.Min(more.GetCombinedMinimumSize().Y, most)); more.MinimumSizeChanged += Fit; Fit(); AddChild(s); _hides.Add(s); }
            else { AddChild(more); if (folded) _hides.Add(more); }
        }
        Fold();
    }

    static ScrollContainer Sideways(Control row) => Ui.Scroll(row, true).Do(s => { s.VerticalScrollMode = ScrollContainer.ScrollMode.Disabled; s.HorizontalScrollMode = ScrollContainer.ScrollMode.ShowNever; s.SizeFlagsVertical = SizeFlags.ShrinkCenter; });

    void Fold() { var on = _open is null || _open.ButtonPressed; foreach (var c in _hides) c.Visible = on; }

    /// <summary>How many filters behind the button are set.</summary>
    public int Count { set { if (_open is not null) _open.Text = value > 0 ? $"Filters {value}" : "Filters"; } }
}

/// <summary>The picked card: its picture, which gives way to what stands below, and the game's own lines.</summary>
public partial class CardPane : Container
{
    readonly string _game = "";
    readonly CardArt _art = new("");
    readonly VBoxContainer _below = Ui.Col(8);
    readonly ScrollContainer _scroll = null!;
    string _key = "";
    /// <summary>The picture's height at most, as a share of the window's.</summary>
    public float Most = .46f;
    public Button ZoomButton { get; } = Ui.IconButton("zoom", "Zoom", null, Step.Small, "Ghost");

    public CardPane() { }
    public CardPane(string game)
    {
        _game = game;
        ClipContents = true;
        _art.StretchMode = TextureRect.StretchModeEnum.Scale;
        _art.Material = CardShape.Of(game).Cut;
        _art.MouseFilter = MouseFilterEnum.Pass;
        _art.MouseDefaultCursorShape = CursorShape.PointingHand;
        _art.GuiInput += e => { if (e is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } && _key != "") CardUi.Zoom(_game, _key); };
        ZoomButton.Pressed += () => { if (_key != "") CardUi.Zoom(_game, _key); };
        _scroll = Ui.Scroll(_below);
        AddChild(_art);
        AddChild(_scroll);
        _below.MinimumSizeChanged += QueueSort;
        ZoomButton.Visible = false;
    }

    /// <summary>`art`: the picture key, null when the card has none. `below` fills the rest from the top.</summary>
    public void Show(string? art, params Control?[] below)
    {
        var other = _key != (art ?? "");
        _key = art ?? "";
        ZoomButton.Visible = _art.Visible = _key != "";
        _art.Show(_key == "" ? "" : DeckArt.CardPath(_game, _key, "full"));
        // The small picture stands in until the large one is here.
        if (_art.Texture is null && _key != "") _art.Texture = Art.Had(DeckArt.CardPath(_game, _key, "small"));
        if (_art.Texture is null && _key != "") Missing(_key);
        _below.Clear();
        foreach (var c in below) if (c is not null) _below.AddChild(c);
        if (other) _scroll.ScrollVertical = 0;
        QueueSort();
    }

    /// <summary>The game's card back for a card whose picture the server doesn't have.</summary>
    async void Missing(string key)
    {
        if (await Art.Get(DeckArt.CardPath(_game, key, "full")) is not null) return;
        if (Games.For(_game).CardBack is not { } back) { if (IsInstanceValid(this) && _key == key) { ZoomButton.Visible = _art.Visible = false; QueueSort(); } return; }
        var t = await Art.Get($"/content/games/{_game}/{Session.Game(_game)["version"].Str}/{back}");
        if (IsInstanceValid(this) && _key == key && _art.Texture is null) _art.Texture = t;
    }

    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren || _scroll is null) return;
        const float gap = 12;
        var tall = CardShape.Of(_game).Tall;
        if (!_art.Visible) { FitChildInRect(_scroll, new(Vector2.Zero, Size)); return; }
        if (Size.Y < 420 && Size.X > 420)
        {
            var w = Math.Min(Size.Y / tall, Size.X * .45f);
            FitChildInRect(_art, new(0, 0, w, w * tall));
            FitChildInRect(_scroll, new(w + gap, 0, Size.X - w - gap, Size.Y));
            return;
        }
        var need = _below.GetCombinedMinimumSize().Y;
        var high = Math.Max(Math.Min(170, Size.Y * .5f), Math.Min(Size.Y - need - gap, Math.Min(Size.X * tall, App.It.Size.Y * Most)));
        var wide = high / tall;
        FitChildInRect(_art, new((Size.X - wide) / 2, 0, wide, high));
        FitChildInRect(_scroll, new(0, high + gap, Size.X, Math.Max(0, Size.Y - high - gap)));
    }
}

/// <summary>A picture over the whole window. A press anywhere or Escape closes it.</summary>
public partial class CardOver : ColorRect
{
    public static void Show(Control full)
    {
        var o = new CardOver { Color = new(.02f, .027f, .04f, .86f), MouseFilter = MouseFilterEnum.Stop }.Fill();
        Ui.Quiet(full);
        o.AddChild(full.Fill());
        App.It.AddChild(o);
    }
    public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton { Pressed: false }) QueueFree(); }
    public override void _UnhandledKeyInput(InputEvent e) { if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { QueueFree(); GetViewport().SetInputAsHandled(); } }
}

/// <summary>A field that offers what fits while the player types.</summary>
public partial class SuggestField : LineEdit
{
    readonly IReadOnlyList<(string Name, string Note)> _all = [];
    readonly Action<string> _change = _ => { };
    PanelContainer? _list;

    public SuggestField() { }
    public SuggestField(string placeholder, string text, IReadOnlyList<(string Name, string Note)> all, Action<string> change, float width = 150)
    {
        (PlaceholderText, Text, _all, _change) = (placeholder, text, all, change);
        TooltipText = placeholder;
        CustomMinimumSize = new(width, Ui.Input().Do(e => e.QueueFree()).CustomMinimumSize.Y);
        TextChanged += t => { _change(t); Offer(); };
        FocusExited += () => GetTree().CreateTimer(.15).Timeout += () => { if (IsInstanceValid(this) && !HasFocus()) Close(); };
        TextSubmitted += _ => { Close(); ReleaseFocus(); };
        TreeExiting += Close;
    }
    void Close() { if (IsInstanceValid(_list)) _list!.QueueFree(); _list = null; }

    void Offer()
    {
        Close();
        var word = Text.Trim();
        if (word == "") return;
        var fit = _all.Where(o => o.Name.Contains(word, StringComparison.OrdinalIgnoreCase) || o.Note.Equals(word, StringComparison.OrdinalIgnoreCase)).OrderBy(o => o.Name.StartsWith(word, StringComparison.OrdinalIgnoreCase) ? 0 : 1).Take(8).ToList();
        if (fit.Count == 0 || fit.Count == 1 && fit[0].Name.Equals(word, StringComparison.OrdinalIgnoreCase)) return;
        var col = Ui.Col(0);
        foreach (var (name, note) in fit)
        {
            var b = Ui.Item(Ui.Row(8, Ui.Text(name, null, 13, 600, true), note == "" ? null : Ui.Muted(note, 12)), () => { Text = name; _change(name); Close(); ReleaseFocus(); }, false, App.Touch ? 40 : 32);
            b.FocusMode = FocusModeEnum.None;
            col.AddChild(b);
        }
        var r = GetGlobalRect();
        r.Position -= App.It.GlobalPosition;
        var room = App.Clear.Grow(-8);
        // Over the keyboard, wherever the page stands.
        var foot = Math.Min(room.End.Y, App.It.Size.Y - App.Keyboard + App.Lift);
        _list = new PanelContainer { ThemeTypeVariation = "Float", CustomMinimumSize = new(Math.Max(r.Size.X, 260), 0) }.With(col);
        App.It.AddChild(_list);
        var h = _list.GetCombinedMinimumSize().Y;
        _list.Position = new(Math.Clamp(r.Position.X, room.Position.X, Math.Max(room.Position.X, room.End.X - _list.CustomMinimumSize.X)), r.End.Y + 2 + h > foot && r.Position.Y - h - 2 > App.Safe.T + App.Lift ? r.Position.Y - h - 2 : r.End.Y + 2);
    }
}
