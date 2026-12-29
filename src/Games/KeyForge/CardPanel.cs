using Godot;

namespace Omnigrave.Games.KeyForge;

/// <summary>The parts of the game's screens that show a card: its picture in a list and everything about the picked one.</summary>
static class CardParts
{
    /// <summary>The picked card. `only` lists the cards that share a house, a trait or a set; without it they are only words.</summary>
    public static Control Panel(Card card, string set = "", Action<Filters>? only = null)
    {
        var col = Ui.Col(8);
        if (card.Image != "") col.AddChild(Picture(card));
        col.AddChild(Ui.Lines(card.Name, null, 15, 700));
        col.AddChild(Ui.Muted((card.Gigantic ? "Gigantic " : "") + card.Type));
        if (card.Houses.Count > 0) col.AddChild(Ui.Flow(4, [.. card.Houses.Select(h => Tag(Names.House(h), only is null ? null : () => only(new() { Houses = [h] }), h))]));
        if (card.Creature || card.Aember > 0) col.AddChild(Ui.Flow(4, card.Creature ? Stat("POWER", card.Power) : null, card.Creature ? Stat("ARMOR", card.Armor) : null, card.Aember > 0 ? Stat("ÆMBER", card.Aember) : null));
        if (card.Traits.Count > 0) col.AddChild(Ui.Flow(4, [.. card.Traits.Select(t => Tag(t, only is null ? null : () => only(new() { Trait = t })))]));
        if (card.Text != "") col.AddChild(Symbols.Text(card.Text));
        if (card.Flavor != "") col.AddChild(Symbols.Text(card.Flavor, 13, Look.Muted, true));
        var sets = Ui.Col(0);
        foreach (var p in card.Printings.Order(Comparer<Printing>.Create(Filters.NewestFirst)))
        {
            if (sets.GetChildCount() > 0) sets.AddChild(Ui.Line());
            var row = Ui.Row(8, Ui.Text(Names.Set(p.Set), null, 12, 600, true), Ui.Text(p.Number, null, 12, 600), Ui.Text(p.Rarity, Look.Muted, 12, 600).Wide(74).Do(l => l.HorizontalAlignment = HorizontalAlignment.Right));
            sets.AddChild(only is null ? Ui.Pad(row, 8, 0).High(28) : Ui.Item(row, () => only(new() { Set = p.Set }), p.Set == set, App.Touch ? 36 : 28));
        }
        if (sets.GetChildCount() > 0)
        {
            var frame = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            frame.AddThemeStyleboxOverride("panel", LookTheme.Flat(Colors.Transparent, Look.Line, 1, 1));
            col.AddChild(frame.With(sets));
        }
        return Ui.Scroll(Ui.Pad(col, 12, 12));
    }

    static Control Picture(Card card)
    {
        var b = new CardButton(card.Image, "full") { TooltipText = "Zoom", AccessibilityName = "Zoom " + card.Name, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, Most = 420 };
        b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        b.Pressed += () => Zoom(card);
        return b;
    }

    /// <summary>The picture as large as the window lets it. A press closes it.</summary>
    public static void Zoom(Card card)
    {
        var room = App.It.Size - new Vector2(32, 48);
        var h = Math.Min(room.Y, room.X * CardArt.Tall);
        Action close = () => { };
        var b = new CardButton(card.Image, "full") { CustomMinimumSize = new(h / CardArt.Tall, h), AccessibilityName = "Close" };
        b.Pressed += () => close();
        close = App.Dialog(null, b, h / CardArt.Tall);
    }

    static Control Tag(string name, Action? press, string? house = null)
    {
        var inside = Ui.Row(5, house is null ? null : Symbols.Icon(house, 16), Ui.Text(name, Look.Muted, 12, 600));
        if (press is null)
        {
            var p = Ui.Chip("");
            p.Clear();
            return p.With(inside);
        }
        var b = new Button { CustomMinimumSize = new(0, App.Touch ? 32 : 24), MouseDefaultCursorShape = Control.CursorShape.PointingHand, ThemeTypeVariation = "Chip" };
        foreach (var (state, edge, fill) in new[] { ("normal", Look.Line, Look.Bg2), ("hover", Look.Edge, Look.Pn2), ("pressed", Look.Gold, Look.Wash) }) b.AddThemeStyleboxOverride(state, LookTheme.Flat(fill, edge, 8, 1));
        b.Pressed += press;
        var pad = Ui.Pad(inside, 8, 0).Fill();
        Ui.Quiet(pad);
        b.AddChild(pad);
        void Fit() => b.CustomMinimumSize = new(pad.GetCombinedMinimumSize().X, b.CustomMinimumSize.Y);
        pad.MinimumSizeChanged += Fit;
        Fit();
        return b;
    }

