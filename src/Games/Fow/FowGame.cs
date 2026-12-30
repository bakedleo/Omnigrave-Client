using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Games.Fow;

/// <summary>What Force of Will brings to Decks, the deck builder and Cards.</summary>
public sealed class FowGame() : CardGame("fow")
{
    public override ILibraryPart Library() => new FowLibrary();
    public override IBuilderPart Builder(DeckEditor editor) => new FowBuilder(editor);
    public override string CardBack => "data/card-back.webp";
    public override (string Ending, Func<Deck, string> Write)? DeckFile => _cards is { } c ? (".txt", d => FowDeckText.Write(c, d.Name, d.Zones)) : null;
    static FowCatalog? _cards;
    internal static async Task<FowCatalog> Catalog() => _cards = await FowCatalog.Load();

    /// <summary>The picture and the line a deck is known by: its ruler.</summary>
    internal static (string? Cover, string? Line) Face(FowCatalog cards, Zones zones)
    {
        var ruler = cards.Get(zones.GetValueOrDefault("ruler")?.FirstOrDefault());
        var lead = cards.Get(Lead(zones));
        return (lead?.Image is { Length: > 0 } image ? image : null, ruler?.Name ?? "");
    }

    internal static string? Lead(Zones zones) => zones.GetValueOrDefault("ruler")?.FirstOrDefault() ?? zones.All.FirstOrDefault();

    /// <summary>Import over the list of decks: each list that was read becomes a new deck.</summary>
    public override Action Import(Action done)
    {
        // The window opens at once; what is pasted waits for the cards.
        var reading = Catalog();
        async Task<List<string>?> Keep(IEnumerable<(string Text, string File)> all)
        {
            var cards = await reading;
            var formats = Session.Game("fow")["formats"];
            var usual = formats.FirstOrDefault(f => f["isDefault"].Bool);
            List<string> missed = [];
            var kept = 0;
            foreach (var (text, file) in all)
            {
                var got = FowDeckText.Read(cards, text);
                missed.AddRange(got.Missed);
                if (!got.Any) continue;
                var zones = new Zones(got.Zones);
                var (cover, line) = Face(cards, zones);
                await DeckBook.Create(new() { Game = "fow", Name = DeckBook.FreeName("fow", got.Name != "" ? got.Name : file != "" ? file : "New Deck"), Format = (usual.None ? formats[0] : usual)["id"].Str, Zones = zones, Cover = cover, Line = line ?? "" });
                kept++;
            }
            if (kept > 0) done();
            else if (missed.Count == 0) { App.Say("No deck found", true); return null; }
            return missed;
        }
        return () => DeckText.Import(FowBuilder.Hint, [".txt"], text => Keep([(text, "")]), files => Keep(files.Select(f => (f.Text, System.IO.Path.GetFileNameWithoutExtension(f.Name)))));
    }
}

/// <summary>What the library and the builder have in common: the filters, the list they find and the picked card.</summary>
public abstract class FowShelf(CardLook look)
{
    protected FowCatalog Cards = null!;
    protected readonly FowFilters Filters = new();
    protected FowCard? Picked;
    protected List<FowCard> Found = [];
    protected CardFrame? Frame;
    CardFilters? _bar;
    MarginContainer? _rows;

    public async Task Load() => Cards = await FowGame.Catalog();

    /// <summary>What this screen adds to the filters, and to the buttons under a picked card.</summary>
    protected abstract Control? MoreFilter();
    protected virtual IEnumerable<Button> Actions(FowCard card) => [];
    protected virtual void Tile(FowCard card, CardTile tile) { }

    protected void Shelve(CardFrame frame)
    {
        Frame = frame;
        frame.Use(look, () => { Search(false); });
        _rows = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
        Rows();
        frame.SetFilters(_bar = new CardFilters(look, "Name, Text or Race", Filters.Words, w => { var any = Filters.Any; Filters.Words = w; if (any != Filters.Any) Changed(); else Search(); }, more: _rows, key: "fow"));
        frame.Grid.Pick += i => { Pick(Found[i]); frame.OpenCard(); };
        Search(Picked is not null);
        Pane();
    }

    protected void Pick(FowCard card) { Picked = card; Pane(); Frame?.Grid.Again(); }

