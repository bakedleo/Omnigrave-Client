using Godot;
using Omnigrave.Duel;
using Omnigrave.Tables;

namespace Omnigrave.Games.Ygo;

/// <summary>Yu-Gi-Oh! at the table.</summary>
public sealed class YgoDuel : DuelGame
{
    Catalog _cards = null!;
    J _skin;
    Board B => (Board)Duel.Board!;
    static readonly HashSet<string> Menus = ["main", "battle", "chain"], Picking = ["cards", "tribute", "sum", "pick", "order", "order_chain", "counters"];

    public override async Task Load()
    {
        var cards = Catalog.Load();
        _skin = await Content.Json("ygo", "client/skin.json");
        _cards = await cards;
    }

    public override string Back => Screens.Games.For("ygo").CardBack is { } back ? Content.Path("ygo", back) : "";

    // ---- boards ----
    public override object Read(J board) => Board.Read(board);
    public override List<J> Events(List<J> got) => Story.Own(got);
    public override List<(object Board, List<J> News)> Steps(object before, List<J> news, object after) => Story.Steps((Board)before, news, (Board)after);
    public override string Kind(object board) { var b = (Board)board; return $"{b.Columns} {b.ExtraZones} {b.PendulumZones} {b.Sides.Any(s => s.Skill is not null)}"; }
    public override TableLayout Layout(object board, string form) => Ground.Layout(_skin, form, (Board)board);

    // ---- what can be done now ----
    Dictionary<string, List<Option>> _targets = [];
    HashSet<string> _zones = [], _live = [], _hint = [];
    Dictionary<string, List<(Option Option, Spot Spot)>> _plays = [];
    Prompt? _for;
    object? _on;

    void Sort()
    {
        if (_for == Prompt && _on == Duel.Board) return;
        (_for, _on) = (Prompt, Duel.Board);
        _targets = []; _zones = []; _plays = [];
        if (Prompt is { } p && Duel.Board is Board b)
        {
            foreach (var o in p.Options) if (At.Read(o.Target) is not null) (_targets.TryGetValue(o.Target, out var l) ? l : _targets[o.Target] = []).Add(o);
            _zones = [.. p.Options.Where(o => o.Kind == "zone").Select(o => o.Target)];
            // As the rules have it, only the Battle Phase offers attacks. Here each monster in Attack Position offers its own already.
            if (p.Kind == "main" && p.Of("battle") is not null)
                foreach (var c in b.Sides[Me].Monsters) if (c is { Position: 1 }) (_targets.TryGetValue(c.Key, out var l) ? l : _targets[c.Key] = []).Add(new(-1, "attackwith", "Attack", c.Key));
            if (Menus.Contains(p.Kind)) HandPlays(p, b);
        }
        _live = [.. _targets.Keys.Where(k => !_zones.Contains(k))];
    }

    // Where each hand card may be dropped: a monster on a free Monster Zone, a Spell or Trap on a free Spell & Trap Zone or the Field Zone, an effect in the hand anywhere on this side.
    void HandPlays(Prompt p, Board b)
    {
        var side = b.Sides[Me];
        var columns = Enumerable.Range(0, b.Columns).ToList();
        List<Spot> Row(string zone, List<BoardCard?> cards)
        {
            var open = columns.Select(i => new Spot(zone, i)).Where(s => !b.Closed.Contains(Ground.KeyOf(s, Me, b.Columns))).ToList();
            var free = open.Where(s => cards.ElementAtOrDefault(s.Index + b.First) is null).ToList();
            // With every zone taken, a card can still come in for one that leaves.
            return free.Count > 0 ? free : open;
        }
        foreach (var o in p.Options)
        {
            if (At.Read(o.Target) is not { Zone: 'H' } || b.Find(o.Target) is not { Id: not "" } c || _cards.Get(c.Id) is not { } card) continue;
            List<Spot> Spells() => card.Race == "Field" ? [new("fieldspell")] : Row("spell", side.Spells);
            List<Spot> to = o.Kind switch
            {
                "summon" or "spsummon" or "mset" => Row("monster", side.Monsters),
                "sset" => Spells(),
                "activate" when !card.Monster => Spells(),
                "activate" when card.Pendulum => [new("spell", 0), new("spell", b.Columns - 1), Spot.Table],
                "activate" => [Spot.Table],
                _ => []
            };
            if (to.Count > 0) (_plays.TryGetValue(o.Target, out var l) ? l : _plays[o.Target] = []).AddRange(to.Select(s => (o, s)));
        }
    }
    public override float AskRoom => 88;
    public override Dictionary<string, List<Spot>>? Drops() { Sort(); return _plays.ToDictionary(p => p.Key, p => p.Value.Select(x => x.Spot).Distinct().ToList()); }

