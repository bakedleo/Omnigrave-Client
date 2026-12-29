namespace Omnigrave.Games.Ygo;

/// <summary>A place on the board as the server writes it: seat, zone letter, index, and which card under it. "0M2x1" is seat 0, Monster Zone 2, the second material.</summary>
public readonly record struct At(int Seat, char Zone, int Index, int Under = -1)
{
    public static At? Read(string? key)
    {
        if (key is not { Length: > 2 } || !char.IsAsciiDigit(key[0]) || !"DHMSGREK".Contains(key[1])) return null;
        var x = key.IndexOf('x');
        return int.TryParse(x < 0 ? key.AsSpan(2) : key.AsSpan(2, x - 2), out var i) && (x < 0 || int.TryParse(key.AsSpan(x + 1), out _)) ? new(key[0] - '0', key[1], i, x < 0 ? -1 : int.Parse(key.AsSpan(x + 1))) : null;
    }
    public string Host => $"{Seat}{Zone}{Index}";
    public override string ToString() => Under < 0 ? Host : $"{Host}x{Under}";
}

/// <summary>A card on the board. Without an id nobody at this seat may know it.</summary>
public sealed class BoardCard
{
    public string Key = "", Id = "";
    public int Position = 10, Link;
    public bool HasStats, Revealed;
    public int Atk, Def, BaseAtk, BaseDef;
    public List<BoardCard> Under = [];
    public List<int> Counters = [];

    public bool Up => (Position & 5) != 0;
    /// <summary>In Defense Position. A Set Spell or Trap stands upright.</summary>
    public bool Sideways => Key.Length > 1 && Key[1] == 'M' && (Position & 12) != 0;
    public BoardCard Copy() { var c = (BoardCard)MemberwiseClone(); c.Under = [.. Under.Select(u => u.Copy())]; return c; }

    public static BoardCard? Read(J j)
    {
        if (!j.IsObject) return null;
        var s = j["stats"];
        return new()
        {
            Key = j["key"].Str, Id = j["id"].IsText ? j["id"].Str : "", Position = j["position"].Int, Revealed = j["revealed"].Bool,
            HasStats = s.IsObject, Atk = s["atk"].Int, Def = s["def"].Int, BaseAtk = s["baseAtk"].Int, BaseDef = s["baseDef"].Int, Link = s["link"].Int,
            Under = [.. j["materials"].Select(Read).OfType<BoardCard>()], Counters = [.. j["counters"].Select(c => c["count"].Int)]
        };
    }
}

public sealed class BoardSide
{
    public int Seat, Life, Deck;
    public List<BoardCard> Hand = [], Grave = [], Banished = [], Extra = [];
    public List<BoardCard?> Monsters = [], Spells = [];
    public BoardCard? Skill;

    public List<BoardCard>? Pile(char zone) => zone switch { 'H' => Hand, 'G' => Grave, 'R' => Banished, 'E' => Extra, _ => null };
    public List<BoardCard?> Row(char zone) => zone == 'M' ? Monsters : Spells;
    public BoardSide Copy() => new()
    {
        Seat = Seat, Life = Life, Deck = Deck, Skill = Skill?.Copy(), Hand = [.. Hand.Select(c => c.Copy())], Grave = [.. Grave.Select(c => c.Copy())], Banished = [.. Banished.Select(c => c.Copy())], Extra = [.. Extra.Select(c => c.Copy())],
        Monsters = [.. Monsters.Select(c => c?.Copy())], Spells = [.. Spells.Select(c => c?.Copy())]
    };
}

public sealed record ChainLink(int Link, string Key, string Id, int Seat, string Text);

/// <summary>What the server says stands on the table, for this seat.</summary>
public sealed class Board
{
    public string Format = "";
    public int Columns = 5, StartLife = 8000;
    public bool ExtraZones = true, PendulumZones = true, Main2 = true, Standby = true;
    public BoardSide[] Sides = [];
    public List<ChainLink> Chain = [];
    /// <summary>Who attacks, and what; empty for the player.</summary>
    public (string From, string To)? Attack;
    public HashSet<string> Closed = [];
    /// <summary>What the open question is called, the card it is about, and the monster that is choosing its target.</summary>
    public string Title = "", About = "", Attacker = "";
    public bool Asking;
    /// <summary>What is left in this seat's own Main Deck, sorted. Null when it may not look.</summary>
    public List<string>? DeckLeft;

    public int First => Columns == 3 ? 1 : 0;

