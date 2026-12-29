using Godot;
using Omnigrave.Duel;
using Omnigrave.Screens;
using Omnigrave.Tables;
using Answer = Omnigrave.Duel.Option;
using Mine = Omnigrave.Games.KeyForge.Prompt;

namespace Omnigrave.Games.KeyForge;

/// <summary>KeyForge at the table. A step of the duel is a <see cref="Beat"/>.</summary>
sealed class KeyForgeDuel : DuelGame
{
    const string Blank = "keyforge/back/blank";
    Catalog _cards = null!;
    J _skin;
    Beat S => (Beat)Duel.Board!;
    Board B => S.Board;

    public override async Task Load()
    {
        var (cards, skin) = (Catalog.Load(), KeyForge.Layout.Load());
        await Backs.Load();
        if (Backs.Blank is { } blank) Art.Name(Blank, blank);
        (_cards, _skin) = (await cards, await skin);
    }

    public override string Back => Backs.Blank is null ? "" : Blank;
    readonly HashSet<string> _drawing = [];
    /// <summary>Each deck has its own back, which the app draws. Until it is there, the one without a name.</summary>
    string BackOf(int seat)
    {
        var s = B.Sides[seat];
        if (s.DeckName == "") return "";
        string[] houses = [.. s.Houses];
        var path = Backs.PathOf(s.DeckName, houses);
        if (Backs.Had(s.DeckName, houses) is not null) return path;
        if (_drawing.Add(path)) Draw();
        return "";
        async void Draw() { try { if (await Backs.Get(s.DeckName, houses) is not null && GodotObject.IsInstanceValid(Duel)) Duel.Change(); } catch (ApiError) { } }
    }

    // ---- boards ----
    public override object Read(J board) => new Beat { Board = Board.Read(board), Last = true };
    public override List<J> Events(List<J> got) => [.. Event.Own(got).Select(e => e.Raw)];
    public override List<(object Board, List<J> News)> Steps(object before, List<J> news, object after) =>
        [.. Playback.Of(((Beat)before).Board, [.. news.Select(Event.Read)], ((Beat)after).Board, Me, !Duel.Watching).Select(b => ((object)b, b.Events.Select(e => e.Raw).ToList()))];
    public override float Takes(List<J> news, Laid laid) => Math.Max(S.Ms, base.Takes(news, laid));

    // Where the prophecies and the Archon Power lie is a matter of the decks.
    public override string Kind(object board) { var b = ((Beat)board).Board; return $"{b.Sides.Max(s => s.Prophecies.Count)} {b.Sides.Any(s => s.Power is not null)}"; }
    J _table;
    public override TableLayout Layout(object board, string form) => new(_table = KeyForge.Layout.For(_skin, ((Beat)board).Board), form);

    // The turn goes on with the steps, not with the view that brought them.
    object? _clocked;
    int _turn, _seat = -1;
    string _step = "";
    public override int Turn => _turn;
    public override int TurnSeat => _turn < 1 ? -1 : _seat;
    void Clock()
    {
        if (_clocked == Duel.Board) return;
        _clocked = Duel.Board;
        if (S.Last) { (_turn, _seat, _step) = (Duel.View["turn"].Int, Duel.View["turnSeat"].IntOr(-1), Duel.View["phase"].Str); return; }
        foreach (var e in S.Events)
            if (e.Kind == "turn") (_turn, _seat, _step) = (e.Data["turn"].Int, e.Data["seat"].Int, "forge");
            else if (e.Kind == "step") _step = e.Data["step"].Str;
    }

    // ---- what can be done now ----
    Mine? _ask;
    object? _for, _on;
    Dictionary<string, List<Option>> _targets = [];
    Dictionary<string, List<(Option Option, Drop At)>> _plays = [];
    Dictionary<string, TableCard> _byKey = [];
    HashSet<string> _live = [], _effect = [];
    OnTable _laid = new();