    public override Laid Lay(object board, object? before, List<J> news)
    {
        var b = (Board)board;
        Sort();
        var hint = _hint.ToHashSet();
        if (Prompt is { } p && !Menus.Contains(p.Kind) && b.About != "") hint.Add(b.About);
        var laid = new Laid
        {
            Pieces = Ground.Pieces(b, _cards, Me, Duel.Watching, _live, Duel.IsPicked, hint, Prompt?.Kind == "cards" ? Ground.Ends(b, _live, Me, _cards) : []),
            Open = [.. _zones.Select(z => Ground.Of(z, Me, b.Columns)).OfType<Spot>()], Names = [.. Ground.Blanks(b, Me)], Mats = [.. Ground.Mats(b, _cards, Me)]
        };
        if (before is Board old)
        {
            laid.Moves = Story.Ways(news, old, b, Me, Duel.Watching);
            laid.Blows = [.. news.Where(e => e["kind"].Str == "battle").Select(e => new Blow(e["payload"]["attacker"].Str, e["payload"]["target"].IsText ? e["payload"]["target"].Str : null))];
            laid.Effects = [.. Seen(news, old, b)];
        }
        return laid;
    }

    int SideOf(int seat) => seat == Me ? 1 : -1;

    static readonly Dictionary<string, Color> Tints = new() { ["LIGHT"] = new(1, .93f, .62f), ["DARK"] = new(.66f, .42f, 1), ["EARTH"] = new(.78f, .56f, .32f), ["WATER"] = new(.36f, .72f, 1), ["FIRE"] = new(1, .46f, .2f), ["WIND"] = new(.46f, .95f, .58f), ["DIVINE"] = new(1, .82f, .36f) };
    Color TintOf(string id) => _cards.Get(id) is not { } c ? new(1, .86f, .5f) : c.Frame == Frame.Spell ? new(.25f, .9f, .75f) : c.Frame == Frame.Trap ? new(1, .4f, .75f) : Tints.GetValueOrDefault(c.Attribute, new(1, .86f, .5f));

    IEnumerable<Fx> Seen(List<J> news, Board old, Board now)
    {
        var extra = new HashSet<string>();
        foreach (var e in news)
        {
            var p = e["payload"];
            string key = p["key"].Str, id = p["id"].IsText ? p["id"].Str : "", from = p["from"].IsText ? p["from"].Str : "", to = p["to"].IsText ? p["to"].Str : "";
            var seat = p["seat"].Int;
            switch (e["kind"].Str)
            {
                case "move":
                    if (to != "") { if (At.Read(from) is { Zone: 'E' }) extra.Add(to); else extra.Remove(to); }
                    if (At.Read(from) is { Under: < 0, Zone: 'M' or 'S' } && At.Read(to) is { Zone: 'G' or 'R' } gone) yield return new(gone.Zone == 'R' ? "banish" : (p["reason"].Int & 1) != 0 ? "destroy" : "send", from, Story.Drawn(to, now, Me, Duel.Watching), SideOf(from[0] - '0'), Tint: TintOf(id));
                    break;
                case "summon": yield return new("summon", key, null, SideOf(key.Length > 0 ? key[0] - '0' : Me), How: extra.Contains(key) ? "extra" : p["how"].Str, Tint: TintOf(id)); break;
                case "set": yield return new("set", key, null, SideOf(key.Length > 0 ? key[0] - '0' : Me)); break;
                case "chain": yield return new("activate", Story.Drawn(key, now, Me, Duel.Watching), null, SideOf(seat), p["link"].Int, Tint: TintOf(id)); break;
                case "chain_solved": yield return new("resolve", old.Chain.Find(c => c.Link == p["link"].Int) is { } l ? Story.Drawn(l.Key, now, Me, Duel.Watching) : null, null, 0, p["link"].Int, Tint: old.Chain.Find(c => c.Link == p["link"].Int) is { } m ? TintOf(m.Id) : null); break;
                case "chain_negated" or "chain_disabled": yield return new("negate", old.Chain.Find(c => c.Link == p["link"].Int) is { } n ? Story.Drawn(n.Key, now, Me, Duel.Watching) : null, null, 0, p["link"].Int); break;
                case "attack": yield return new("attack", from, to == "" ? null : to, SideOf(from.Length > 0 ? from[0] - '0' : Me), Tint: now.Find(from) is { Id: not "" } a ? TintOf(a.Id) : null); break;
                case "damage": yield return new("damage", null, null, SideOf(seat), p["amount"].Int); break;
                case "recover": yield return new("heal", null, null, SideOf(seat), p["amount"].Int); break;
                case "pay": yield return new("pay", null, null, SideOf(seat), p["amount"].Int); break;
                case "draw": yield return new("draw", null, null, SideOf(seat), p["ids"].Count); break;
                case "turn": yield return new("turn", null, null, SideOf(seat), p["turn"].Int); break;
            }
        }
        if (news.Any(e => e["kind"].Str == "battle")) foreach (var s in now.Sides) if (s.Life <= 0 && old.Sides[s.Seat].Life > 0) yield return new("finish", null, null, SideOf(s.Seat));
    }