    public static Board Read(J j) => new()
    {
        Format = j["format"].Str, Columns = j["columns"].IntOr(5), StartLife = j["startLp"].IntOr(8000),
        ExtraZones = !j.Has("extraZones") || j["extraZones"].Bool, PendulumZones = !j.Has("pendulumZones") || j["pendulumZones"].Bool, Main2 = !j.Has("main2") || j["main2"].Bool, Standby = !j.Has("standby") || j["standby"].Bool,
        Sides = [.. j["sides"].Select(s => new BoardSide
        {
            Seat = s["seat"].Int, Life = s["lp"].Int, Deck = s["deck"].Int, Skill = BoardCard.Read(s["skill"]),
            Hand = [.. s["hand"].Select(BoardCard.Read).OfType<BoardCard>()], Grave = [.. s["grave"].Select(BoardCard.Read).OfType<BoardCard>()], Banished = [.. s["banished"].Select(BoardCard.Read).OfType<BoardCard>()], Extra = [.. s["extra"].Select(BoardCard.Read).OfType<BoardCard>()],
            Monsters = [.. s["monsters"].Select(BoardCard.Read)], Spells = [.. s["spells"].Select(BoardCard.Read)]
        }).OrderBy(s => s.Seat)],
        Chain = [.. j["chain"].Select(c => new ChainLink(c["link"].Int, c["key"].Str, c["id"].Str, c["seat"].Int, c["text"].Str))],
        Attack = j["attack"].IsObject ? (j["attack"]["from"].Str, j["attack"]["to"].IsText ? j["attack"]["to"].Str : "") : null,
        Closed = [.. j["disabledZones"].Strings], Asking = j["asking"].IsObject, Title = j["asking"]["title"].Str,
        About = j["asking"]["about"].IsText ? j["asking"]["about"].Str : "", Attacker = j["asking"]["attacker"].IsText ? j["asking"]["attacker"].Str : "",
        DeckLeft = j["deckLeft"].IsList ? j["deckLeft"].Strings : null
    };

    public Board Copy()
    {
        var b = (Board)MemberwiseClone();
        b.Sides = [.. Sides.Select(s => s.Copy())];
        b.Chain = [.. Chain];
        b.Asking = false; b.Title = b.About = b.Attacker = "";
        return b;
    }

    public BoardCard? Find(string key)
    {
        if (At.Read(key) is not { } k || k.Seat >= Sides.Length) return null;
        var s = Sides[k.Seat];
        if (k.Zone == 'K') return s.Skill;
        var c = k.Zone == 'D' ? null : s.Pile(k.Zone) is { } pile ? pile.ElementAtOrDefault(k.Index) : s.Row(k.Zone).ElementAtOrDefault(k.Index);
        return k.Under < 0 ? c : c?.Under.ElementAtOrDefault(k.Under);
    }
}

/// <summary>Reads what happened: boards in between, the ways of the cards, and the words of the log.</summary>
public static class Story
{
    static string Text(J j) => j.IsText ? j.Str : "";

    /// <summary>A private event says what this seat may know of the public one before it, and takes its place.</summary>
    public static List<J> Own(List<J> got)
    {
        var all = new List<J>();
        foreach (var e in got)
        {
            var kind = e["kind"].Str;
            if (!kind.EndsWith("_seen")) { all.Add(e); continue; }
            kind = kind[..^5];
            if (all.Count > 0 && all[^1]["kind"].Str == kind) all.RemoveAt(all.Count - 1);
            all.Add(J.Of(new Body { ["seq"] = e["seq"].Long, ["kind"] = kind, ["payload"] = e["payload"] }));
        }
        return all;
    }

    // ---- boards in between ----
    static void Number(List<BoardCard> cards, int seat, char zone) { for (var i = 0; i < cards.Count; i++) cards[i].Key = $"{seat}{zone}{i}"; }
    static void Number(BoardCard host) { for (var i = 0; i < host.Under.Count; i++) host.Under[i].Key = $"{host.Key}x{i}"; }

