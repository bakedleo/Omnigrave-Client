using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Games.KeyForge;

/// <summary>A deck as it was imported: its houses and cards, with the icons added to them. Decks of this game are fixed, so nothing here edits.</summary>
partial class DeckPage : Control
{
    readonly string _id = "";
    readonly Action _back = () => { };
    readonly CardPane _pane = new(Catalog.Game) { Most = App.Touch ? .52f : .46f };
    // Where the card doesn't stand beside the deck it opens over it.
    readonly bool _wide = !App.Phone && App.It.Size.X >= (App.Touch ? 1100 : 720);
    CardLarge? _large;
    CardTile? _on;

    public DeckPage() { }
    public DeckPage(string id, Action back) { (_id, _back) = (id, back); }

    public override void _Ready() { this.Fill(); App.Try(Load); }

    async Task Load()
    {
        Catalog cards;
        J deck;
        try
        {
            await Task.WhenAll(Symbols.Load(), DeckBook.Load(), CardShape.Load(Catalog.Game));
            cards = await Catalog.Load();
            deck = DeckBook.Get(_id);
        }
        catch (ApiError e) { if (IsInstanceValid(this)) this.Clear().AddChild(CardLoad.Panel("Deck", e.Message, () => App.Try(Load))); return; }
        if (!IsInstanceValid(this)) return;
        this.Clear();
        var back = Ui.Button("Decks", _back, "prev", size: Step.Small);
        if (deck.None) { App.Say("This deck is gone", true); _back(); return; }

        Card? first = null;
        var list = Ui.Col(8);
        Control Face(Card card, List<string> icons)
        {
            var t = new CardTile(Catalog.Game) { Image = card.Image, Title = card.Name, Marks = (on, size) => CardParts.Icons(icons, on, size), Blank = (on, size) => CardParts.Plain(card, on, size) };
            t.Resized += () => t.CustomMinimumSize = new(0, MathF.Round(t.Size.X * CardShape.Of(Catalog.Game).Tall));
            t.Pick += _ => Pick(card, t);
            t.Redraw();
            if (first is null) { first = card; if (_wide) Mark(t); }
            return Ui.Col(3, t, Ui.Lines(card.Name, null, 11).Do(l => { l.HorizontalAlignment = HorizontalAlignment.Center; l.AddThemeConstantOverride("line_spacing", 0); })).Do(c => c.SizeFlagsVertical = SizeFlags.ShrinkBegin);
        }
        void Head(string name, int count, string? house, string note = "")
        {
            if (list.GetChildCount() > 0) list.AddChild(new Control { CustomMinimumSize = new(0, 2), MouseFilter = MouseFilterEnum.Ignore });
            list.AddChild(Ui.Row(8, house is null ? null : Symbols.Icon(house, 21), Ui.Text(name, null, 14, 600), count > 1 ? Ui.Muted(count.ToString(), 14) : null, note == "" ? null : Ui.Muted(note, 14), Ui.Line().Do(l => { l.SizeFlagsHorizontal = SizeFlags.ExpandFill; l.SizeFlagsVertical = SizeFlags.ShrinkCenter; })));
        }
        foreach (var (house, own) in Decklist.ByHouse(deck["zones"]["main"], cards))
        {
            Head(Names.House(house), own.Count, house);
            list.AddChild(new Tiles(App.Upright ? 74 : 88, 12, 860).With([.. own.Select(c => Face(c.Card, c.Icons))]));
        }
        foreach (var also in Decklist.Extras(deck["zones"], cards))
        {
            Head(also.Name, also.Cards.Count, null, also.Unpaired ? "Pairs not known" : "");
            if (also.Pairs.Count == 0) { list.AddChild(new Tiles(App.Upright ? 74 : 88, 12, 860).With([.. also.Cards.Select(c => Face(c, []))])); continue; }
            var pairs = Ui.Flow(16);
            foreach (var pair in also.Pairs)
            {
                var frame = new PanelContainer { MouseFilter = MouseFilterEnum.Pass };
                frame.AddThemeStyleboxOverride("panel", LookTheme.Flat(Colors.Transparent, Look.Line2, 8, 8));
                pairs.AddChild(frame.With(Ui.Row(8, [.. pair.Select(c => Face(c, []).Wide(App.Upright ? 90 : 110))])));
            }
            list.AddChild(pairs);
        }

        var bar = new PanelContainer { CustomMinimumSize = new(0, 46) };
        bar.AddThemeStyleboxOverride("panel", LookTheme.Pad(new RuleBox(), 12));
        // A deck's name is a player's or a machine's: never in the display font.
        bar.AddChild(Ui.Row(8, back, Ui.Text(deck["name"].Str, null, 13, 700, true), App.Upright ? null : Credit("Deck data from Decks of KeyForge")));
        var whole = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 3 };
        whole.AddChild(Ui.Col(0, bar, Ui.Scroll(Ui.Pad(Ui.Col(8, list, App.Upright ? Credit("Deck data from Decks of KeyForge") : null), 12, 10, 12, 12))));
        var side = Ui.Panel("Card", Ui.Pad(_pane.Grow(true), 14, 4, 14, 14), _pane.ZoomButton, _wide ? null : Ui.IconButton("x", "Close", () => _large!.Close(), Step.Small, "Ghost"));
        if (!_wide) { _large = new CardLarge(side); App.It.AddChild(_large); App.It.MoveChild(_large, App.It.Shell.GetIndex() + 1); }
        var (x, y, below) = CardFrame.Margins(_wide);
        AddChild(Ui.Pad(new CardPanels("keyforge.layout.fixed", ("deck", whole, 3), ("card", _wide ? side : null, 1)), x, y, x, below).Fill());
        if (first is not null) CardParts.Show(_pane, first);
    }
    public override void _ExitTree() => _large?.QueueFree();

    void Mark(CardTile t)
    {
        if (_on is not null) { _on.Picked = false; _on.Redraw(); }
        (_on = t).Picked = true;
        t.Redraw();
    }

    void Pick(Card card, CardTile t) { Mark(t); CardParts.Show(_pane, card); _large?.Open(); }

    /// <summary>Who the data comes from, as their terms ask.</summary>
    public static Control Credit(string text, string to = "https://decksofkeyforge.com")
    {
        var b = new LinkButton { Text = text, Underline = LinkButton.UnderlineMode.OnHover, SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ShrinkBegin, FocusMode = FocusModeEnum.All, MouseDefaultCursorShape = CursorShape.PointingHand };
        b.AddThemeFontOverride("font", Look.Sans());
        b.AddThemeFontSizeOverride("font_size", 12);
        b.AddThemeColorOverride("font_color", Look.Dim);
        b.AddThemeColorOverride("font_hover_color", Look.Gold2);
        b.Pressed += () => OS.ShellOpen(to);
        return b;
    }
}
