using Godot;
using Omnigrave.Duel;
using Omnigrave.Screens;
using Omnigrave.Tables;

namespace Omnigrave.Games.Fow;

/// <summary>Force of Will at the shared duel screen: hands <see cref="FowDuel"/> what comes in and shows what it says.</summary>
public sealed partial class FowRules : DuelGame
{
    public FowDuel D { get; private set; } = null!;
    J _skin;
    FowMat? _mat;
    List<Piece> _items = [];
    Dictionary<string, FowSeen> _shown = [];
    Dictionary<string, (int Seat, string Pile)> _piles = [];
    HashSet<string> _live = [];
    List<string> _hint = [];
    readonly Dictionary<long, LogLine> _lines = [];

    static bool Flag(string name, bool normal) => Settings.More.GetValueOrDefault("fow." + name, normal ? "1" : "0") == "1";
    static void Flag(string name, Action then, bool on) { Settings.More["fow." + name] = on ? "1" : "0"; Settings.Save(); then(); }

    public override float RailWide(float w) => Math.Clamp(w * .185f, App.Touch ? 276 : 266, 340);
    public override async Task Load()
    {
        var cards = FowCatalog.Load();
        _skin = await Content.Json("fow", "client/skin.json");
        D = new(await cards)
        {
            Shown = true, AutoPass = () => Flag("autoPass", true), ManualWill = () => Flag("manualWill", false), SeatName = s => Duel.SeatName(s),
            Paused = () => Duel.Focus is not null || Duel.Pile is not null,
            Send = (id, picks, _, auto) =>
            {
                if (GodotObject.IsInstanceValid(Duel) && Prompt?.Id == id) { Mirror(picks); Duel.Send(auto); }
                return Task.CompletedTask;
            }
        };
        D.Changed += () => { if (!GodotObject.IsInstanceValid(Duel)) return; if (D.Asked) Mirror(D.Picks); Duel.Change(); };
    }
    /// <summary>The screen keeps the marked answers too, for its windows and keys.</summary>
    void Mirror(List<int> picks) { if (Duel.Picks.SequenceEqual(picks)) return; var all = picks.ToList(); Duel.Picks.Clear(); Duel.Picks.AddRange(all); }

    public override string Back => FowFaces.Back;
    public override float AskRoom => 96;

    // ---- boards ----
    static List<(string Kind, J Payload)> Told(List<J> news) => [.. news.Select(e => (e["kind"].Str, e["payload"]))];
    public override object Read(J board) => FowBoard.Read(board);
    public override TableLayout Layout(object board, string form)
    {
        var was = _mat;
        _mat = new FowMat(_skin, form);
        _mat.Take(was);
        if (Duel.Table is { } table && table != _table)
        {
            _table = table;
            // Cards of the own field lie where the player puts them.
            table.Slides = key => Duel.Watching || D.Pay is not null ? null : _mat!.Family(key);
            table.Slid += (key, at) => Laid_(_mat!.Let(key, at));
        }
        return _mat;
    }
    TableView? _table;
    int _game;

    public override Laid Lay(object board, object? before, List<J> news)
    {
        var b = (FowBoard)board;
        D.Watching = Duel.Watching;
        D.Person = Duel.RoomState["seats"].FirstOrDefault(s => s["seat"].Int != Me) is { None: false } s && s["bot"].Str == "" && !s["bot"].Bool && !s["isBot"].Bool;
        // Another game uses the keys of its cards anew.
        if (_game != (_game = Duel.View["game"].Int)) _mat!.Forget();
        if (b != D.Board) D.View(b, new(Duel.View["seat"].IntOr(-1), Duel.View["turnSeat"].IntOr(-1), Duel.View["phase"].Str, Duel.View["turn"].Int), before is null);
        // While an answer is on its way, and while passing goes on by itself, the cards that were lit stay as they are.
        var offers = D.Passing ? [] : D.Offers();
        if (D.Asked) _live = [.. offers.Keys];
        var pay = D.Pay;
        _mat!.Paying = pay is not null;
        var was = _items;
        (_items, _shown, _piles) = FowPieces.Of(D.Cards, b, new(Me, Duel.Watching, b.Of(Me).Hand.Count > 0 || !Duel.Watching) { Live = _live, Picked = D.Picked, Hint = _hint, CanCall = D.Call is not null, Pay = pay });
        Arrange();
        if (before is not FowBoard old) return FowPieces.Laid(_items, [], []);
        var told = Told(news);
        var laid = FowPieces.Laid(_items, FowMoves.Plan(was, _items, old, b, FowMoves.Read(told)), FowMoves.Strikes(told, old.Battle));
        laid.Effects = [.. Seen(told, old, b)];
        return laid;
    }

