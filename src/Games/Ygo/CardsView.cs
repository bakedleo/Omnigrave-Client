using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Games.Ygo;

/// <summary>The filters, tiles and card panel that the card library and the deck builder of Yu-Gi-Oh! share.</summary>
static class View
{
    /// <summary>Narrowest a card gets in each size.</summary>
    public static readonly (float S, float M, float L) Widths = (78, 120, 190);

    /// <summary>`changed` runs with every filter; `again` when the bar itself has to change.</summary>
    public static CardFilters Bar(CardLook look, Catalog all, Filters f, Format? list, bool formats, (string, string)[] more, Action changed, Action again)
    {
        var kinds = ((string, string)[])[("", "All"), ("monster", "Monster"), ("spell", "Spell"), ("trap", "Trap"), ("extra", "Extra"), .. more];
        if (!kinds.Any(k => k.Item1 == f.Kind)) f.Kind = "";
        CardFilters bar = null!;
        void Went() { bar.Count = f.Count; changed(); }
        Control Pick(string name, IEnumerable<string> options, string value, Action<string> set, float wide = 128) => Drop(name, options.Select(o => (o, o)), value, v => { set(v); Went(); }, wide);
        var rows = Ui.Flow(8);
        if (formats) rows.AddChild(Drop("Format", all.Formats.Where(x => !x.Any).Select(x => (x.Id, x.Name)), f.Format, v => { f.Format = v; again(); }, 128));
        if (list?.Limits is not null) rows.AddChild(Drop("Ban Status", [("0", "Forbidden"), ("1", "Limited"), ("2", "Semi-Limited"), ("3", "Unlimited")], f.Limit?.ToString() ?? "", v => { f.Limit = v == "" ? null : int.Parse(v); Went(); }, 128));
        rows.With(Pick("Attribute", Catalog.Attributes, f.Attribute, v => f.Attribute = v), Pick("Type", all.Races, f.Race, v => f.Race = v),
            Ui.Row(4, CardUi.Number("Lv Min", f.MinLevel, v => { f.MinLevel = v; Went(); }), CardUi.Number("Lv Max", f.MaxLevel, v => { f.MaxLevel = v; Went(); })),
            new SuggestField("Archetype", f.Archetype, [.. all.Archetypes.Select(a => (a, ""))], v => { f.Archetype = v; Went(); }));
        if (all.Prints is { } p)
        {
            static int? Year(int? v) => v is >= 1000 ? v : null;
            rows.With(new SuggestField("Set", f.Set, p.Sets, v => { f.Set = v; Went(); }), Pick("Rarity", p.Rarities, f.Rarity, v => f.Rarity = v, 140),
                Ui.Row(4, CardUi.Number("Year Min", f.MinYear, v => { f.MinYear = Year(v); Went(); }, 84, 4), CardUi.Number("Year Max", f.MaxYear, v => { f.MaxYear = Year(v); Went(); }, 84, 4)));
        }
        rows.AddChild(Ui.Row(8, CardUi.Chip("Scripted", f.Scripted, on => { f.Scripted = on; Went(); }), Ui.Space(), Ui.Button("Clear", () => { f.Clear(); again(); }, size: Step.Small, kind: "Ghost")).Do(r => r.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill));
        bar = new CardFilters(look, "Name or Text", f.Words, w => { f.Words = w; changed(); }, Ui.Row(Ui.Choice(kinds, f.Kind, k => { f.Kind = k; changed(); })),
            CardUi.Chip("Anime", Anime.On, on => { Anime.On = on; Callable.From(() => (Route.Now as Screen)?.Build()).CallDeferred(); }), rows, true, "ygo") { Count = f.Count };
        return bar;
    }

    /// <summary>A list whose first line, its name, picks nothing.</summary>
    static OptionButton Drop(string name, IEnumerable<(string, string)> options, string value, Action<string> pick, float wide)
    {
        var s = Ui.Select([("", name), .. options], value, pick).Wide(wide);
        s.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        s.TooltipText = name;
        return s;
    }