    public override float Takes(List<J> news, Laid laid)
    {
        bool Has(params string[] kinds) => news.Any(e => kinds.Contains(e["kind"].Str));
        return base.Takes(news, laid) + (Has("position") ? TableView.TurnTime : 0) + (Has("chain") ? 450 : 0) + (Has("chain_solved") ? 520 : 0) + (Has("attack") ? TableView.PushTime : 0) + (Has("damage", "recover", "pay") ? 450 : 0) + (Has("coin", "dice") ? 1200 : 0);
    }

    // ---- events ----
    bool _acted;
    static int SeatOf(J e)
    {
        var p = e["payload"];
        static int First(J k) => k.IsText && k.Str.Length > 0 && char.IsAsciiDigit(k.Str[0]) ? k.Str[0] - '0' : -1;
        return e["kind"].Str switch { "summon" or "set" or "position" => First(p["key"]), "chain" => p["seat"].IntOr(-1), "attack" => First(p["from"]), _ => -1 };
    }
    public override void News(List<J> news)
    {
        if (news.Any(e => SeatOf(e) == 1 - Me)) _acted = true;
        foreach (var e in news.Where(e => e["kind"].Str is "coin" or "dice")) Rolls.Show(Duel, e, SideOf(e["payload"]["seat"].Int));
    }
    public override void Shown(object board, object? before, List<J> news)
    {
        if (_plan is { } plan && (before is null || !Holds(plan))) _plan = null;
        if (Duel.Viewed is null && !Duel.Watching && B.Sides[Me].Hand.FirstOrDefault() is { Id: not "" } c) See(c);
    }

    // ---- passing ----
    static readonly List<string> Order_ = ["draw", "standby", "main1", "battle", "main2", "end"];
    static string StepOf(string phase) => phase.StartsWith("battle") || phase.StartsWith("damage") ? "battle" : phase;
    int Rank => Order_.IndexOf(StepOf(Duel.View["phase"].Str));
    (string To, int Turn)? _plan;
    bool Holds((string To, int Turn) p) => Duel.View["turn"].Int == p.Turn && (p.To == "turn" || Rank < Order_.IndexOf(p.To));
    static string Responses { get => Settings.More.GetValueOrDefault("ygo.responses", "auto"); set { Settings.More["ygo.responses"] = value; Settings.Save(); } }

    void Plan(string to)
    {
        _plan = (to, Duel.View["turn"].Int);
        if (Prompt is { Kind: "chain" } p && p.Of("pass") is { } pass) Pass(pass);
        Duel.Change();
    }
    void Pass(Option pass) { Duel.Picks.Clear(); Duel.Picks.Add(pass.Id); Duel.Send(true); }

    public override Control? Passing(bool small)
    {
        var active = _plan is { } p ? "Passing Until " + p.To switch { "battle" => "Battle", "end" => "End Phase", _ => "My Turn" } : Responses == "off" ? "Responses Are Off" : null;
        if (small && active is null && Prompt?.Kind != "chain") return null;
        var theirs = Duel.View["turnSeat"].Int != Me;
        return DuelScreen.PassRow(active, _plan is null ? "Turn On" : "Stop", () => { if (_plan is null) Responses = "auto"; _plan = null; Duel.Change(); },
            [("Battle", theirs && Rank < 3, () => Plan("battle")), ("End", theirs && Rank < 5, () => Plan("end")), ("My Turn", theirs, () => Plan("turn"))], small && App.It.Size.X > App.It.Size.Y);
    }
    public override void ViewReset() => Responses = "auto";
    public override IEnumerable<Control> ViewRows() => [Ui.Pair("Responses", Ui.Choice([("auto", "Auto"), ("always", "Always"), ("off", "Off")], Responses, r => { Responses = r; Duel.Change(); }))];
    public override IEnumerable<Control> ArenaRows() => [Ui.Row(12, Ui.Text("Field Spell Art", null, 12).Do(l => l.Grow()), Ui.Switch(Settings.FieldArt, v => { Settings.FieldArt = v; Settings.Save(); Duel.Change(); }))];

    // ---- questions ----
    /// <summary>A monster picked to attack in the Main Phase: the Battle Phase starts, then it attacks.</summary>
    string _attacker = "";

