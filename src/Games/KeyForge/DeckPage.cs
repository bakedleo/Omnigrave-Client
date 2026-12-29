using Godot;

namespace Omnigrave.Games.KeyForge;

/// <summary>A deck as it was imported: its houses and cards, with the icons added to them. Decks of this game are fixed, so nothing here edits.</summary>
partial class DeckPage : Control
{
    readonly string _id = "";
    readonly Action _back = () => { };
    Control _card = null!;
    CardButton? _on;
    bool Beside => !App.Touch || Size.X >= 1100;

    public DeckPage() { }
    public DeckPage(string id, Action back) { (_id, _back) = (id, back); }

    public override void _Ready() { this.Fill(); App.Try(Load); }

    async Task Load()
    {
        AddChild(Ui.Pad(Ui.Muted("Loading deck"), 16, 16));
        Catalog cards;
        J deck;
        try
        {
            await Symbols.Load();
            cards = await Catalog.Load();
            deck = (await Api.Get("/decks"))["decks"].FirstOrDefault(d => d["id"].Str == _id && !d["deleted"].Bool);
        }
        catch (ApiError e) { if (IsInstanceValid(this)) this.Clear().AddChild(Ui.Pad(Ui.Text(e.Message, Look.Red2), 16, 16)); return; }
        if (!IsInstanceValid(this)) return;
        this.Clear();
        var back = Ui.Button("Decks", _back, "prev", size: Step.Small);
        if (deck.None) { AddChild(Ui.Pad(Ui.Col(Ui.Text("That deck is not here any more.", Look.Red2), back.Do(b => b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin)), 16, 16)); return; }

        Card? first = null;
        var list = Ui.Col(8);
        Control Face(Card card, List<string> icons)
        {
            var b = new CardButton(card.Image, "small", card.Name, icons);
            b.Pressed += () => Pick(card, b);
            if (first is null) { first = card; _on = b; b.On = Beside; }
            return Ui.Col(3, b, Ui.Lines(card.Name, null, 11).Do(l => { l.HorizontalAlignment = HorizontalAlignment.Center; l.AddThemeConstantOverride("line_spacing", 0); })).Do(c => c.SizeFlagsVertical = SizeFlags.ShrinkBegin);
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
        _card = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
        var side = Ui.Panel("Card", _card).Do(p => p.SizeFlagsStretchRatio = 1);
        AddChild(Ui.Pad(Ui.Row(8, whole, side), App.Phone ? 8 : 24, 6, App.Phone ? 8 : 24, App.Phone ? 8 : 24).Fill());
        void Fit() => side.Visible = Beside;
        Resized += Fit;
        Fit();
        if (first is not null) _card.AddChild(CardParts.Panel(first).Fill());
    }

    void Pick(Card card, CardButton b)
    {
        if (_on is not null) _on.On = false;
        (_on = b).On = true;
        _card.Clear().AddChild(CardParts.Panel(card).Fill());
        // Where the card doesn't stand beside the deck it opens over it.
        if (!Beside) App.Dialog("Card", CardParts.Panel(card).High(Math.Min(App.It.Size.Y - 90, 720)), 420);
    }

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