    int Side(int seat) => seat == Me ? 1 : -1;
    static readonly Dictionary<char, Color> Tints = new() { ['L'] = new(1, .93f, .62f), ['F'] = new(1, .46f, .2f), ['W'] = new(.36f, .72f, 1), ['I'] = new(.46f, .95f, .58f), ['D'] = new(.66f, .42f, 1) };
    Color Tint(string id) => D.Cards.Get(id)?.Attribute is { Length: > 0 } a && FowFilters.Attributes.FirstOrDefault(x => a.Contains(x.Id)).Name is { Length: > 0 } name ? Tints.GetValueOrDefault(name == "Wind" ? 'I' : name[0], new(.72f, .72f, .78f)) : new(1, .86f, .5f);

    IEnumerable<Fx> Seen(List<(string Kind, J Payload)> news, FowBoard old, FowBoard now)
    {
        foreach (var key in FowMoves.Awaken(D.Cards, news)) yield return new("awaken", key, null, 0, Tint: now.Find(key) is { } c ? Tint(c.Id) : null);
        for (var i = old.Chase.Count; i < now.Chase.Count; i++) yield return new("activate", now.Chase[i].Card.Key, null, Side(now.Chase[i].Controller), i + 1, Tint: Tint(now.Chase[i].Card.Id));
        var broken = news.Where(e => e.Kind == "destroy").Select(e => e.Payload["card"]["key"].Str).ToHashSet();
        var gone = news.Where(e => e.Payload["fromKey"].Str != "").GroupBy(e => e.Payload["fromKey"].Str).ToDictionary(g => g.Key, g => g.Last().Payload["card"]["key"].Str);
        var drawn = new int[2];
        foreach (var (kind, p) in news)
        {
            var card = p["card"];
            switch (kind)
            {
                case "resolve": yield return new("resolve", card["key"].Str, Tint: Tint(card["id"].Str)); break;
                // Rulers awaken instead, stones only come to lie there.
                case "enter" when now.Field.Find(c => c.Key == card["key"].Str) is { } c && D.Cards.Get(c.Id) is not ({ Stone: true } or { JRuler: true } or { Ruler: true }):
                    yield return new("summon", c.Key, null, Side(c.Controller), How: p["from"].Str is "chase" or "hand" ? "normal" : "special", Tint: Tint(c.Id)); break;
                case "destroy": yield return new("destroy", card["key"].Str, gone.GetValueOrDefault(card["key"].Str) is { } at ? FowMoves.PlaceOf(now, at) : null, Side(p["seat"].Int), Tint: Tint(card["id"].Str)); break;
                case "move" or "discard" when !broken.Contains(FowMoves.Was(p)) && (old.Field.Find(c => c.Key == FowMoves.Was(p)) ?? (p["from"].Str == "field" && FowMoves.Was(p) == "" ? old.Field.Find(c => c.Id == card["id"].Str && now.Field.All(o => o.Key != c.Key)) : null)) is { } c:
                    yield return new(p["to"].Str switch { "removed" => "banish", "hand" or "deck" => "return", _ => "send" }, c.Key, FowMoves.PlaceOf(now, card["key"].Str), Side(c.Controller), Tint: Tint(c.Id)); break;
                case "attack": yield return new("attack", card.Str, p["target"].Str is ['p', ..] or "" ? null : p["target"].Str, now.Find(card.Str) is { } a ? Side(a.Controller) : 0, Tint: now.Find(card.Str) is { } by ? Tint(by.Id) : null); break;
                case "block" when now.Find(card.Str) is { } c: yield return new("ward", c.Key, null, Side(c.Controller), Tint: Tint(c.Id)); break;
                case "life" when p["delta"].Int > 0: yield return new("heal", null, null, Side(p["seat"].Int), p["delta"].Int); break;
                case "draw" when p.Has("seat"): drawn[p["seat"].Int & 1]++; break;
                case "counter" when now.Find(card.Str) is { } c: yield return new(p["counter"].Str.StartsWith('-') != p["n"].IntOr(1) < 0 ? "weaken" : "boost", c.Key, null, Side(c.Controller), Tint: Tint(c.Id)); break;
                case "damage" when p.Has("seat"): yield return new("damage", null, null, Side(p["seat"].Int), p["amount"].Int); break;
                case "turn": yield return new("turn", null, null, Side(p["seat"].Int), p["turn"].Int); break;
            }
        }
        for (var i = 0; i < 2; i++) if (drawn[i] > 0) yield return new("draw", null, null, Side(i), drawn[i]);
        foreach (var s in FowMoves.Fallen(old, now)) yield return new("finish", null, null, Side(s));
    }