    public override bool Asked(Prompt p)
    {
        if (_attacker != "" && p.Kind != "chain")
        {
            var go = p.Kind == "battle" ? p.Options.Where(o => o.Target == _attacker && o.Kind.StartsWith("attack")).ToList() : [];
            _attacker = "";
            if (go.Count == 1) { Duel.Choose(go[0]); return true; }
        }
        // The drop has named the zone already.
        if (Duel.Laid is { } laid && p is { Kind: "zone", Max: 1 } && p.Options.Find(o => o.Kind == "zone" && Ground.Of(o.Target, Me, B.Columns) is { } s && s.Zone == laid.Spot.Zone && s.Index == laid.Spot.Index && s.Side == laid.Spot.Side) is { } zone) { Duel.Laid = null; Duel.Choose(zone); return true; }
        // A chance to chain is only asked when the opponent did something since, or has a link on the chain.
        var pass = p.Kind == "chain" ? p.Of("pass") : null;
        if (pass is not null)
        {
            var theirs = _acted || B.Chain.Any(c => c.Seat != Me);
            if (_plan is not null || Responses == "off" || Responses == "auto" && !theirs) { Pass(pass); return true; }
        }
        else if (!Menus.Contains(p.Kind) || Duel.View["turnSeat"].Int == Me) _plan = null;
        if (p.Kind == "card_name") _words = "";
        if (!Menus.Contains(p.Kind) && B.About != "" && B.Find(B.About) is { Id: not "" } about) See(about);
        return false;
    }
    public override void Sent() { _acted = false; _hint.Clear(); }
    public override void Lost() { _plan = null; _attacker = _moves = ""; _why = ""; }

    static readonly HashSet<string> Elsewhere = ["battle", "end", "main2", "shuffle", "name", "own", "seen"];
    static List<Option> Loose(Prompt p) => [.. p.Options.Where(o => At.Read(o.Target) is null && !Elsewhere.Contains(o.Kind))];
    bool OnTable(string key) => At.Read(key) is { Under: < 0 } k && (k.Zone is 'M' or 'S' or 'K' || k.Zone == 'H' && k.Seat == Me);
    bool Needs(Prompt p) { Sort(); return p.Kind == "card_name" || Picking.Contains(p.Kind) && _live.Any(k => !OnTable(k)); }

    public override bool Quiet => Prompt is { Kind: "main" or "battle", Many: false } p && Loose(p).Count == 0 && B.Chain.Count == 0;

    static string Said(string text, Prompt p) => text.Replace("(s)", p is { Min: 1, Max: 1 } ? "" : "s");
    string Title(Prompt p)
    {
        if (p.Kind is "main" or "battle") return B.Chain.Count > 0 ? "Respond" : B.Title != "" ? B.Title : "Your Move";
        if (p.Kind == "chain") return B.Chain.Count > 0 ? $"Chain to Link {B.Chain.Count}?" : "Activate?";
        // "Use X? Activate the effect of X?" says it twice.
        var t = System.Text.RegularExpressions.Regex.Replace(Said(B.Title, p), @"^Use .+?\? (?=\S)", "");
        return t == "" ? "Choose" : t;
    }

    public override void Question(VBoxContainer box)
    {
        var p = Prompt!;
        var ask = Ui.Title(Title(p), 15, Look.Gold).Do(l => { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.Grow(); });
        // Which card the zone is for.
        if (p.Kind == "zone" && (B.About != "" && B.Find(B.About) is { Id: not "" } put ? _cards.Get(put.Id)?.Name ?? "" : _moves) is { Length: > 0 } card && !ask.Text.Contains(card)) box.AddChild(Ui.Lines(card, Look.Text, 13, 700));
        box.AddChild(p.Many ? Ui.Row(8, ask, Ui.Text($"{Duel.Picks.Count} / {p.Max}", null, 14, 700).Do(l => l.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin)) : ask);
        if (p.Kind == "chain" && B.Chain.Count > 0 && B.Title is { Length: > 0 } about && !about.StartsWith("chain", StringComparison.OrdinalIgnoreCase)) box.AddChild(Ui.Text(about, Look.Muted, 12, 500, true));
        var loose = Loose(p);
        var small = p.Kind is "number" or "race" or "attribute";
        var grid = new GridContainer { Columns = small ? p.Kind == "number" ? 4 : 2 : p.Kind == "option" ? 1 : 2 }.Grow();
        grid.AddThemeConstantOverride("h_separation", 6); grid.AddThemeConstantOverride("v_separation", 6);
        Button Add(string text, Action go, bool main, bool can = true)
        {
            var b = Ui.Button(text, go, primary: main);
            b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            b.CustomMinimumSize = new(small ? 40 : 90, App.Touch ? 40 : 34);
            b.Disabled = !can;
            grid.AddChild(b.Grow());
            return b;
        }
        foreach (var o in loose) Add(small ? o.Label : DuelScreen.TitleCase(o.Label), () => Duel.Choose(o), Duel.Picks.Contains(o.Id) || o.Kind == "pass");
        if (p.Many) Add("OK", () => Duel.Send(), true, Duel.Picks.Count >= p.Min);
        else if (p.Min == 0 && !loose.Any(o => o.Kind is "cancel" or "back")) Add("Cancel", () => Duel.Send(), false);
        if (grid.GetChildCount() == 1) grid.Columns = 1;
        if (grid.GetChildCount() == 0) { grid.Free(); return; }
        box.AddChild(small && loose.Count > 12 ? Ui.Scroll(grid).High(190) : grid);
    }