    // Moves one card. False when the board does not hold it as told: then nothing more is made up.
    static bool Carry(Board b, string from, string to, string id, int position)
    {
        At? f = At.Read(from), t = At.Read(to);
        if (from != "" && f is null || to != "" && t is null) return false;
        var card = new BoardCard { Id = id, Position = position };
        if (f is { } a)
        {
            var s = b.Sides[a.Seat];
            if (a.Zone == 'D') s.Deck--;
            else if (s.Pile(a.Zone) is { } pile)
            {
                if (a.Index >= pile.Count) return false;
                card = pile[a.Index]; pile.RemoveAt(a.Index);
                Number(pile, a.Seat, a.Zone);
            }
            else
            {
                var row = s.Row(a.Zone);
                if (row.ElementAtOrDefault(a.Index) is not { } on) return false;
                if (a.Under < 0) { card = on; row[a.Index] = null; }
                else { if (a.Under >= on.Under.Count) return false; card = on.Under[a.Under]; on.Under.RemoveAt(a.Under); Number(on); }
            }
            card.Position = position;
        }
        // The event says who may know it now; its numbers and counters belonged to the place it left.
        if (t is null || f is null || t.Value.Zone != f.Value.Zone) { card.Id = id; card.HasStats = false; card.Counters = []; card.Revealed = false; }
        if (t is not { } z) return true;
        var side = b.Sides[z.Seat];
        if (z.Zone == 'D') { side.Deck++; return true; }
        if (side.Pile(z.Zone) is { } onto) { card.Under = []; onto.Insert(Math.Min(z.Index, onto.Count), card); Number(onto, z.Seat, z.Zone); return true; }
        var into = side.Row(z.Zone);
        if (z.Index >= into.Count) return false;
        if (z.Under >= 0) { if (into[z.Index] is not { } host) return false; card.Under = []; host.Under.Insert(Math.Min(z.Under, host.Under.Count), card); Number(host); return true; }
        if (into[z.Index] is not null) return false;
        card.Key = to; Number(card);
        into[z.Index] = card;
        return true;
    }

    static bool Apply(Board b, J e)
    {
        var p = e["payload"];
        var side = p.Has("seat") ? b.Sides.ElementAtOrDefault(p["seat"].Int) : null;
        switch (e["kind"].Str)
        {
            case "move": return Carry(b, Text(p["from"]), Text(p["to"]), Text(p["id"]), p["position"].Int);
            case "draw":
                if (side is null) return false;
                foreach (var id in p["ids"]) { side.Deck--; side.Hand.Add(new() { Id = Text(id) }); }
                Number(side.Hand, side.Seat, 'H');
                return true;
            case "position":
                if (b.Find(p["key"].Str) is not { } c) return false;
                c.Position = p["now"].Int; c.Id = Text(p["id"]);
                return true;
            case "chain": b.Chain.Add(new(p["link"].Int, p["key"].Str, p["id"].Str, p["seat"].Int, p["text"].Str)); return true;
            case "chain_solved": b.Chain.RemoveAll(l => l.Link == p["link"].Int); return true;
            case "chain_end": b.Chain.Clear(); return true;
            case "attack": b.Attack = (p["from"].Str, Text(p["to"])); return true;
            case "attack_stopped": b.Attack = null; return true;
            case "damage_step": if (!p["start"].Bool) b.Attack = null; return true;
            case "damage" or "recover" or "pay" or "lp": if (side is not null) side.Life = p["lp"].Int; return true;
            // Other cards lie at the same places afterwards.
            case "swap": return false;
            case "shuffle": return p["zone"].Str == "deck" || p["zone"].Str == "hand" && !p["ids"].IsList;
            default: return true;
        }
    }

    /// <summary>
    /// A view comes once for each answer. When nobody was asked in between, an activated card would fly straight on to the Graveyard, and an
    /// attack only show its result. So each link of a chain, each attack and each link resolved gets a board of its own. The last is always `after`.
    /// </summary>
    public static List<(object, List<J>)> Steps(Board before, List<J> news, Board after)
    {
        var all = new List<(object, List<J>)>();
        var b = before.Copy();
        var from = 0;
        bool Later(int i, params string[] kinds) => news.Skip(i + 1).Any(e => kinds.Contains(e["kind"].Str));
        for (var i = 0; i < news.Count; i++)
        {
            if (!Apply(b, news[i])) break;
            var stop = news[i]["kind"].Str switch
            {
                "chain" => Later(i, "chain_solved"),
                "attack" => Later(i, "battle", "damage_step", "attack_stopped"),
                // A monster turned up by an attack lies there before it is struck.
                "position" => b.Attack is not null && Later(i, "battle"),
                "battle" => true,
                "chain_solved" => b.Chain.Count > 0,
                _ => false
            };
            if (!stop) continue;
            all.Add((b.Copy(), news.GetRange(from, i + 1 - from)));
            from = i + 1;
        }
        all.Add((after, news.GetRange(from, news.Count - from)));
        return all;
    }