    public override void News(List<J> news)
    {
        D.Events(news.Select(e => e["kind"].Str));
        // A line keeps the names its cards had: later the table may not hold them any more.
        foreach (var e in news) if (Write(e) is { } line) _lines[line.Seq] = line;
    }
    public override void Shown(object board, object? before, List<J> news) { if (Duel.Viewed is null && ((FowBoard)board).Of(Me).Rulers.LastOrDefault() is { } ruler) Look(ruler); }

    readonly Dictionary<string, string> _names = [];
    LogLine? Write(J e)
    {
        // Later events only know a card by its key; a replay writes them all before the cards are there.
        if (e["payload"]["card"] is { IsText: false, None: false } c && c["key"].Str != "" && c["name"].Str != "") _names[c["key"].Str] = c["name"].Str;
        return FowWords.Line(e["kind"].Str, e["payload"], Me, Duel.Watching, Duel.SeatName, k => D.CardName(k) is { Length: > 0 } n ? n : _names.GetValueOrDefault(k, "")) is { } l ? new(e["seq"].Long, l.Who + l.Text, e["kind"].Str == "turn") : null;
    }
    public override LogLine? Line(J e) => _lines.GetValueOrDefault(e["seq"].Long) ?? Write(e);

    // ---- questions ----
    public override bool Asked(Prompt p)
    {
        D.Prompt(p.Body);
        // A question about cards of a pile opens it.
        if (D.Asked && D.Kind != "main" && D.Board is { } b && !Windowed)
        {
            var lying = _items.Select(i => i.Key).ToHashSet();
            if (D.Offers().Keys.FirstOrDefault(k => !lying.Contains(k)) is { } key && PileOf(b, key) is { } pile && Duel.Pile != pile) Duel.OpenPile(pile.Seat, pile.Pile);
        }
        return !D.Asked;
    }
    OpenPile? PileOf(FowBoard b, string key)
    {
        foreach (var s in b.Sides)
            foreach (var pile in new[] { "Grave", "Removed", "Runes" }.Concat(s.Areas.Select(a => a.Zone)))
                if (b.Pile(D.Cards, s.Seat, pile).Any(c => c.Key == key)) return new(s.Seat, pile);
        return null;
    }
    public override void Sent() => D.Away();
    public override void Lost() => D?.Lost();

    bool _paused, _undoing;
    public override void Changed()
    {
        if (D?.Board is null) return;
        if (Duel.Over is not null && !D.Over) D.End();
        if (D.Asked) D.Mark(Duel.Picks);
        if (_undoing != Duel.Undoing) { D.Undoing = _undoing = Duel.Undoing; if (_undoing) D.Stop(); else D.Free(); }
        var paused = D.Paused();
        if (_paused && !paused) D.Wait();
        _paused = paused;
    }

    public override bool Quiet => D.Passing || D.MyMain && D.Pay is null && D.Loose.Count == 0;
    public override void Question(VBoxContainer box) { foreach (var c in FowPanels.Question(D, End, Duel.Form is "tall" or "low", Duel.Form == "tall")) box.AddChild(c); }
    public override Control? Passing(bool small) => D?.Board is null ? null : small ? FowPanels.PassingSmall(D) : FowPanels.Passing(D);