    void Sort()
    {
        if (_for == Prompt && _on == Duel.Board) return;
        if (_on != Duel.Board) _byKey = B.ByKey();
        (_for, _on) = (Prompt, Duel.Board);
        _ask = Prompt is { } p ? Mine.Read(p.Body) : null;
        _targets = _ask?.ByCard ?? [];
        _live = [.. _targets.Keys];
        _plays = _ask is { Menu: true } ? _ask.HandPlays(B, Me) : [];
    }
    /// <summary>What a card offers, in the order of its menu. A prophecy card has two sides.</summary>
    List<Option> Offers(string key) => [.. B.ProphecySides(key).SelectMany(k => _targets.GetValueOrDefault(k) ?? []).OrderBy(o => o.Rank)];
    void Choose(Option o) { if (Prompt?.Options.Find(x => x.Id == o.Id) is { } a) Duel.Choose(a); }

    static Spot Of(Drop d) => d.Zone == "table" ? Spot.Table : d.On != "" ? new("", 0, 1, d.On) : new(d.Zone, d.Index);
    // Three houses with their signs.
    public override float AskRoom => 116;
    public override Dictionary<string, List<Spot>>? Drops() { Sort(); return _plays.ToDictionary(p => p.Key, p => p.Value.Select(x => Of(x.At)).Distinct().ToList()); }

    // ---- the table ----
    public override Laid Lay(object board, object? before, List<J> news)
    {
        Clock();
        Sort();
        var hint = S.Hint.Concat(_effect).ToHashSet();
        if (_ask is not null && B.About != "") hint.Add(B.About);
        HashSet<string> picked = [.. _live.Where(Duel.IsPicked)];
        _laid = OnTable.Of(B, Me, _cards, _live, picked, hint, Duel.Watching, BackOf);
        var pieces = _laid.Pieces;
        if (_ask is not null && !B.Fights.None)
        {
            var ends = B.Fights.ToDictionary(f => f["key"].Str, Ending);
            pieces = [.. pieces.Select(p => ends.TryGetValue(p.Key, out var e) ? p with { Note = e.Text, NoteTone = e.Tone } : p)];
        }
        var laid = new Laid
        {
            Pieces = pieces, Open = [.. (_ask?.Places(B.Sides[Me].Creatures.Count) ?? []).Select(p => new Spot("battleline", p.Index))],
            Names = [.. KeyForge.Layout.Written(_table, B, Me).Select(n => new ZoneName(n.Zone, n.Mine ? 1 : -1, n.Text, n.Index))],
        };
        if (before is null) return laid;
        laid.Moves = [.. S.Travel.Select(t => new Move(t.From, t.To))];
        laid.Blows = [.. S.Strikes.Select(s => new Blow(s.From, s.To == "" ? null : s.To))];
        laid.Effects = [.. Seen(((Beat)before).Board)];
        return laid;
    }

    static (string Text, int Tone) Ending(J f) => (f["kills"].Bool, f["dies"].Bool, f["damage"].Int) switch
    {
        (true, true, _) => ("Both Destroyed", 0), (true, _, _) => ("Win", 1), (_, true, _) => ("Lose", -1), (_, _, > 0 and var n) => ($"{n} Damage", 0), _ => ("No Damage", 0),
    };