    // ---- choosing cards off the table ----
    string _words = "";
    static readonly Dictionary<char, string> Where = new() { ['D'] = "Deck", ['E'] = "Extra", ['G'] = "GY", ['R'] = "Banished", ['H'] = "Hand", ['M'] = "Field", ['S'] = "Field", ['K'] = "Skill" };

    public override Control? Window()
    {
        if (Prompt is not { } p || !Needs(p)) return null;
        var loose = p.Kind == "card_name" ? [] : p.Options.Where(o => At.Read(o.Target) is null).ToList();
        var none = p is { Max: 1, Min: 0 } && !loose.Any(o => o.Kind is "cancel" or "back");
        var title = B.Title == "" ? "Choose" : Said(B.Title, p);
        static string Art(string image) => Ground.Art(image, "small");
        if (p.Kind == "card_name")
        {
            // Names a player has reason to declare come first: cards seen in this duel, then those of the own deck.
            var near = Settings.More.GetValueOrDefault("ygo.nameDecks", "on") == "on";
            static int Rank(Option o) => o.Kind switch { "seen" => 0, "own" => 1, _ => 2 };
            var known = p.Options.Where(o => _cards.Get(o.Target) is not null);
            var found = (_words.Trim() == "" ? near ? known.Where(o => Rank(o) < 2) : [] : known.Where(o => o.Label.Contains(_words.Trim(), StringComparison.InvariantCultureIgnoreCase)).OrderBy(o => !o.Label.StartsWith(_words.Trim(), StringComparison.InvariantCultureIgnoreCase)))
                .OrderBy(o => near ? Rank(o) : 0).Take(60).ToList();
            var search = Ui.Search("Card Name", _ => { });
            search.Text = _words;
            Timer? later = null;
            search.TextChanged += t => { _words = t; later?.QueueFree(); later = new Timer { OneShot = true, WaitTime = .25, Autostart = true }; later.Timeout += Duel.Change; search.AddChild(later); };
            search.Ready += () => { search.GrabFocus(); search.CaretColumn = _words.Length; };
            var first = new CheckBox { Text = "Decks First", ButtonPressed = near };
            first.Toggled += v => { Settings.More["ygo.nameDecks"] = v ? "on" : "off"; Settings.Save(); Duel.Change(); };
            return Duel.Choose(title, "", [.. found.Select(o => new Choice(o, Art(_cards.Get(o.Target)!.Image), o.Label, !near ? "" : o.Kind switch { "seen" => "Seen", "own" => "Your Deck", _ => "" }, Look: "id:" + o.Target))], [], none, Ui.Row(10, search, first));
        }
        // Copies of one card in the Deck are the same choice: they stand as one with their number, and a press takes the next of them.
        var all = p.Options.Where(o => At.Read(o.Target) is not null).GroupBy(o => At.Read(o.Target) is { Zone: 'D', Under: < 0 } ? "D" + o.Label : o.Id.ToString()).ToList();
        return Duel.Choose(title, "", [.. all.Select(g =>
        {
            var o = g.First();
            var at = At.Read(o.Target)!.Value;
            var name = o.Label.Split(": ")[0];
            // A card of the Deck is only named; the board does not hold it.
            var card = B.Find(o.Target) is { Id: not "" } c ? _cards.Get(c.Id) : _cards.Printings.GetValueOrDefault(name)?.FirstOrDefault(x => x.Image != "");
            return new Choice(o, Art(card?.Image ?? ""), card?.Name ?? name, at.Under >= 0 ? "Material" : Where.GetValueOrDefault(at.Zone, "") + (g.Count() > 1 ? $" ×{g.Count()}" : ""), Look: card is null ? null : "id:" + card.Id, Copies: g.Count() > 1 ? [.. g] : null);
        })], loose, none);
    }