    void Confirmed(string text, string yes, FowOption o) => Duel.Confirmed(Settings.ConfirmPhase, text, yes, null!, _ => D.Choose(o));
    void End(FowOption o) => Confirmed("End Turn?", "End Turn", o);
    public override Action? EndTurn => D?.EndTurn is { } o ? () => End(o) : null;
    static readonly (string Id, string Name, string Icon)[] Steps_ = [("draw", "Draw", "hand"), ("recovery", "Recovery", "undo"), ("main", "Main", "sparkle"), ("battle", "Battle", "swords"), ("end", "End", "flag")];
    public override List<Phase> Phases()
    {
        if (D?.Board is not { } b) return [];
        var now = Duel.View["phase"].Str;
        return [.. Steps_.Select(s => new Phase(s.Name, s.Icon, Duel.Over is null && (now == s.Id || b.Battle?.Attacker is not null && s.Id is "main" or "battle" && b.Battle?.Attacker is not null), D.ToPhase(s.Id) is { } o ? () => Confirmed($"Go to {s.Name}?", s.Name, o) : null))];
    }

    // ---- the table ----
    public override Dictionary<string, List<Spot>>? Drops() => D?.Board is null ? null : D.Offers().Keys.Where(k => D.Drops(k).Count > 0).ToDictionary(k => k, _ => new List<Spot> { Spot.Table });

    public override void Pick(string key, Vector2 at)
    {
        var offers = D.Offers();
        // While paying, a press on a pile of stones takes the next one of it that can pay.
        if (D.Kind == "cards" && !offers.ContainsKey(key) && _items.Find(p => p.Key == key) is { Zone: "stone", Side: 1 } stone)
            key = _items.Find(p => p.Zone == "stone" && p.Side == 1 && p.Name == stone.Name && D.Pay?.Spent.Contains(p.Key) != true && offers.ContainsKey(p.Key))?.Key ?? key;
        var card = _shown.TryGetValue(key, out var seen) ? seen.Key : key;
        if (seen is not null) Look(seen);
        if (offers.TryGetValue(card, out var options)) Card(card, options, at);
        else if (Together(card) != "") { _menu = []; Duel.OpenMenu(card, at); }
        else if (key == StoneDeck && D.Call is not null && _piles.ContainsKey(key)) Duel.OpenMenu(key, at);
        else if (_piles.TryGetValue(key, out var pile)) Duel.OpenPile(pile.Seat, pile.Pile);
        else if (key == StoneDeck && D.Call is { } call) D.Choose(call);
    }
    List<FowOption>? _menu;
    void Card(string key, List<FowOption> options, Vector2 at)
    {
        if (options.Count == 1 && options[0].Kind != "standby" && D.Kind != "main") { D.Choose(options[0]); return; }
        _menu = options;
        Duel.OpenMenu(key, at);
    }
    public override bool Drop(string key, Spot on, Vector2 at)
    {
        var options = D.Drops(key);
        if (options.Count == 0) return false;
        if (options.Count == 1) D.Choose(options[0]); else { _menu = options; Duel.OpenMenu(key, at + new Vector2(36, 0)); }
        return true;
    }
    string StoneDeck => Me + "-Stone deck";
    IEnumerable<Control> Stones()
    {
        if (D.Call is { } call) yield return Duel.MenuLine("Call Stone", () => D.Choose(call));
        if (_piles.TryGetValue(StoneDeck, out var pile)) yield return Duel.MenuLine("View Deck", () => { Duel.CloseFocus(); Duel.OpenPile(pile.Seat, pile.Pile); });
    }
    public override string MenuName(string key) => key == StoneDeck ? "Stone Deck" : D.Board?.Find(key)?.Name ?? "Card";
    public override IEnumerable<Control> Menu(string key) => key == StoneDeck ? Stones() : FowPanels.Menu(D, key, _menu ?? [], D.Choose).Concat(StackRow(key));