    int SideOf(J seat) => seat.Int == Me ? 1 : -1;
    // Told before the card leaves: what is destroyed goes differently from what is only put away.
    readonly HashSet<string> _destroyed = [];
    IEnumerable<Fx> Seen(Board old)
    {
        // A card shines in the light of its house.
        Color? Ink(TableCard? c) => Names.Ink(c?.Houses.FirstOrDefault() ?? _cards.Find(c?.Id)?.Houses.FirstOrDefault() ?? "");
        TableCard? In(string key) => B.InPlay(key) ?? old.InPlay(key) ?? _byKey.GetValueOrDefault(key);
        int Whose(string key) => old.InPlay(key) is { Owner: int o } ? o == Me ? 1 : -1 : 0;
        // Where a pile shows on the table, for what flies there.
        string? Pile(J p) => p["to"].Str is "discard" or "purged" or "archives" or "deck" ? $"{p["seat"].Int}-{p["to"].Str}" : null;
        foreach (var e in S.Events) if (e.Kind == "destroyed") _destroyed.Add(e.Data["key"].Str);
        foreach (var e in S.Events)
        {
            var p = e.Data;
            string key = p["key"].Str, from = p["fromKey"].Str, to = p["to"].Str;
            var left = p["from"].Str == "play";
            switch (e.Kind)
            {
                case "move" when to == "purged": yield return new("banish", from, Pile(p), SideOf(p["seat"]), Tint: Ink(old.InPlay(from))); break;
                case "move" when left && _destroyed.Remove(from): yield return new("destroy", from, Pile(p), SideOf(p["seat"]), Tint: Ink(old.InPlay(from))); break;
                case "move" when left && to == "hand": yield return new("return", from, Pile(p), SideOf(p["seat"])); break;
                case "move" when left && to is "discard" or "archives" or "deck": yield return new("send", from, Pile(p), SideOf(p["seat"])); break;
                case "move" when to == "play" && !left && p["card"].IsObject:
                    var came = key.Length > 0 ? key : p["card"]["key"].Str;
                    yield return new(p["card"]["type"].Str.Contains("Creature") ? "summon" : "play", came, null, SideOf(p["seat"]), How: "normal", Tint: Ink(In(came)));
                    break;
                case "move" when p["reason"].Str == "draw": yield return new("draw", null, null, SideOf(p["seat"]), 1); break;
                case "action" or "trigger" or "flip" or "prophecy": yield return new("activate", key, null, Whose(key), Tint: Ink(In(key))); break;
                case "reap": yield return new("gain", key, null, Whose(key), Tint: Look.Felt("gold2")); break;
                case "fight": yield return new("attack", p["from"].Str, p["to"].Str, Whose(p["from"].Str), Tint: Ink(In(p["from"].Str))); break;
                case "stun" or "enrage": yield return new("stun", key, null, Whose(key)); break;
                case "ward": yield return new("ward", key, null, Whose(key)); break;
                case "heal": yield return new("boost", key, null, Whose(key), Kin: "life"); break;
                case "counter" when p["counter"].Str == "power": yield return new(p["amount"].Int < 0 ? "weaken" : "boost", key, null, Whose(key)); break;
                case "turn": yield return new("turn", null, null, SideOf(p["seat"]), p["turn"].Int); break;
                case "forge": yield return new("forge", null, null, SideOf(p["seat"]), Tint: KeyForge.Plate.Ink(key.ToLowerInvariant())); break;
            }
        }
    }

    public override void Shown(object board, object? before, List<J> news)
    {
        if (before is not null && Settings.Motion && S.Gems.Count > 0) _gems?.Fly(S.Gems);
        if (Duel.Viewed is null && !Duel.Watching && B.Sides[Me].Hand.FirstOrDefault() is { Id: not "" } c) See(c);
    }

    AemberFlight? _gems;
    public override Control? Over() => _gems = new AemberFlight(key => key == "" ? null
        : key.StartsWith("pool") ? _plates.GetValueOrDefault(key[4] - '0') is { } p && GodotObject.IsInstanceValid(p) && p.IsInsideTree() ? p.Pool.GetGlobalRect().Position + new Vector2(12, p.Pool.Size.Y / 2) : null
        : Duel.Table?.Anchor(key)?.GetCenter());

    void See(TableCard c) => Duel.Show(c, _cards.NameOf(c));
    public override object? LookAt(string key) => _laid.Cards.GetValueOrDefault(key) is { Id: not "" } c ? c : _byKey.GetValueOrDefault(key) is { Id: not "" } d ? d : null;

    public override void Pick(string key, Vector2 at)
    {
        Sort();
        if (_laid.Piles.TryGetValue(key, out var pile)) { Duel.OpenPile(pile.Seat, pile.Pile); return; }
        if (LookAt(key) is TableCard c) See(c);
        if (_ask is null || Offers(key) is not [var first, ..]) return;
        if (_ask.Menu) Duel.OpenMenu(key, at); else Choose(first);
    }
    public override void Place(Spot spot) { Sort(); foreach (var (i, o) in _ask?.Places(B.Sides[Me].Creatures.Count) ?? []) if (i == spot.Index) { Choose(o); return; } }

    /// <summary>Where the card that is being played was let go: that answers the next question.</summary>
    Drop? _dropped;
    public override bool Drop(string key, Spot on, Vector2 at)
    {
        Sort();
        var can = (_plays.GetValueOrDefault(key) ?? []).Where(p => p.At.On != "" ? p.At.On == on.On : Of(p.At) == on).ToList();
        if (can.Count == 0 || Prompt is not { } p) return false;
        _dropped = can[0].At;
        if (can.Count == 1) Choose(can[0].Option); else Duel.OpenMenu(key, at, [.. p.Options.Where(o => can.Any(c => c.Option.Id == o.Id))]);
        return true;
    }