    void Pane()
    {
        if (Frame is null || Picked is null) return;
        if (Found.Count == 0 && Frame is CardLibrary) { Frame.Pane.Show(null); return; }
        Frame.Pane.Show(Picked.Image == "" ? null : Picked.Image, [.. FowPreview.Lines(Cards, Picked, Pick, ShowSet, Actions(Picked))]);
    }
    void ShowSet(string set) { var format = Filters.Format; Filters.Clear(); Filters.Set = set; Filters.Format = format; if (_bar is not null) _bar.Search.Text = ""; Frame?.CloseCard(); Changed(); }

    /// <summary>A filter was changed: show it, and find again.</summary>
    protected void Changed()
    {
        // Not under the finger that is still on one of them.
        Callable.From(() => { if (GodotObject.IsInstanceValid(_rows)) Rows(); }).CallDeferred();
        Search();
    }

    bool _none;
    protected void Search(bool stay = false)
    {
        if (Frame is null || !GodotObject.IsInstanceValid(Frame)) return;
        Found = Filters.Find(Cards, look.Sort);
        Picked ??= Found.FirstOrDefault();
        var all = Filters.Printings ? Cards.Fronts : Cards.Entries;
        Frame.Tally = Frame is CardLibrary ? $"{Found.Count} of {all}" : Found.Count.ToString();
        if (_bar is not null) _bar.Count = Filters.Count;
        var none = Found.Count == 0;
        if (none != _none) { _none = none; Pane(); }
        Frame.Grid.Show(Found.Count, (i, t) =>
        {
            if (i >= Found.Count) return;
            var c = Found[i];
            (t.Image, t.Title, t.Badge, t.Scripted) = (c.Image, c.Name, Cards.Badge(c), Cards.Scripted.Contains(c.Id));
            t.Picked = Picked is not null && (Filters.Printings ? Picked == c : Cards.Same(Picked, c));
            Tile(c, t);
        }, look, stay);
    }

    void Rows()
    {
        var colours = Ui.Flow(6);
        foreach (var (id, name) in FowFilters.Attributes)
            colours.AddChild(CardUi.Chip(name, Filters.Colours.Contains(id), on => { if (on) Filters.Colours.Add(id); else Filters.Colours.Remove(id); Changed(); }, FowSymbols.Picture(id)).Do(FowParts.SmallIcon));
        Control Pick(string all, IEnumerable<string> from, string now, Action<string> set) => Ui.Select([("", all), .. from.Select(x => (x, x))], now, v => { set(v); Changed(); }).Wide(130).Do(s => s.SizeFlagsHorizontal = Control.SizeFlags.Fill);
        var clear = Ui.Button("Clear", () => { Filters.Clear(); if (_bar is not null) _bar.Search.Text = ""; Changed(); }, "x", size: Step.Small, kind: "Ghost");
        clear.Visible = Filters.Any;
        var row = Ui.Flow(8, Pick("All Types", FowFilters.Kinds, Filters.Kind, v => Filters.Kind = v), Pick("All Sets", Cards.Sets, Filters.Set, v => Filters.Set = v),
            Ui.Row(6, Ui.Caps("Cost").Middle(), FowParts.Costs(Filters.Cost, v => { Filters.Cost = v; Changed(); })), CardUi.Chip("Printings", Filters.Printings, on => { Filters.SetPrintings(on); Changed(); }), MoreFilter(), clear);
        _rows!.Clear().AddChild(Ui.Col(8, colours, row));
    }
}

/// <summary>Cards: every card of the game.</summary>
public sealed class FowLibrary() : FowShelf(new("fow", FowFilters.Sorts, sizeKey: "libSize")), ILibraryPart
{
    public void Fill(CardLibrary frame) => Shelve(frame);
    protected override Control MoreFilter() => Ui.Select([("", "Any Format"), .. Cards.Formats.Where(f => !f.Default).Select(f => (f.Id, f.Name))], Filters.Format, v => { Filters.Format = v; Changed(); }).Wide(130).Do(s => s.SizeFlagsHorizontal = Control.SizeFlags.Fill);
}

