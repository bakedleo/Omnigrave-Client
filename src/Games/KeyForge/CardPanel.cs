using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Games.KeyForge;

/// <summary>The parts of the game's screens that show a card: its picture in a list and everything about the picked one.</summary>
static class CardParts
{
    /// <summary>Shows the picked card. `only` lists the cards that share a house, a trait or a set; without it they are only words.</summary>
    public static void Show(CardPane pane, Card card, string set = "", Action<Filters>? only = null)
    {
        List<Control> col = [Ui.Lines(card.Name, null, 15, 700), Ui.Muted((card.Gigantic ? "Gigantic " : "") + card.Type)];
        if (card.Houses.Count > 0) col.Add(Ui.Flow(4, [.. card.Houses.Select(h => Tag(Names.House(h), only is null ? null : () => only(new() { Houses = [h] }), h))]));
        if (card.Creature || card.Aember > 0) col.Add(Ui.Flow(4, card.Creature ? Stat("POWER", card.Power) : null, card.Creature ? Stat("ARMOR", card.Armor) : null, card.Aember > 0 ? Stat("ÆMBER", card.Aember) : null));
        if (card.Traits.Count > 0) col.Add(Ui.Flow(4, [.. card.Traits.Select(t => Tag(t, only is null ? null : () => only(new() { Trait = t })))]));
        if (card.Text != "") col.Add(Symbols.Text(card.Text));
        if (card.Flavor != "") col.Add(Symbols.Text(card.Flavor, 13, Look.Muted, true));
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
            col.Add(frame.With(sets));
        }
        pane.Show(card.Image == "" ? null : card.Image, [.. col]);
    }

    /// <summary>A card without a picture: its houses, name and type.</summary>
    public static void Plain(Card card, Control on, Vector2 size)
    {
        var box = LookTheme.Flat(Look.Pn2, Look.Line2);
        box.SetCornerRadiusAll((int)(CardShape.Of(Catalog.Game).Round * size.X)); box.AntiAliasing = true;
        on.DrawStyleBox(box, new(Vector2.Zero, size));
        var (font, small) = (Look.Sans(700), Look.Sans());
        var pt = size.X < 60 ? 9 : size.X < 110 ? 11 : 13;
        var w = size.X - 12;
        while (pt > 7 && card.Name.Split(' ').Max(x => font.GetStringSize(x, HorizontalAlignment.Left, -1, pt).X) > w) pt--;
        var high = font.GetMultilineStringSize(card.Name, HorizontalAlignment.Center, w, pt).Y;
        var icon = size.X < 60 ? 14 : 20;
        var y = (size.Y - icon - high - pt - 14) / 2;
        var houses = card.Houses.Take(3).Select(h => Symbols.Get(h, icon)).OfType<Texture2D>().ToList();
        for (var i = 0; i < houses.Count; i++) on.DrawTextureRect(houses[i], new((size.X - houses.Count * (icon + 2) + 2) / 2 + i * (icon + 2), y, icon, icon), false);
        on.DrawMultilineString(font, new(6, y + icon + 6 + font.GetAscent(pt)), card.Name, HorizontalAlignment.Center, w, pt, -1, Look.Text);
        on.DrawString(small, new(6, y + icon + 12 + high + small.GetAscent(pt)), card.Type, HorizontalAlignment.Center, w, pt - 1, Look.Muted);
    }

    /// <summary>The icons an enhancement added, at the lower left of the picture.</summary>
    public static void Icons(IReadOnlyList<string> icons, Control on, Vector2 size)
    {
        if (icons.Count == 0) return;
        const int one = 16;
        var box = new Rect2(4, size.Y - one - 8, icons.Count * (one + 2) + 6, one + 4);
        on.DrawRect(box, Look.Bg1.A(.93f));
        for (var i = 0; i < icons.Count; i++) if (Symbols.Get(icons[i], one) is { } t) on.DrawTextureRect(t, new(box.Position + new Vector2(4 + i * (one + 2), 2), new(one, one)), false);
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