    // ---- questions ----
    public override bool Asked(Omnigrave.Duel.Prompt prompt)
    {
        Sort();
        var drop = _dropped;
        _dropped = null;
        _typed = "";
        if (drop is { } at && _ask is { Menu: false, Max: 1 } && _ask.Follows(at, B.Sides[Me].Creatures.Count) is { } next) { Choose(next); return true; }
        if (B.About != "" && _byKey.GetValueOrDefault(B.About) is { Id: not "" } about) See(about);
        return false;
    }
    public override void Lost() { _dropped = null; _effect.Clear(); foreach (var p in _plates.Values) if (p is not null && GodotObject.IsInstanceValid(p)) p.Forget(); }

    string About => _byKey.GetValueOrDefault(B.About) is { } c ? _cards.NameOf(c) : "";
    public override bool Quiet { get { Sort(); return _ask is { Menu: true } && !_ask.Buttons.Any(); } }
    public override bool Busy => Duel.Board is not null && !Duel.Watching && _seat == Me && _turn > 0;
    public override void Question(VBoxContainer box)
    {
        Sort();
        box.AddChild(new Question(B, _ask!, Duel.Picks, About, Duel.Form, Choose, () => Duel.Send()));
        // One card or none, and nothing that says so.
        if (_ask is { Max: 1, Min: 0 } && _ask.Buttons.All(o => o.Kind is not ("cancel" or "done" or "none"))) box.AddChild(Ui.Button("Cancel", () => Duel.Send()));
    }

    string _typed = "";
    static string PictureOf(Card? c, string size = "full") => c is null or { Image: "" } ? "" : DeckArt.CardPath(Catalog.Game, c.Image, size);
    Func<Control>? Face(TableCard? c, int seat) => c is { Id: not "" } ? null : () => new CardArt(BackOf(c?.Owner ?? seat) is { Length: > 0 } b ? b : Back);

    public override Control? Window()
    {
        Sort();
        if (_ask is not { } p || Prompt is not { } asked) return null;
        var title = B.Title == "" ? p.Naming ? "Name a Card" : "Choose" : B.Title;
        // The card that asks is often in the title already.
        var about = title.StartsWith(About, StringComparison.OrdinalIgnoreCase) ? "" : About;
        if (p.Naming) return Duel.Choose(title, about, [], [], false, new NamePicker(p, Choose, id => Duel.Show(new TableCard { Id = id }, _cards.NameOf(id)), _cards, _typed, t => _typed = t));
        var order = p.Kind == "order";
        if (_live.Count == 0 || !order && (p.Menu || _live.All(OnTheTable))) return null;
        return Duel.Choose(title, about, [.. p.Options.Where(o => o.OnCard).Select(o =>
        {
            var c = _byKey.GetValueOrDefault(o.Target);
            var name = c is null ? o.Label : _cards.NameOf(c) is { Length: > 0 } n ? n : o.Label;
            return new Choice(asked.Options.Find(x => x.Id == o.Id)!, PictureOf(_cards.Find(c?.Id)), order && !o.Label.StartsWith(name) ? $"{name}\n{o.Label}" : order ? o.Label : name, order ? "" : B.PlaceOf(o.Target, Me), Face(c, Me), o.Target);
        })], [.. p.Buttons.Select(b => asked.Options.Find(x => x.Id == b.Id)!)], p is { Max: 1, Min: 0 } && !p.Buttons.Any(), tall: 168);
    }
    /// <summary>In play, or in this seat's own hand: chosen on the table itself.</summary>
    bool OnTheTable(string key) => B.Sides[Me].Hand.Any(c => c.Key == key) || B.Sides.Any(s => s.Creatures.Concat(s.Artifacts).Any(c => c.Key == key || c.Upgrades.Any(u => u.Key == key)) || s.ProphecyCards().Any(c => c.Up.Key == key));