/// <summary>The deck builder's cards and the open deck.</summary>
public sealed class FowBuilder : FowShelf, IBuilderPart
{
    public const string Hint = "4 Card Name\n4 Card Name (SET-001)";
    readonly DeckEditor _deck;
    FowDeckList? _list;
    string _format = "";
    bool _only = Settings.More.GetValueOrDefault("fow.formatOnly", "1") == "1";
    /// <summary>The deck's printings of each card.</summary>
    ILookup<string, string>? _in;

    public FowBuilder(DeckEditor deck) : base(new("fow", FowFilters.Sorts, size: "S", sizeKey: "size.builder")) => _deck = deck;

    public string Placeholder => Hint;
    public (float Card, float Cards, float Deck) Widths => (1, 2.2f, 1.3f);
    public Control Problem(string text) => FowSymbols.Text(text, 12, Look.Red2, 600);
    public Zones Open(Zones zones) => new(Cards.Refile(zones));
    public (string? Cover, string? Line) Face(Zones zones) => FowGame.Face(Cards, zones);
    public void Opened() => Picked = Cards.Get(FowGame.Lead(_deck.Deck.Zones));

    public void Fill(DeckFrame frame)
    {
        frame.Grid.Widths = (96, 130, 190);
        frame.Grid.Add += i => { var c = Cards.FrontOf(Found[i]); _deck.Add(c.Home, c.Id); };
        _list = new(Cards) { Pick = c => { Pick(c); frame.OpenCard(); }, Plus = (zone, id) => _deck.Add(zone, id), Minus = _deck.Remove, Change = z => _deck.Set(new(z)) };
        frame.SetDeck(_list);
        _deck.Changed += Went;
        frame.TreeExiting += () => _deck.Changed -= Went;
        Follow();
        _list.Show(_deck.Deck.Zones);
        Shelve(frame);
    }

    void Follow() { _in = _deck.Deck.Zones.All.ToLookup(id => Cards.Get(id)?.Script ?? id); }
    void Went()
    {
        Follow();
        _list?.Show(_deck.Deck.Zones);
        // The buttons under the card follow the ruler.
        if (Picked is not null) Pick(Picked);
        if (_deck.Deck.Format != _format) Changed();
    }

    protected override Control? MoreFilter()
    {
        _format = _deck.Deck.Format;
        var f = Cards.Formats.FirstOrDefault(f => f.Id == _format);
        var limits = f is { Default: false };
        Filters.Format = limits && _only ? _format : "";
        return limits ? CardUi.Chip(f!.Name + " Cards Only", _only, on => { _only = on; Settings.More["fow.formatOnly"] = on ? "1" : "0"; Settings.Save(); Changed(); }) : null;
    }

    protected override void Tile(FowCard card, CardTile tile)
    {
        tile.Plus = true;
        tile.Count = _in![card.Script].Count(id => Cards.Get(id) is { } c && Cards.Same(c, card));
    }

    /// <summary>Where the picked card can go: its own part, its side deck and the special decks the ruler opens.</summary>
    protected override IEnumerable<Button> Actions(FowCard picked)
    {
        var card = Cards.FrontOf(picked);
        if (card.Back) return [];
        var ruler = Cards.Get(_deck.Part("ruler").FirstOrDefault())?.Text ?? "";
        List<string> zones = [card.Home, card.Side];
        if (ruler.Contains("[Grimoire]")) zones.AddRange(["extra", "sideExtra"]);
        if (ruler.Contains("EX Deck (")) zones.AddRange(["ex", "sideEx"]);
        var known = _deck.Parts.ToDictionary(z => z["id"].Str, z => z["name"].Str);
        return zones.Distinct().Where(z => known.ContainsKey(z) && card.Fits(z)).Select((z, i) => Ui.Button("Add to " + known[z], () => _deck.Add(z, card.Id), primary: i == 0, size: Step.Small));
    }

    public async Task<List<string>?> Read(string text)
    {
        var got = FowDeckText.Read(Cards, text);
        if (!got.Any) { if (got.Missed.Count == 0) { App.Say("No deck found", true); return null; } return got.Missed; }
        return await _deck.Replace(new(got.Zones), got.Name) ? got.Missed : null;
    }
    public List<DeckForm> Write() => [new("List", FowDeckText.Write(Cards, _deck.Deck.Name, _list?.Shown() ?? _deck.Deck.Zones), ".txt")];
}
