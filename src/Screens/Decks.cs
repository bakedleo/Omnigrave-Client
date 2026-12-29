using Godot;

namespace Omnigrave.Screens;

/// <summary>The player's decks of a game. Parts[0] "import" opens the import window over them.</summary>
public partial class Decks : Screen
{
    readonly bool _here = Route.Now is Decks or DeckBuilder;
    static string _words = "";
    static readonly Dictionary<string, double> Places = [];
    DeckShelf _shelf = null!;
    Label _tally = null!, _none = null!;
    LineEdit _find = null!;
    bool _built, _more;
    double _asked;
    bool Fixed => GameInfo["import"]["fixed"].Bool;

    static string View { get => Settings.More.GetValueOrDefault("decks.view", App.Upright ? "list" : "S") is var v && App.Upright && v == "L" ? "M" : v; set { Settings.More["decks.view"] = value; Settings.Save(); } }

    public override void Build()
    {
        if (!_built)
        {
            _built = true;
            // Back from another page: the deck that was open is still there.
            if (!_here && Parts.Length == 0 && DeckBuilder.Resting(Game) is { Length: > 0 } open) { Route.Go($"/{Game}/deck/{open}"); return; }
            if (!_here) _words = "";
            DeckBuilder.Close(Game);
            DeckBook.Changed += List;
            Live.Updated += News;
            TreeExiting += () => { DeckBook.Changed -= List; Live.Updated -= News; };
            DeckSources.Start();
            Load();
            if (Parts is ["import", ..]) Import();
        }
        var set = Set;
        if (set != _set) (_set, _need) = (set, 0);
        Lay(Wide);
        // The buttons are measured where they stand: with too little room they wait behind More.
        if (Wide) { _need = _head.GetCombinedMinimumSize().X + 64; if (!Wide) Lay(false); }
        _offered = Offered;
        List();
    }