    // ---- piles ----
    static string _sort = "order";
    public override Control? Pile(OpenPile open)
    {
        Sort();
        var cards = B.Pile(Duel.Watching ? -1 : Me, open.Seat, open.Pile);
        if (cards.Count == 0) return null;
        var ordered = Board.Ordered(open.Pile);
        var own = InPlay.Sorts(_cards);
        var sort = !ordered && _sort == "order" ? "name" : _sort;
        if (sort != "order") { var by = own.First(s => s.Id == sort); cards = [.. cards.OrderBy(by.By).ThenBy(own[0].By)]; }
        List<(string, string)> sorts = [.. own.Select(s => (s.Id, s.Name))];
        if (ordered) sorts.Insert(0, ("order", "Newest"));
        var owner = Duel.Watching ? Duel.SeatName(open.Seat) + " ·" : open.Seat == Me ? "Your" : "Opponent's";
        // The own deck is only looked at.
        bool Live(TableCard c) => open.Pile != "deck" && _live.Contains(c.Key);
        return Duel.PileWindow($"{owner} {Board.Piles.First(p => p.Id == open.Pile).Name}",
            [.. cards.Select(c => (c.Key, PictureOf(_cards.Find(c.Id)), _cards.NameOf(c), Live(c), open.Pile != "deck" && Duel.IsPicked(c.Key), Face(c, open.Seat)))],
            sorts, sort, s => { _sort = s; Duel.Change(); }, (key, at) => { if (open.Pile != "deck" && key != "") { Pick(key, at); Duel.Change(); } }, i => { if (cards[i].Id != "") See(cards[i]); });
    }

    // ---- the card menu ----
    public override string MenuName(string key) => Offers(key) is [{ Kind: "prophecy" }, ..] ? "Make Active" : _cards.NameOf(_byKey.GetValueOrDefault(key));
    public override IEnumerable<Control> Menu(string key)
    {
        var only = Duel.Focus?.Options;
        foreach (var o in Offers(key).Where(o => only is null || only.Any(x => x.Id == o.Id)))
        {
            var side = o.Kind == "prophecy" ? _byKey.GetValueOrDefault(o.Target) : null;
            var b = Duel.MenuLine(side is null ? o.Verb : _cards.NameOf(side), () => { if (only is null) _dropped = null; Choose(o); }, o.Icon.StartsWith('*') ? null : o.Icon);
            if (o.Icon.StartsWith('*')) b.Icon = Symbols.Get(o.Icon[1..], 16);
            if (side is not null) b.MouseEntered += () => See(side);
            yield return b;
        }
    }

    // ---- plates and phases ----
    // A phone's replay has no plates, so the æmber is said here as well.
    public override string Score => Duel.Board is null ? "" : (Duel.Form is "tall" or "low" ? $"{B.Sides[Me].Aember}-{B.Sides[1 - Me].Aember} Æmber · " : "") + $"{B.Sides[Me].Keys.Count}-{B.Sides[1 - Me].Keys.Count} Keys";
    readonly Dictionary<int, Plate> _plates = [];
    public override Control? OwnPlate(int seat, bool flat, bool away, string time, bool runs)
    {
        if (Duel.Board is null) return null;
        if (!_plates.TryGetValue(seat, out var plate) || !GodotObject.IsInstanceValid(plate) || !plate.IsInsideTree())
        {
            _plates[seat] = plate = new Plate(flat, Duel.Form == "tall", Duel.Form == "tall" && App.Clear.Size.X >= 600);
            plate.Looked += id => Duel.Show(new TableCard { Id = id }, _cards.NameOf(id));
        }
        plate.Show(B.Sides[seat], B, Duel.SeatName(seat), away, time, runs, Duel.TurnSeat == seat, Duel.TurnSeat == seat ? B.House : "", Settings.Motion ? AemberFlight.Landing(S.Gems, seat) : 0);
        return plate;
    }

    static readonly (string Id, string Name, string Icon)[] Steps_ = [("forge", "Forge", "key"), ("house", "House", "home"), ("main", "Main", "sparkle"), ("ready", "Ready", "undo"), ("draw", "Draw", "hand")];
    public override List<Phase> Phases() => Duel.Board is null ? [] : [.. Steps_.Select(s => new Phase(s.Name, s.Icon, _step == s.Id && Duel.Over is null))];
    public override Action? EndTurn { get { if (Duel.Board is null) return null; Sort(); return _ask?.End is { } end && Prompt?.Options.Find(o => o.Id == end.Id) is { } o ? () => Duel.Confirmed(Settings.ConfirmPhase, "End Your Turn?", "End Turn", o) : null; } }