    // ---- piles ----
    static string _sort = "order";
    List<BoardCard> PileCards(OpenPile o)
    {
        var s = B.Sides[o.Seat];
        return o.Pile switch
        {
            "deck" => o.Seat == Me && !Duel.Watching ? [.. (B.DeckLeft ?? []).Select(id => new BoardCard { Id = id, Position = 1 })] : [],
            "grave" => [.. Enumerable.Reverse(s.Grave)],
            "banished" => [.. Enumerable.Reverse(s.Banished)],
            "extra" => [.. s.Extra.Where(c => c.Up).Reverse(), .. s.Extra.Where(c => !c.Up)],
            _ => []
        };
    }
    public override Control? Pile(OpenPile open)
    {
        var cards = PileCards(open);
        if (!cards.Any(c => c.Id != "")) return null;
        var ordered = open.Pile is "grave" or "banished";
        int Kind(BoardCard c) => _cards.Get(c.Id) is not { } d ? 3 : d.Monster ? 0 : d.Frame == Frame.Spell ? 1 : 2;
        var sort = !ordered && _sort == "order" ? "type" : _sort;
        cards = sort switch
        {
            "name" => [.. cards.OrderBy(c => _cards.Get(c.Id)?.Name)],
            "type" => [.. cards.OrderBy(Kind).ThenBy(c => _cards.Get(c.Id)?.Rank ?? 99999)],
            "level" => [.. cards.OrderByDescending(c => _cards.Get(c.Id)?.Level ?? -1)],
            "attribute" => [.. cards.OrderBy(c => _cards.Get(c.Id) is { Monster: true } d ? d.Attribute : "ZZ" + Kind(c))],
            "atk" => [.. cards.OrderByDescending(c => _cards.Get(c.Id)?.Atk ?? -2)],
            _ => cards
        };
        var owner = Duel.Watching ? Duel.SeatName(open.Seat) + " ·" : open.Seat == Me ? "Your" : "Opponent's";
        List<(string, string)> sorts = [("name", "Name"), ("type", "Type"), ("level", "Level"), ("attribute", "Attribute"), ("atk", "ATK")];
        if (ordered) sorts.Insert(0, ("order", "Newest"));
        Sort();
        return Duel.PileWindow($"{owner} {open.Pile switch { "deck" => "Deck", "grave" => "Graveyard", "banished" => "Banished", _ => "Extra Deck" }}",
            [.. cards.Select(c => (c.Key, _cards.Get(c.Id)?.Image is { Length: > 0 } i ? Ground.Art(i, "small") : "", _cards.Get(c.Id)?.Name ?? (c.Id == "" ? "" : "Token"), c.Key != "" && _live.Contains(c.Key), Duel.IsPicked(c.Key), (Func<Control>?)(c.Id == "" ? () => new CardArt(Back) : null)))],
            sorts, sort, s => { _sort = s; Duel.Change(); }, (key, at) => { if (key != "") { Pick(key, at); Duel.Change(); } }, i => { if (cards[i].Id != "") See(cards[i]); });
    }

    // ---- the table ----
    void See(BoardCard c) => Duel.Show(c, _cards.Get(c.Id)?.Name);
    public override object? LookAt(string key)
    {
        if (key.StartsWith("id:")) return new BoardCard { Id = key[3..], Position = 1 };
        if (key.Length > 2 && key[1] == '-')
        {
            var s = B.Sides[key[0] - '0'];
            var top = key[2..] switch { "grave" => s.Grave.LastOrDefault(), "banished" => s.Banished.LastOrDefault(), "extraup" => s.Extra.LastOrDefault(c => c.Up), _ => null };
            return top is { Id: not "" } ? top : null;
        }
        return B.Find(key) is { Id: not "" } c ? c : null;
    }

    string _why = "";
    public override void Pick(string key, Vector2 at)
    {
        Sort();
        _why = "";
        if (key.Length > 2 && key[1] == '-') { Duel.OpenPile(key[0] - '0', key[2..] is "extraup" ? "extra" : key[2..]); return; }
        var options = _targets.GetValueOrDefault(key) ?? [];
        var card = B.Find(key);
        if (card is { Id: not "" }) See(card);
        if (Prompt is not { } p) return;
        // A hand card that can't do what it is for: say why.
        if (card is not null && _cards.Get(card.Id) is { } data && At.Read(key) is { Zone: 'H' } h && h.Seat == Me && Menus.Contains(p.Kind) && (options.Count == 0 || data.Frame == Frame.Spell && options.All(o => o.Kind != "activate")))
        {
            _why = WhyNot.Say(data, _cards.TextOf(data, B.Format), B, Me, key, Duel.View, p, Duel.Log);
            if (options.Count > 0 || _why != "") Duel.OpenMenu(key, at);
            return;
        }
        if (options.Count == 0) return;
        if (Menus.Contains(p.Kind) && !(p.Kind == "chain" && options.Count == 1)) Duel.OpenMenu(key, at); else Do(options[0]);
    }
    public override void Place(Spot spot) { Sort(); if (_targets.GetValueOrDefault(Ground.KeyOf(spot, Me, B.Columns)) is [var o, ..]) Do(o); }

    public override bool Drop(string key, Spot on, Vector2 at)
    {
        Sort();
        var can = (_plays.GetValueOrDefault(key) ?? []).Where(p => p.Spot == on).Select(p => p.Option).Distinct().ToList();
        if (Prompt is null || can.Count == 0) return false;
        _why = "";
        Duel.Laid = (key, on);
        if (can.Count == 1) Do(can[0]); else Duel.OpenMenu(key, at + new Vector2(36, 0), can);
        return true;
    }

    void Do(Option o)
    {
        if (o.Kind == "attackwith" && Prompt?.Of("battle") is { } battle) { _attacker = o.Target; o = battle; }
        Duel.Choose(o);
    }
    /// <summary>The card the player did something with last.</summary>
    string _moves = "";
    public override void Chosen(Option o) { if (B.Find(o.Target) is { Id: not "" } c && _cards.Get(c.Id) is { } d) _moves = d.Name; }