    // ---- the preview ----
    void Look(FowSeen c) => Duel.Show(c, D.Board?.Pay is not null || D.Board?.Choices.Count > 0 ? null : c.Name);
    public override object? LookAt(string key) => D is null ? null : _shown.TryGetValue(key, out var c) ? c : D.Board is not { } b ? null : b.Shown.Concat(b.Choices).FirstOrDefault(c => c.Key == key);
    /// <summary>The other side of the previewed ruler, while it is turned.</summary>
    (string Id, FowCard Side)? _turned;
    FowCard? SideOf(object? look) => look is not FowSeen s ? null : _turned is { } t && t.Id == s.Id ? t.Side : D.Cards.Get((D.Board?.Now(s) ?? s).Id);
    public override string PreviewImage(object? look) => SideOf(look)?.Image is { Length: > 0 } i ? DeckArt.CardPath("fow", i, "full") : "";
    public override void Preview(VBoxContainer box, object? look)
    {
        if (look is not FowSeen seen) return;
        var side = SideOf(seen);
        var tall = Math.Min(Math.Clamp(App.It.Size.Y * .33f, 150, 460), (Duel.RailWide - 26) / .717f);
        if (PreviewImage(seen) is { Length: > 0 } image) box.AddChild(new CardArt(image) { CustomMinimumSize = new(tall * .717f, tall), StretchMode = TextureRect.StretchModeEnum.Scale, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, Material = CardShape.Of("fow").Cut });
        else if (side is not null) box.AddChild(new FowFace(D.Cards, FowSeen.Of(D.Cards, side.Id, 0), tall));
        foreach (var c in FowPanels.Card(D, seen, _turned is { } t && t.Id == seen.Id ? t.Side : null, f => { _turned = (seen.Id, f); Duel.Change(); }, DuelScreen.PreviewText switch { "S" => 11, "L" => 15, _ => 13 })) box.AddChild(c);
    }

    // ---- panels ----
    public override int Life(int seat) => D?.Board?.Of(seat).Life ?? 0;
    public override int FullLife => 4000;
    public override string LifeName => "LP";
    public override bool Plate(int seat, VBoxContainer box) { if (D?.Board is { } b && FowPanels.Plate(b.Of(seat), pile => Duel.OpenPile(seat, pile)) is { } more) box.AddChild(more); return false; }
    public override int Waiting => D?.Board?.Chase.Count ?? 0;
    public override void Order(VBoxContainer box)
    {
        if (D?.Board is null) return;
        foreach (var row in FowPanels.Order(D, (keys, card, _) => { if (!keys.SequenceEqual(_hint)) { _hint = keys; Duel.Mark(); } if (card is not null) Duel.Show(card, card.Name); })) box.AddChild(row);
    }
    public override void ViewReset() { Flag("manualWill", Duel.Change, false); Flag("autoPass", D.Wait, true); }
    public override IEnumerable<Control> ViewRows() => [
        Ui.Pair("Auto-Pass", Ui.Switch(Flag("autoPass", true), v => Flag("autoPass", D.Wait, v))),
        Ui.Pair("Float Will by Hand", Ui.Switch(Flag("manualWill", false), v => Flag("manualWill", Duel.Change, v)))];

    // ---- windows ----
    bool Windowed => D.Board is { } b && (FowPanels.Secret(D).Count > 0 || b.Shown.Count > 0 && !Duel.Watching);
    public override Control? Window()
    {
        if (D.Board is not { } b || !D.Asked || !Windowed) return null;
        var secret = FowPanels.Secret(D);
        var cards = secret.Count > 0 ? secret.Select(x => (Option: (FowOption?)x.Option, x.Card)).ToList() : [.. b.Shown.Select(c => (D.Options.Find(o => o.Target == c.Key), c))];
        List<Option> own = Prompt!.Options;
        var tall = App.Phone ? 128 : Math.Clamp(App.It.Size.Y * .22f, 128, 230);
        return Duel.Choose(secret.Count > 0 ? "Choose from Your Hand" : D.Title, "", [.. cards.Select(x => new Choice(own.Find(o => o.Id == x.Option?.Id) ?? new(-1, "", "", ""),
            Picture(x.Card), x.Card.Name, "", Look: x.Card.Key))], [.. own.Where(o => o.Target == "" && o.Kind != "card")], D.CanDecline, tall: tall, no: "Decline");
    }
    string Picture(FowSeen c) => D.Cards.Get(c.Id)?.Image is { Length: > 0 } i ? DeckArt.CardPath("fow", i, App.Phone ? "small" : "full") : "";