    /// <summary>The mark of the format's ban list in the upper left corner: a barred ring, 1 or 2.</summary>
    public static void Limit(Control on, Vector2 size, int copies)
    {
        var w = Math.Clamp(size.X * .24f, 15, 24);
        var at = new Vector2(3 + w / 2, 3 + w / 2);
        var red = new Color("d8342c");
        on.DrawCircle(at, w * .43f, new Color("15110d"), true, -1, true);
        on.DrawCircle(at, w * .41f, red, false, w * .13f, true);
        if (copies == 0) { var d = new Vector2(w, w) * .28f; on.DrawLine(at - d, at + d, red, w * .14f, true); return; }
        var font = Look.Sans(700);
        var px = (int)(w * .62f);
        on.DrawString(font, new(at.X - w / 2, at.Y + px * .36f), copies.ToString(), HorizontalAlignment.Center, w, px, new Color("ffd84a"));
    }

    /// <summary>The mark for a card in a format, or null when it has all its copies.</summary>
    public static Action<Control, Vector2>? Mark(Catalog all, Format? f, Card c) => f is not null && all.LimitOf(f, c) is var n && n < f.Copies ? (on, size) => Limit(on, size, n) : null;

    public static void Tile(CardTile t, Catalog all, Format? f, Card c)
    {
        (t.Image, t.Title, t.Scripted, t.CountRight) = (c.Image, c.Name, c.Scripted, true);
        t.Marks = Mark(all, f, c);
    }

    /// <summary>The card panel. `extra` stands between the card's line and its text.</summary>
    public static void Show(CardPane pane, Catalog all, Card? c, string format, Action<Card> art, Control? extra = null)
    {
        if (c is null) { pane.Show(null); return; }
        var arts = all.Artworks(c);
        Control? row = null;
        if (arts.Length > 1)
        {
            row = Ui.Flow(4);
            foreach (var a in arts)
            {
                var on = a.Id == c.Id;
                var b = new Button { CustomMinimumSize = new(52, 76), ThemeTypeVariation = "Bare", MouseDefaultCursorShape = Control.CursorShape.PointingHand, AccessibilityName = "Artwork" };
                foreach (var state in new[] { "normal", "hover", "pressed", "disabled" }) b.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
                b.AddChild(CardUi.Picture(Catalog.Game, a.Image).Fill());
                if (on) b.Draw += () => b.DrawRect(new Rect2(Vector2.Zero, b.Size).Grow(1.5f), Look.Gold, false, 2);
                b.Pressed += () => { if (!on) art(a); };
                row.AddChild(b);
            }
        }
        pane.Show(c.Image == "" ? null : c.Image, Ui.Lines(c.Name, null, 15, 700), Ui.Lines(c.Line, Look.Muted, 12), c.Stats == "" ? null : Ui.Text(c.Stats, null, 13, 700), row, extra, Ui.Lines(all.TextOf(c, format), null, 13));
    }
}

/// <summary>The card library.</summary>
sealed class Library : ILibraryPart
{
    Catalog _all = null!;
    readonly Filters _f = new();
    readonly CardLook _look = new(Catalog.Game, Find.Sorts, false);
    List<Card> _found = [];
    Card? _picked;
    CardLibrary? _frame;

    public async Task Load() { _all = await Catalog.Load(); if (_picked is { } p) _picked = _all.Get(p.Id); }

    public void Fill(CardLibrary frame)
    {
        _frame = frame;
        frame.Use(_look, Search);
        frame.Grid.Widths = View.Widths;
        frame.Grid.Pick += i => { _picked = _found[i]; frame.Grid.Again(); Card(); frame.OpenCard(); };
        Bar();
    }

    /// <summary>Without a format every card shows, with the marks of the Advanced list.</summary>
    Format? List => _all.FormatOf(_f.Format == "" ? "advanced" : _f.Format);

    void Bar()
    {
        _frame!.SetFilters(View.Bar(_look, _all, _f, List, true, [("skill", "Skill"), ("rush", "Rush")], Search, Bar));
        Search();
    }

    void Search()
    {
        _found = Find.Cards(_all, _f, _look.Sort, _all.FormatOf(_f.Format), List);
        _frame!.Tally = $"{_found.Count} of {_all.Names.Length}";
        var list = List;
        _frame.Grid.Show(_found.Count, (i, t) => { var c = _found[i]; View.Tile(t, _all, list, c); t.Picked = Shown?.Name == c.Name; }, _look);
        Card();
    }

    /// <summary>Nothing found shows no card either.</summary>
    Card? Shown => _found.Count == 0 ? null : _picked ?? _found[0];
    void Card() => View.Show(_frame!.Pane, _all, Shown, _f.Format, c => { _picked = c; Card(); _frame.Grid.Again(); });
}