    // ---- the rail ----
    public override bool Sides => false;
    public override bool LogInRail => true;
    public override float PlateWide(float w) => Math.Clamp(w * .16f, 218, 240);
    public override float RailWide(float w) => Math.Clamp(w * .175f, App.Touch ? 266 : 248, 340);
    public override Control? Section()
    {
        if (Duel.Board is null || B.Effects.Count == 0) return null;
        var list = Ui.Col(0);
        foreach (var (id, house, name, on) in B.Effects)
        {
            var row = Ui.Item(Ui.Text(string.Join(" · ", new[] { _cards.NameOf(id) is { Length: > 0 } n ? n : "Card", house == "" ? "" : Names.House(house), name }.Where(x => x != "")), null, 12, 500, true), () => { }, false, 26);
            row.MouseEntered += () => { _effect = [.. on]; Duel.Show(new TableCard { Id = id }, _cards.NameOf(id)); Duel.Mark(); };
            row.MouseExited += () => { _effect = []; Duel.Mark(); };
            list.AddChild(row);
        }
        var scroll = Ui.Scroll(list);
        scroll.CustomMinimumSize = new(0, Math.Min(B.Effects.Count * 26 + 4, App.It.Size.Y * .16f));
        return Ui.Col(0, Ui.Line(), Ui.Pad(Ui.Row(6, Ui.Title("Effects", 13), Ui.Text($"· {B.Effects.Count}", Look.Text, 13, 600)).High(32), 12, 0), scroll);
    }

    /// <summary>The card whose other side the preview shows.</summary>
    object? _other;
    // The same card as it is now, when it has changed since.
    TableCard? Now(object? look) => look is not TableCard c ? null : c.Key != "" && Duel.Board is not null && LookAt(c.Key) is TableCard now && now.Id == c.Id ? now : c;
    bool Turned(object? look) => _other is not null && _other == look && _cards.Find(Now(look)?.Back) is not null;
    public override void PreviewHead(HBoxContainer row, object? look)
    {
        if (_cards.Find(Now(look)?.Back) is null) return;
        var b = Ui.IconButton("swap", "Other Side", () => { _other = Turned(look) ? null : look; Duel.Change(); }, Step.Small, "Ghost");
        if (Turned(look)) b.AddThemeColorOverride("icon_normal_color", Look.Gold2);
        row.AddChild(b);
    }
    public override string PreviewImage(object? look) => Now(look) is { } c ? PictureOf(_cards.Find(Turned(look) ? c.Back : c.Id)) : "";
    public override void Preview(VBoxContainer box, object? look)
    {
        if (Now(look) is not { } c) return;
        if (PreviewImage(look) is { Length: > 0 } image)
        {
            var tall = Math.Min(Math.Clamp(App.It.Size.Y * .34f, 150, 520), (Duel.RailWide - 32) * 1.4f);
            box.AddChild(new CardArt(image) { Bare = true, CustomMinimumSize = new(tall * 300 / 420, tall), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, Material = CardShape.Of(Catalog.Game).Cut });
        }
        foreach (var part in InPlay.About(c, _cards, Turned(look), DuelScreen.PreviewText switch { "S" => 11, "L" => 15, _ => 13 })) box.AddChild(part);
    }

    // ---- the log ----
    Dictionary<long, Log.Line> _lines = [];
    (long Last, int Count) _told = (-1, 0);
    public override LogLine? Line(J e)
    {
        // A line needs what came before it: names of cards, both ends of a payment.
        var now = (Duel.Log[^1]["seq"].Long, Duel.Log.Count);
        if (now != _told)
        {
            _told = now;
            _lines = Log.Of([.. Duel.Log.Select(Event.Read)], Duel.Watching ? -1 : Me, Duel.SeatName, Duel.Board is null ? [] : B.ByKey().Values).ToDictionary(l => l.Seq);
        }
        return _lines.TryGetValue(e["seq"].Long, out var l) ? new(l.Seq, l.Text, l.Turn) : null;
    }
}
