using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Games.KeyForge;

/// <summary>What KeyForge brings to Decks and Cards. Its decks are printed as they are: they are imported and looked at, never built.</summary>
public sealed class KeyForgeGame() : CardGame(Catalog.Game)
{
    public override ILibraryPart Library() => new LibraryPart();
    public override Control DeckPage(string deck, Action back) => new DeckPage(deck, back);
    public override bool DrawsDecks => true;
    public override Task<Texture2D?> DeckPicture(J deck) => Backs.Get(deck["name"].Str, Decklist.HousesOf(deck));
    public override string DeckLine(J deck) => deck["line"].Str is { Length: > 0 } line ? Names.DeckLine(line) : string.Join(" · ", Decklist.HousesOf(deck).Select(Names.House));
    public override string CardLine(J card) => card["type"].Str;
    public override Control CardWords(string text) => Symbols.Text(text).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center);
    public override Action Import(Action done) => () => ImportDialog.Open(done);
}

/// <summary>The card browser: the player's search, kept while the app moves between screens.</summary>
sealed class LibraryPart : ILibraryPart
{
    Catalog _all = null!;
    SearchIndex<Card> _index = null!;
    CardLook _look = null!;
    Filters _by = new();
    List<Card> _found = [];
    Card? _picked;

    public async Task Load()
    {
        await Symbols.Load();
        _all = await Catalog.Load();
        _index = await Task.Run(() => new SearchIndex<Card>(_all.Cards, c => (Filters.NameOf(c), Filters.TextOf(c))));
        _look = new(Catalog.Game, [.. Filters.Sorts.Select(s => (s.Id.ToString().ToLowerInvariant(), s.Name))]);
    }

    public void Fill(CardLibrary frame)
    {
        CardFilters top = null!;
        if (App.Touch) frame.Pane.Most = .52f;
        frame.Use(_look, () => List(true));
        frame.SetTools(KeyForge.DeckPage.Credit("Card data from Decks of KeyForge"));
        frame.Grid.Pick += i => { _picked = _found[i]; frame.Grid.Again(); Card(); frame.OpenCard(); };
        Controls();
        List(true);

        void Controls()
        {
            top = new CardFilters(_look, "Name, Text or Trait", _by.Words, w => { _by = _by with { Words = w }; List(); }, more: More(), key: "keyforge.cards");
            frame.SetFilters(top);
            top.Count = _by.Count;
        }

        // Filters that were set from elsewhere have to show in their controls.
        void Set(Filters by) { _by = by; Controls(); List(); }

        void List(bool stay = false)
        {
            top.Count = _by.Count;
            _found = _by.Pick(_index.Find(_by.Words), Enum.Parse<Sort>(_look.Sort, true));
            if (_picked is null && _found.Count > 0) { _picked = _found[0]; }
            frame.Tally = $"{_found.Count} of {_all.Cards.Count}";
            frame.Grid.Show(_found.Count, (i, t) =>
            {
                var c = _found[i];
                (t.Image, t.Title, t.Picked) = (c.Image, c.Name, frame.Aside && c == _picked);
                t.Blank = (on, size) => CardParts.Plain(c, on, size);
            }, _look, stay);
            Card();
        }

        void Card() { if (_found.Count == 0) frame.Pane.Show(null); else if (_picked is not null) CardParts.Show(frame.Pane, _picked, _by.Set, only => { frame.CloseCard(); Set(only); }); }

        Control More()
        {
            Button clear = null!;
            void Now(Filters by) { _by = by; clear.Visible = by.Count > 0; List(); }
            var houses = Ui.Flow(4);
            foreach (var h in Names.Houses) houses.AddChild(CardUi.Chip(h.Name, _by.Houses.Contains(h.Id), on => Now(_by with { Houses = on ? [.. _by.Houses, h.Id] : [.. _by.Houses.Where(x => x != h.Id)] }), Symbols.Get(h.Id, 16)));
            OptionButton Pick(string all, IEnumerable<(string, string)> of, string now, Func<string, Filters> with, float wide) => Ui.Select([("", all), .. of], now, v => Now(with(v))).Wide(wide).Do(o => { o.TooltipText = all[4..]; o.ClipText = true; o.FitToLongestItem = false; });
            static IEnumerable<(string, string)> Same(IEnumerable<string> of) => of.Select(x => (x, x));
            LineEdit Number(string hint, string name, int? now, Func<int?, Filters> with) => Ui.Input(hint, now?.ToString() ?? "", v => Now(with(int.TryParse(v, out var n) && n >= 0 ? n : null))).Wide(58).Do(e => { e.AccessibilityName = name; e.MaxLength = 2; e.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number; e.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin; });
            clear = Ui.Button("Clear", () => Set(new() { Words = _by.Words }), "x", kind: "Ghost").Do(b => b.Visible = _by.Count > 0);
            var aember = Ui.Row(0);
            // A second press on the chosen one takes it back, which a choice can't.
            foreach (var a in Filters.Aembers) aember.AddChild(CardUi.Chip(a, _by.Aember == a, on => { Now(_by with { Aember = on ? a : _by.Aember == a ? "" : _by.Aember }); foreach (var b in aember.GetChildren().OfType<Button>()) b.SetPressedNoSignal(b.Text == _by.Aember); }).Do(b => b.AccessibilityName = "Æmber " + a));
            return Ui.Col(8, houses, Ui.Flow(8,
                Pick("All Types", Same(Names.Types), _by.Type, v => _by with { Type = v }, 128),
                Pick("All Sets", Names.Sets.Select(s => (s.Id, s.Name)), _by.Set, v => _by with { Set = v }, 160),
                Pick("All Rarities", Same(Names.Rarities), _by.Rarity, v => _by with { Rarity = v }, 122),
                Pick("All Traits", Same(_all.Traits), _by.Trait, v => _by with { Trait = v }, 128),
                Ui.Row(6, Ui.Caps("Power").Middle(), Number("Min", "Lowest Power", _by.MinPower, v => _by with { MinPower = v }), Number("Max", "Highest Power", _by.MaxPower, v => _by with { MaxPower = v })),
                Ui.Row(6, Ui.Caps("Æmber").Middle(), aember),
                clear));
        }
    }
}