    // Playing the card comes first, Setting it last.
    static readonly List<string> First = ["activate", "summon", "spsummon", "attack", "attackwith", "attack_direct", "repos"];
    public override string MenuName(string key) => B.Find(key) is { } c && _cards.Get(c.Id) is { } d ? d.Name : "Card";
    public override IEnumerable<Control> Menu(string key)
    {
        foreach (var o in (Duel.Focus?.Options ?? _targets.GetValueOrDefault(key) ?? []).OrderBy(o => First.IndexOf(o.Kind) is >= 0 and var i ? i : 9))
        {
            var cut = o.Label.IndexOf(": ", StringComparison.Ordinal);
            yield return Duel.MenuLine(DuelScreen.TitleCase(cut < 0 ? o.Label : o.Label[(cut + 2)..]), () => Do(o));
        }
        if (_why != "") yield return Ui.Lines(_why, Look.Muted, 12);
    }

    // ---- panels ----
    public override int Life(int seat) => Duel.Board is Board b ? b.Sides[seat].Life : 0;
    public override int FullLife => Duel.Board is Board b ? b.StartLife : 8000;

    static readonly (string Id, string Name, string Icon)[] Steps_ = [("draw", "DP", "hand"), ("standby", "SP", "clock"), ("main1", "M1", "sparkle"), ("battle", "BP", "swords"), ("main2", "M2", "cards"), ("end", "EP", "flag")];
    public override List<Phase> Phases()
    {
        if (Duel.Board is not Board b) return [];
        var now = StepOf(Duel.View["phase"].Str);
        return [.. Steps_.Where(s => (s.Id != "main2" || b.Main2) && (s.Id != "standby" || b.Standby)).Select(s =>
        {
            var o = s.Id is "battle" or "main2" or "end" ? Prompt?.Of(s.Id) : null;
            return new Phase(s.Name, s.Icon, now == s.Id && Duel.Over is null, o is null ? null : () => Duel.Confirmed(Settings.ConfirmPhase, $"Go to {s.Name}?", s.Name, o));
        })];
    }
    public override Action? EndTurn => Prompt?.Of("end") is { } o ? () => Duel.Confirmed(Settings.ConfirmPhase, "End Turn?", "End Turn", o) : null;

    public override int Waiting => Duel.Board is Board b ? b.Chain.Count : 0;
    public override void Order(VBoxContainer box)
    {
        if (Duel.Board is not Board b) return;
        for (var i = b.Chain.Count - 1; i >= 0; i--)
        {
            var c = b.Chain[i];
            box.AddChild(Duel.OrderLine(c.Link, _cards.Get(c.Id)?.Name ?? "Card", (c.Seat == Me && !Duel.Watching ? "You" : Duel.SeatName(c.Seat)) + (c.Text == "" ? "" : " · " + c.Text), i == b.Chain.Count - 1, on =>
            {
                var want = on ? new HashSet<string> { c.Key } : [];
                if (want.SetEquals(_hint)) return;
                _hint = want;
                if (on) Duel.Show(new BoardCard { Id = c.Id, Position = 1 }, _cards.Get(c.Id)?.Name);
                Duel.Mark();
            }));
        }
    }

    public override string PreviewImage(object? look) => look is BoardCard c && _cards.Get(c.Id) is { Image: not "" } d ? Ground.Art(d.Image) : "";
    public override void Preview(VBoxContainer box, object? look)
    {
        if (look is not BoardCard c) return;
        var d = _cards.Get(c.Id);
        var tall = Math.Min(Math.Clamp(App.It.Size.Y * .3f, 150, 460), (Duel.RailWide - 26) / .69f);
        if (d is { Image: not "" }) box.AddChild(new CardArt(PreviewImage(c)) { CustomMinimumSize = new(tall * .69f, tall), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter });
        if (d is null) { box.AddChild(Ui.Text("Token", null, 14, 700)); if (c.HasStats) box.AddChild(Ui.Text($"ATK {c.Atk}  DEF {c.Def}", null, 13, 700)); return; }
        box.AddChild(Ui.Lines(d.Name, null, 14, 700));
        box.AddChild(Ui.Lines(d.Line, Look.Muted, 12));
        if (c.HasStats)
        {
            var changed = c.Atk != c.BaseAtk || c.Link == 0 && c.Def != c.BaseDef;
            box.AddChild(Ui.Row(10, Ui.Text($"ATK {c.Atk}", null, 13, 700), c.Link > 0 ? null : Ui.Text($"DEF {c.Def}", null, 13, 700), changed ? Ui.Text(d.Stats, Look.Muted, 12) : null));
        }
        else if (d.Stats != "") box.AddChild(Ui.Text(d.Stats, null, 13, 700));
        foreach (var n in c.Counters.Where(n => n > 0)) box.AddChild(Ui.Muted($"Counters {n}", 12));
        var text = Ui.Lines(_cards.TextOf(d, Duel.Board is Board b ? b.Format : ""), null, DuelScreen.PreviewText switch { "S" => 11, "L" => 15, _ => 13 });
        text.AddThemeConstantOverride("line_spacing", 4);
        box.AddChild(text);
    }