    void Lay(bool wide)
    {
        var head = _head = Ui.Row(8);
        _tally = Ui.Text("", Look.Muted, 15, 600);
        head.AddChild(Ui.Title("Decks", App.Upright ? 26 : 30));
        head.AddChild(Ui.Pad(_tally, 0, 8, 0, 0));
        head.AddChild(Ui.Space());
        var tools = Tools();
        if (wide) foreach (var t in tools) head.AddChild(t);
        var sizes = new List<(string, string)> { ("list", "Rows"), ("S", "S"), ("M", "M") };
        if (!App.Upright) sizes.Add(("L", "L"));
        var size = Ui.Choice(sizes, View, v => { View = v; List(); });
        foreach (var b in size.FindChildren("*", "Button", true, false).OfType<Button>()) if (b.Text == "Rows") { b.Text = ""; b.Icon = Look.Icon("menu", 14); b.TooltipText = b.AccessibilityName = "Rows"; }
        head.AddChild(size);
        Control? second = null;
        if (!wide)
        {
            second = Ui.Flow(6, [.. tools]);
            second.Visible = _more;
            head.AddChild(Ui.IconButton("chev", "More", null, kind: "Glass").Do(b => { b.ToggleMode = true; b.SetPressedNoSignal(_more); b.Toggled += on => second.Visible = _more = on; }));
        }
        _find = Ui.Search("Deck Name", s => { _words = s; List(); });
        _find.Text = _words;
        if (Room >= 640) { _find.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; _find.Wide(App.Touch && !wide ? 190 : 210); _find.SizeFlagsVertical = SizeFlags.ShrinkCenter; head.AddChild(_find); }
        _shelf = new DeckShelf(Game, Fixed);
        _shelf.New += () => { if (Fixed) Import(); else Route.Go($"/{Game}/deck"); };
        _shelf.Open += d => Route.Go($"/{Game}/deck/{d["id"].Str}");
        _shelf.Menu += Menu;
        _shelf.Arranged += ids => App.Try(() => DeckBook.Arrange(Game, ids));
        _none = Ui.Muted("Loading", 14).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center);
        var x = App.Upright ? 14 : 32;
        this.Clear().AddChild(Ui.Pad(Ui.Col(App.Upright || App.Touch ? 10 : 12, Ui.Pad(head, x, 0), second is null ? null : Ui.Pad(second, x, 0), _find.GetParent() is null ? Ui.Pad(_find, x, 0) : null, _none, _shelf), 0, App.Upright ? 4 : App.Phone ? 10 : 18, 0, 0).Fill());
        _shelf.Inset = x;
        _shelf.Place = Places.GetValueOrDefault(Game);
        var shelf = _shelf;
        shelf.TreeExiting += () => Places[Game] = shelf.Place;
    }

    /// <summary>Which of the buttons that need an answer first are here.</summary>
    string Set => $"{Balance.On(Game)} {AiDecks.On(Game)} {DeckSources.Found(Game)} {Look.Type} {App.Touch}";
    string _set = "";
    /// <summary>What the bar takes with all its buttons; the friends' panel takes its room from the page.</summary>
    float _need;
    HBoxContainer _head = null!;
    float Room => App.It.Size.X + OffsetRight - OffsetLeft;
    bool Wide => !App.Upright && Room >= Math.Max(_need, 1000);
    /// <summary>What the bar was built for.</summary>
    string Offered => $"{Wide} {Room >= 640} {Set}";
    string _offered = "";

    List<Control> Tools()
    {
        List<Control> all = [];
        if (!Fixed) all.Add(LibrarySync.Button(game: Game, changed: Look_).Do(b => b.ThemeTypeVariation = "Glass"));
        if (Balance.On(Game)) all.Add(Small("Balance Test", "scales", () => Route.Go($"/{Game}/balance")));
        if (AiDecks.On(Game) && !Fixed) all.Add(Small("Claude", "sparkle", () => AiDecks.Open(Game, "", _ => { })));
        if (DeckSources.Found(Game) && Games.For(Game).Source is { } source)
            all.Add(CardUi.Chip(source.Name, DeckSources.On(Game), on => DeckSources.Set(Game, on)).Do(b => { b.TooltipText = "Automatic Import"; b.AccessibilityName = "Automatic Import From " + source.Name; }));
        if (!Fixed)
        {
            Button export = null!;
            export = Small("Export All", "down", () =>
            {
                if (Games.For(Game).DeckFile is not { } f) { Export(false); return; }
                App.Menu(export, Ui.Col(0, App.MenuItem("OmniGrave", () => Export(false)), App.MenuItem(f.Ending, () => Export(true))), true, 160);
            });
            all.Add(export);
        }
        all.Add(Small("Import", "up", Import));
        all.Add(Small("Deleted", "undo", () => DeckHistory.Open(Game, null)));
        return all;
    }
    static Button Small(string text, string icon, Action press) => Ui.Button(text, press, icon, kind: "Glass");

    async void Load()
    {
        try { await Task.WhenAll(DeckBook.Load(), CardShape.Load(Game)); if (IsInstanceValid(this) && IsInsideTree()) List(); }
        catch (ApiError e)
        {
            if (!IsInstanceValid(this) || !IsInsideTree() || DeckBook.Known) return;
            _none.Text = e.Message; _none.Visible = true;
            if (_shelf.GetParent().FindChild("Again", false, false) is null) { var b = Ui.Button("Try Again", () => { }).Named("Again"); b.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; b.Pressed += () => { b.QueueFree(); _none.Text = "Loading"; Load(); }; _none.AddSibling(b); }
        }
    }

    /// <summary>The game has new pictures: the shelf shows them.</summary>
    void News(string game, bool data, bool art) { if (game == Game) List(); }

    /// <summary>What another device changed comes by itself.</summary>
    public override void _Process(double delta)
    {
        // Not while something is typed; behind a window only for a button the server's answer brings.
        if (_built && IsInstanceValid(_find) && Offered != _offered && (!App.Covered || Set != _set) && !_find.HasFocus()) { Build(); return; }
        if ((_asked += delta) < 60) return; _asked = 0; Look_();
    }
    public override void _Notification(int what) { if (what == NotificationApplicationFocusIn && _built && IsInsideTree()) Look_(); }
    static async void Look_() { try { await DeckBook.Load(); } catch (ApiError) { } }

    void List()
    {
        if (!IsInstanceValid(_shelf) || !DeckBook.Known) return;
        var all = DeckBook.Of(Game);
        _tally.Text = all.Count > 0 ? all.Count.ToString() : "";
        _find.Visible = all.Count > 8 || _words != "";
        if (_find.GetParent() is MarginContainer own) own.Visible = _find.Visible;
        var word = CardText.Plain(_words.Trim());
        var shown = word == "" ? all : all.Where(d => CardText.Plain($"{d["name"].Str} {Games.For(Game).DeckLine(d)}").Contains(word)).ToList();
        _none.Visible = word != "" && shown.Count == 0;
        _none.Text = "No Decks";
        _shelf.Show(shown, View, word == "");
    }

    // ---- what the buttons do ----
    void Import()
    {
        if (Games.For(Game).Import(() => { if (Route.Now is not Decks) Route.Go($"/{Game}/decks"); }) is { } own) { own(); return; }
        CardFiles.Open([DecksFile.Ending], true, files => App.Try(async () => { foreach (var f in files) await DecksFile.Keep(DecksFile.Read(Game, f.Text)); }));
    }

    void Export(bool own)
    {
        var all = DeckBook.Of(Game);
        if (all.Count == 0) return;
        var name = $"{GameInfo["name"].Str} decks {DateTime.Now:yyyy-MM-dd}";
        if (!own) { CardFiles.Save(name, DecksFile.Ending, System.Text.Encoding.UTF8.GetBytes(DecksFile.Write(Game, all))); return; }
        var (ending, write) = Games.For(Game).DeckFile!.Value;
        CardFiles.Save(name, ".zip", DecksFile.Zip(all.Select(Deck.From).Select(d => (d.Name, write(d))), ending));
    }

    void Menu(J d, Control from)
    {
        var id = d["id"].Str;
        var synced = d["syncedFrom"].Str;
        var g = Games.For(Game);
        var side = GameInfo["zones"].Any(z => DeckBook.IsSide(z["id"].Str) && Zones.From(d["zones"]).GetValueOrDefault(z["id"].Str)?.Count > 0);
        App.Menu(from, Ui.Col(0,
            synced != "" ? App.MenuItem($"{synced}'s Profile", () => Route.Go("/profile/" + Uri.EscapeDataString(synced)), "friends") : null,
            synced == "" ? App.MenuItem("Public Link", () => DeckLink.Open(d), "link") : null,
            synced == "" && g.CardBack is not null ? App.MenuItem("Card Back", () => DeckBack.Open(Game, d), "cards") : null,
            side ? App.MenuItem("Side Deck", () => { if (DeckBook.Get(id) is { } m) LobbySide.Open(m); }, "swap") : null,
            DeckBook.Sided(d) is not null ? App.MenuItem("Restore Original", () => App.Try(() => DeckBook.Side(id, [])), "undo") : null,
            synced == "" ? App.MenuItem("History", () => DeckHistory.Open(Game, d), "clock") : null,
            Balance.On(Game) ? App.MenuItem("Balance Test", () => Route.Go($"/{Game}/balance/{id}"), "scales") : null,
            Fixed ? null : App.MenuItem("Copy", () => App.Try(() => Copy(d)), "deck"),
            App.MenuItem("Delete", () => App.Ask($"Delete \"{d["name"].Str}\"?", "Delete", () => App.Try(async () => { await DeckBook.Remove(id); DeckBuilder.Forget(id); })), "x")), true, 210);
    }

    static async Task Copy(J d)
    {
        var deck = Deck.From(d);
        deck.Name = DeckBook.FreeName(deck.Game, DeckBook.Cut(deck.Name, 47) + " (copy)");
        await DeckBook.Create(deck);
    }
}