    // ---- the ways of the cards ----
    /// <summary>The key the table draws a place under: field cards and materials their own, a pile's cards their pile, a hidden hand its backs.</summary>
    public static string Drawn(string key, Board b, int me, bool watching)
    {
        if (At.Read(key) is not { } k || k.Seat >= b.Sides.Length) return "";
        var s = b.Sides[k.Seat];
        if (k.Under >= 0) return key;
        return k.Zone switch
        {
            'M' or 'S' or 'K' => key,
            'H' => k.Seat == me && !watching || s.Hand.ElementAtOrDefault(k.Index) is { Id: not "", Revealed: true } ? key : $"back-{k.Seat}-{k.Index}",
            'G' => $"{k.Seat}-grave", 'R' => $"{k.Seat}-banished", 'D' => $"{k.Seat}-deck",
            'E' => s.Extra.Any(c => c.Key == key && c.Up) ? $"{k.Seat}-extraup" : $"{k.Seat}-extra",
            _ => ""
        };
    }

    sealed class Walker { public string From = "", To = ""; public bool Went; }

    /// <summary>
    /// The way each card took from one board to the next. Hand and material keys are places that shift with every card that comes or goes, so
    /// each card is followed through all events. One that only passes over a place makes a single move.
    /// </summary>
    public static List<Tables.Move> Ways(List<J> news, Board before, Board after, int me, bool watching)
    {
        var went = new List<Walker>();
        var rows = new Dictionary<string, List<Walker>>();
        var places = new Dictionary<string, Walker>();
        Walker New(string key) => new() { From = Drawn(key, before, me, watching) };
        foreach (var s in before.Sides)
        {
            rows[$"{s.Seat}H"] = [.. s.Hand.Select(c => New(c.Key))];
            foreach (var c in s.Monsters.Concat(s.Spells).OfType<BoardCard>())
            {
                places[c.Key] = New(c.Key);
                if (c.Under.Count > 0) rows[c.Key] = [.. c.Under.Select(u => New(u.Key))];
            }
        }
        (string Row, int I)? RowOf(string key) => At.Read(key) is not { } k ? null : k.Under >= 0 ? (k.Host, k.Under) : k.Zone == 'H' ? ($"{k.Seat}H", k.Index) : null;
        Walker Take(string key)
        {
            if (RowOf(key) is { } r) { if (rows.GetValueOrDefault(r.Row) is { } row && r.I < row.Count) { var w = row[r.I]; row.RemoveAt(r.I); return w; } return New(key); }
            return places.Remove(key, out var on) ? on : New(key);
        }
        void Put(Walker w, string key)
        {
            var single = At.Read(key) is { Under: < 0, Zone: 'M' or 'S' };
            var r = RowOf(key);
            if (!w.Went && w.From != "") { w.Went = true; went.Add(w); }
            w.To = r is not null || single ? key : Drawn(key, after, me, watching);
            if (single) places[key] = w;
            if (r is not { } at) return;
            if (!rows.TryGetValue(at.Row, out var row)) rows[at.Row] = row = [];
            row.Insert(Math.Min(at.I, row.Count), w);
        }
        foreach (var e in news)
        {
            var p = e["payload"];
            switch (e["kind"].Str)
            {
                case "draw":
                    var hand = $"{p["seat"].Int}H";
                    foreach (var _ in p["ids"]) Put(new() { From = $"{p["seat"].Int}-deck" }, hand + (rows.GetValueOrDefault(hand)?.Count ?? 0));
                    break;
                case "swap": { Walker a = Take(p["a"].Str), b = Take(p["b"].Str); Put(a, p["b"].Str); Put(b, p["a"].Str); break; }
                case "move":
                    string from = Text(p["from"]), to = Text(p["to"]);
                    var w = from == "" ? new Walker() : Take(from);
                    var under = from != "" && At.Read(from) is { Under: < 0 } ? rows.GetValueOrDefault(from) : null;
                    if (to == "") { w.To = ""; break; }
                    Put(w, to);
                    // What lies under a card goes along with it.
                    if (under is not null && from[1] != 'H' && from != to) { rows.Remove(from); rows[to] = under; foreach (var u in under) if (!u.Went) { u.Went = true; went.Add(u); } }
                    break;
            }
        }
        var ways = new List<Tables.Move>();
        foreach (var (row, cards) in rows)
            for (var i = 0; i < cards.Count; i++)
            {
                var w = cards[i];
                var key = Drawn(row.EndsWith('H') ? row + i : $"{row}x{i}", after, me, watching);
                if (w.Went) w.To = key;
                else if (key != "" && w.From != "" && w.From != key) ways.Add(new(w.From, key, true));
            }
        ways.InsertRange(0, went.Where(w => w.To != "" && w.From != w.To).Select(w => new Tables.Move(w.From, w.To)));
        return ways;
    }
}