    static readonly Dictionary<string, string> _sorts = [];
    public override Control? Pile(OpenPile open)
    {
        if (D.Board is not { } b) return null;
        var cards = b.Pile(D.Cards, open.Seat, open.Pile);
        if (cards.Count == 0) return null;
        var ordered = FowBoard.InOrder(open.Pile);
        var sorts = FowPanels.Sorts(D.Cards);
        List<(string, string)> names = [.. ordered ? new[] { ("order", "Newest") } : [], .. sorts.Select(s => (s.Id, s.Name))];
        var sort = _sorts.GetValueOrDefault(open.Pile, ordered ? "order" : "name");
        if (sorts.Find(s => s.Id == sort) is { Of: { } by }) cards = [.. cards.OrderBy(by).ThenBy(c => c.Name)];
        // A deck shows each card once, with its number.
        var many = cards.All(c => c.Key == "") ? cards.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.Count()) : null;
        if (many is not null) cards = [.. cards.DistinctBy(c => c.Id)];
        var (offers, picked) = (D.Passing ? [] : D.Offers(), D.Picked);
        var owner = Duel.Watching ? Duel.SeatName(open.Seat) + " ·" : open.Seat == Me ? "Your" : "Opponent's";
        var title = b.Of(open.Seat).Areas.Find(a => a.Zone == open.Pile)?.Title ?? open.Pile switch { "Grave" => "Graveyard", "Stone deck" => "Stone Deck", var p => p };
        return Duel.PileWindow($"{owner} {title}", [.. cards.Select(c => (c.Key, "", c.Name, c.Key != "" && offers.ContainsKey(c.Key), picked.Contains(c.Key), (Func<Control>?)(() => new FowFace(D.Cards, c with { Rested = false }, App.Phone ? 118 : 142) { Count = many is not null && many[c.Id] > 1 ? "×" + many[c.Id] : "" })))],
            names, sort, s => { _sorts[open.Pile] = s; Duel.Change(); }, (key, at) => { if (offers.TryGetValue(key, out var o)) Card(key, o, at); Duel.Change(); }, i => Look(cards[i]), PileFoot(open, cards));
    }
    /// <summary>Under a pile: the question about its cards, which the window covers on a phone, and its answers without one of them.</summary>
    Control? PileFoot(OpenPile open, List<FowSeen> cards)
    {
        var asks = D.Asked && !D.Passing && D.Kind != "main" && D.Offers() is { } offers && cards.Any(c => c.Key != "" && offers.ContainsKey(c.Key));
        var row = Ui.Row(6, asks && Duel.Form == "tall" ? Ui.Lines(D.Title, Omnigrave.Look.Gold, 13, 600).Grow() : Ui.Space());
        if (asks)
        {
            if (D.Many) { row.AddChild(Ui.Text($"{D.Picks.Count} / {D.Max}", null, 13, 700)); row.AddChild(Ui.Button("OK", D.Confirm, primary: true, size: Step.Small).Do(b => b.Disabled = D.Picks.Count < D.Min)); }
            if (D.CanDecline) row.AddChild(Ui.Button("Decline", D.Decline, size: Step.Small));
            if (D.Options.Find(o => o.Kind == "cancel") is { } cancel) row.AddChild(Ui.Button("Cancel", () => D.Choose(cancel), size: Step.Small));
        }
        else if (open.Pile == "Stone deck" && open.Seat == Me && D.Call is { } call) row.AddChild(Ui.Button("Call Stone", () => D.Choose(call), primary: true, size: Step.Small));
        if (row.GetChildCount() > 1) return row;
        row.Free();
        return null;
    }

    public override bool Close()
    {
        if (Duel.Focus is not null || Duel.Pile is not null) return false;
        if (D.Picks.Count > 0) { D.Mark([]); return true; }
        return false;
    }
    public override bool TakeBack()
    {
        if (D?.Pay is null || !D.Asked || D.Options.Find(o => o.Kind == "cancel") is not { } cancel) return false;
        D.Choose(cancel);
        return true;
    }
    public override bool KeyDown(Key key)
    {
        if (key != Key.Space) return false;
        if (!D.MyMain && Duel.Focus is null && D.Pass is { } pass) D.Choose(pass);
        return true;
    }
}