    // ---- the log ----
    string Name(J id) => id.IsText && _cards.Get(id.Str) is { } c ? c.Name : "a card";
    public override LogLine? Line(J e)
    {
        var p = e["payload"];
        var watch = Duel.Watching;
        string Who(int seat) => watch ? Duel.SeatName(seat) : seat == Me ? "You" : "Opponent";
        int First(J k) => k.IsText && k.Str.Length > 0 ? k.Str[0] - '0' : 0;
        string Fighter(J key, J id) => id.IsText ? Name(id) : p.Has("fromId") || p.Has("toId") ? "A monster" : B.Find(key.Str) is { Id: not "", Up: true } c ? _cards.Get(c.Id)?.Name ?? "A monster" : "A monster";
        string? text = null;
        var turn = false;
        switch (e["kind"].Str)
        {
            case "turn": text = $"Turn {p["turn"].Int}: {(watch ? Duel.SeatName(p["seat"].Int) : p["seat"].Int == Me ? "yours" : "opponent's")}"; turn = true; break;
            case "summon": text = $"{Who(First(p["key"]))} {p["how"].Str switch { "normal" => "Normal Summoned", "special" => "Special Summoned", "flip" => "Flip Summoned", _ => "summoned" }} {(p["id"].IsText ? Name(p["id"]) : "a card face-down")}"; break;
            case "set": text = $"{Who(First(p["key"]))} Set a card"; break;
            case "chain": text = $"{Who(p["seat"].Int)} activated {Name(p["id"])}"; break;
            case "chain_negated" or "chain_disabled": text = $"Chain Link {p["link"].Int} negated"; break;
            case "attack": text = $"{Fighter(p["from"], p["fromId"])} attacked {(p["to"].IsText ? Fighter(p["to"], p["toId"]) : "directly")}"; break;
            case "damage": text = $"{Who(p["seat"].Int)} took {p["amount"].Int} damage"; break;
            case "recover": text = $"{Who(p["seat"].Int)} gained {p["amount"].Int} LP"; break;
            case "pay": text = $"{Who(p["seat"].Int)} paid {p["amount"].Int} LP"; break;
            case "draw":
                var ids = p["ids"].Where(i => i.IsText).ToList();
                text = $"{Who(p["seat"].Int)} drew {(ids.Count > 0 ? string.Join(", ", ids.Select(Name)) : p["count"].IntOr(p["ids"].Count))}";
                break;
            case "move":
                if (At.Read(p["from"].Str) is not { } a || At.Read(p["to"].Str) is not { Under: < 0 } z) return null;
                string n = Name(p["id"]), N = p["id"].IsText ? n : "A card";
                if (z.Zone == 'H' && a.Zone is 'D' or 'G' or 'R' && z.Zone == 'H') text = $"{Who(z.Seat)} added {n} to the hand";
                else if (z.Zone == 'G' && a.Zone != 'G') text = (p["reason"].Int & 1) != 0 ? $"{N} was destroyed" : a.Zone == 'D' ? $"{Who(a.Seat)} sent {n} from the Deck to the GY" : null;
                else if (z.Zone == 'R' && a.Zone != 'R') text = $"{N} was banished";
                break;
            case "declared": text = $"{Who(p["seat"].Int)} declared {p["text"].Str}"; break;
            case "coin": text = $"{Who(p["seat"].Int)} tossed {string.Join(", ", p["results"].Select(r => r.Bool || r.Int == 1 ? "Heads" : "Tails"))}"; break;
            case "dice": text = $"{Who(p["seat"].Int)} rolled {string.Join(", ", p["results"].Select(r => r.Int))}"; break;
            case "win": text = p["seat"].IsNumber ? $"{Who(p["seat"].Int)} won" : "Draw"; break;
        }
        return text is null ? null : new(e["seq"].Long, text, turn);
    }
}

/// <summary>Coins and dice over the table for a moment.</summary>
static class Rolls
{
    public static void Show(DuelScreen duel, J e, int side)
    {
        var coin = e["kind"].Str == "coin";
        var row = Ui.Row(10);
        foreach (var r in e["payload"]["results"])
        {
            var text = coin ? r.Bool || r.Int == 1 ? "Heads" : "Tails" : r.Int.ToString();
            row.AddChild(new PanelContainer { CustomMinimumSize = new(coin ? 76 : 48, 48) }.Do(p => p.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Pn, Look.Gold, 8, 6))).With(Ui.Text(text, Look.GoldHi, coin ? 15 : 24, 800).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center)));
        }
        duel.Toast(row, side);
    }
}