    static Control Stat(string name, int value)
    {
        var p = Ui.Chip("");
        p.Clear();
        return p.With(Ui.Row(5, Ui.Caps(name), Ui.Text(value.ToString(), null, 12, 700)));
    }
}

/// <summary>A card's picture that can be pressed. As high as its width asks; `On` frames it. Without a picture it shows the name.</summary>
partial class CardButton : BaseButton
{
    readonly CardArt? _art;
    readonly Label? _name;
    bool _on;
    /// <summary>Its width stays below this, in the middle of its room. 0 takes all.</summary>
    public float Most;
    public bool On { get => _on; set { _on = value; QueueRedraw(); } }

    public CardButton() { }
    public CardButton(string key, string size, string name = "", IReadOnlyList<string>? icons = null)
    {
        MouseDefaultCursorShape = CursorShape.PointingHand;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Pass;
        TooltipText = AccessibilityName = name;
        if (key != "") AddChild(_art = Ui.Card(Catalog.Game, key, size));
        else AddChild(_name = Ui.Lines(name, null, 12, 700).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center));
        if (icons is { Count: > 0 })
        {
            var box = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            box.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Bg1.A(.93f), Colors.Transparent, 4, 2));
            box.AddChild(Ui.Row(2, [.. icons.Select(i => Symbols.Icon(i, 16, true))]));
            AddChild(box);
            box.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
            box.GrowVertical = GrowDirection.Begin;
            box.Position = new(4, -4);
            box.OffsetLeft = 4; box.OffsetBottom = -4;
        }
        Resized += Fit;
        MouseEntered += QueueRedraw;
        MouseExited += QueueRedraw;
    }

    void Fit()
    {
        var w = Most > 0 ? Math.Min(Most, Size.X) : Size.X;
        if (CustomMinimumSize.X == 0) CustomMinimumSize = new(0, MathF.Round(w * CardArt.Tall));
        var r = new Rect2((Size.X - w) / 2, 0, w, Size.Y);
        foreach (var c in new Control?[] { _art, _name }) if (c is not null) { c.Position = r.Position; c.Size = r.Size; }
    }

    public override void _Draw()
    {
        if (_art is null) { DrawRect(new(Vector2.Zero, Size), Look.Pn2); DrawRect(new(Vector2.Zero, Size), Look.Line2, false, 1); }
        if (_on) DrawRect(new Rect2(Vector2.Zero, Size).Grow(2), Look.Gold, false, 2);
        else if (HasFocus()) DrawRect(new Rect2(Vector2.Zero, Size).Grow(2), Look.Gold2, false, 1);
    }
}

/// <summary>Lays its children out in columns of one width, as many as fit.</summary>
partial class Tiles : Container
{
    readonly float _least;
    readonly int _wide;
    readonly float _from;
    const float Gap = 8;
    float _high;
    public Tiles() { }
    /// <summary>Columns at least `least` wide; from `from` on exactly `wide` of them.</summary>
    public Tiles(float least, int wide = 0, float from = float.MaxValue) { (_least, _wide, _from) = (least, wide, from); SizeFlagsHorizontal = SizeFlags.ExpandFill; MouseFilter = MouseFilterEnum.Pass; }

    public override Vector2 _GetMinimumSize() => new(_least, _high);
    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren || _least <= 0) return;
        var columns = Size.X >= _from ? _wide : Math.Max(1, (int)((Size.X + Gap) / (_least + Gap)));
        var w = (Size.X - Gap * (columns - 1)) / columns;
        float y = 0, tall = 0;
        var i = 0;
        foreach (var c in GetChildren().OfType<Control>().Where(c => c.Visible))
        {
            if (i > 0 && i % columns == 0) { y += tall + Gap; tall = 0; }
            // A width first: a picture's height and the lines of a name follow from it.
            FitChildInRect(c, new(i % columns * (w + Gap), y, w, c.Size.Y));
            tall = Math.Max(tall, c.GetCombinedMinimumSize().Y);
            i++;
        }
        y += tall;
        if (Math.Abs(y - _high) > .5f) { _high = y; UpdateMinimumSize(); }
    }
}
