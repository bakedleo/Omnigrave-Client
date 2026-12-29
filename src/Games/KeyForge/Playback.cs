namespace Omnigrave.Games.KeyForge;

/// <summary>A piece of æmber on its way. Ends are card keys, pile keys or "pool0" and "pool1"; empty is nowhere.</summary>
readonly record struct Gem(string From, string To, int Amount);

/// <summary>One picture on the way from one board to the next, and how long the table needs to show it (at speed 1).</summary>
sealed class Beat
{
    public required Board Board;
    public List<Event> Events = [];
    public List<(string From, string To)> Travel = [];
    public List<(string From, string To)> Strikes = [];
    public List<Gem> Gems = [];
    public List<string> Hint = [];
    public int Ms;
    /// <summary>The board as the server sent it: turn and phase are those of its view.</summary>
    public bool Last;
}

/// <summary>
/// One view comes for each answer, with everything that happened since the last. The table plays it as beats, each the board as it stood then.
/// The view itself is always the last beat, so a mistake on the way can't leave a wrong table.
/// </summary>
sealed class Playback
{
    /// <summary>How long flying æmber takes.</summary>
    public const int Flight = 480;
    const int Push = 280, Strike = 350;

    /// <summary>What the table does for an event: alike ones in a row are one beat.</summary>
    static string Way(string kind) => kind switch
    {
        "move" or "position" => "move", "ready" or "exhaust" => "turn", "damage" => "impact", "fight" => "fight", "forge" or "unforge" => "forge",
        "aember" or "steal" or "capture" or "pay" or "onCard" => "gem", "action" or "trigger" or "icon" or "chosen" or "house" or "tide" or "flip" or "prophecy" => "cue",
        "heal" or "prevented" or "stun" or "unstun" or "ward" or "unward" or "enrage" or "unenrage" or "counter" or "chains" => "mark", _ => "",
    };
    static bool Joins(string way) => way is "move" or "turn" or "impact" or "gem" or "mark";
    static int Time(string way, int count, int soFar) => way switch
    {
        "move" => count == 0 ? 0 : 420 + 110 * Math.Min(count - 1, 14), "turn" => 250 + 60 * Math.Min(count - 1, 14), "impact" => 420 + 70 * Math.Min(count - 1, 10), "gem" => 620, "mark" => 180,
        "fight" => soFar + Push, "forge" => soFar + 1100, _ => soFar + 480,
    };

    readonly int _me;
    readonly bool _open;
    readonly Board _later;
    Board _b;

    Playback(Board from, Board to, int me, bool open) { _b = from.Copy(); _later = to; _me = me; _open = open; _b.Title = _b.About = ""; _b.Fights = default; _b.Shown = []; }

    /// <summary>`open` is false for a watcher, who sees no hand.</summary>
    public static List<Beat> Of(Board from, List<Event> events, Board to, int me, bool open = true) => new Playback(from, to, me, open).Run(events);

    List<Beat> Run(List<Event> events)
    {
        var beats = new List<Beat>();
        var ends = Event.PoolEnds(events);
        var blows = Blows(events);
        var waiting = new List<Event>();
        string source = "", last = "";
        var count = 0;
        for (var i = 0; i < events.Count; i++)
        {
            var e = events[i];
            var way = Way(e.Kind);
            if (blows.TryGetValue(i, out var blow))
            {
                beats.Add(new() { Board = _b, Events = waiting, Strikes = [blow], Ms = Strike });
                waiting = []; last = "";
            }
            waiting.Add(e);
            // The æmber of a reap leaves from the creature that reaped, of a bonus icon from its card.
            if (e.Kind is "reap" or "icon" or "play" or "trigger" or "action" or "onCard") source = e.Data["key"].Str;
            if (way == "") continue;
            // A fight is over once it has landed and something other than its damage happens, or when nothing will land any more.
            if (_b.Attack is { } a && way is not ("impact" or "fight" or "mark") && !blows.Any(x => x.Key > i && x.Value.From == a.From)) { _b = _b.Copy(); _b.Attack = null; }
            if (beats.Count == 0 || last != way || !Joins(way)) { beats.Add(new() { Board = _b }); count = 0; }
            last = way;
            var beat = beats[^1];
            _b = _b.Copy();
            var carried = e.Kind == "move" && e.Data["from"].Str == "play" && _b.InPlay(e.Data["fromKey"].Str)?.Aember > 0;
            var (travel, gem, hint) = Apply(e);
            beat.Board = _b;
            beat.Events.AddRange(waiting); waiting = [];
            if (travel is { } t)
            {
                beat.Travel.Add(t);
                // Æmber of a creature that left goes from where the creature went.
                if (carried) source = t.To;
            }
            if (gem is { } g && !ends.Contains(i)) beat.Gems.Add(g.From != "" ? g : g.Amount > 0 ? g with { From = source } : new(g.To, "", g.Amount));
            if (hint is { Length: > 0 }) beat.Hint.Add(hint);
            if (way != "move" || travel is not null || e.Kind == "position" || e.Data["from"].Str == "play" && e.Data["to"].Str == "play") count++;
            beat.Ms = Time(way, count, beat.Ms);
        }
        beats.Add(new() { Board = _later, Events = waiting, Last = true });
        return beats;
    }

    /// <summary>Where each fight lands: before the last damage of the two who fight. An elusive creature may never be hit.</summary>
    static Dictionary<int, (string From, string To)> Blows(List<Event> events)
    {
        var at = new Dictionary<int, (string, string)>();
        (string From, string To)? pair = null;
        var (hit, run) = (-1, false);
        void Close() { if (pair is { } p && hit >= 0) at[hit] = p; pair = null; hit = -1; run = false; }
        for (var i = 0; i < events.Count; i++)
        {
            var (_, kind, p) = events[i];
            if (kind == "fight") { Close(); pair = (p["from"].Str, p["to"].Str); continue; }
            if (pair is not { } now) continue;
            bool Theirs(string key) => key == now.From || key == now.To;
            if (kind is "turn" or "house" or "play" or "reap" || kind == "move" && Theirs(p["fromKey"].Or(p["key"].Str))) { Close(); continue; }
            if (kind is not ("damage" or "prevented" or "unward")) { if (Way(kind) != "") run = false; continue; }
            if (Theirs(p["key"].Str) && !run) { hit = i; run = true; }
        }
        Close();
        return at;
    }

    // ---- one event ----
    ((string From, string To)? Travel, Gem? Gem, string? Hint) Apply(Event e)
    {
        var p = e.Data;
        var n = p["amount"].Int;
        var key = p["key"].Str;
        var c = _b.InPlay(key);
        Side Of(J seat) => _b.Sides[Math.Clamp(seat.Int, 0, _b.Sides.Count - 1)];
        switch (e.Kind)
        {
            case "move":
                // A creature is as strong as it will be from the moment an upgrade lies on it, or leaves it.
                TableCard? Bearer(string k) => k == "" ? null : _b.Sides.SelectMany(s => s.Creatures).FirstOrDefault(x => x.Upgrades.Any(u => u.Key == k));
                var before = Bearer(p["fromKey"].Str);
                var travel = Move(p);
                foreach (var host in new[] { before, Bearer(p["key"].Or(p["card"]["key"].Str)) }) if (host is not null && _later.InPlay(host.Key)?.Power is { } power) host.Power = power;
                return (travel, null, null);
            case "position":
                foreach (var s in _b.Sides)
                    if (s.Creatures.FindIndex(x => x.Key == key) is var i and >= 0) { var one = s.Creatures[i]; s.Creatures.RemoveAt(i); s.Creatures.Insert(Math.Clamp(p["index"].Int, 0, s.Creatures.Count), one); }
                break;
            case "house": _b.House = p["house"].Str; break;
            case "tide": _b.Tides = true; _b.High = p["seat"].None ? null : p["seat"].Int; break;
            case "turn": _b.House = ""; _b.Attack = null; break;
            case "prophecy":
                var all = Of(p["seat"]).Prophecies;
                var at = all.FindIndex(x => x.Key == key);
                if (at < 0) break;
                all[at].Active = p["state"].Str != "fulfilled";
                // The other side is up now, over the same card.
                if (p["state"].Str == "flipped" && (at ^ 1) < all.Count) { var other = all[at ^ 1]; other.Active = false; all[at].Under = other.Under; other.Under = []; }
                return (null, null, key);
            case "flip":
                if (c is not null && p["card"].IsObject) Become(c, TableCard.Read(p["card"]));
                return (null, null, key);
            case "fight":
                // A fight ends the enrage of the creature that fights.
                if (_b.InPlay(p["from"].Str) is { } fighter) fighter.Enraged = false;
                _b.Attack = (p["from"].Str, p["to"].Str);
                break;
            case "damage": if (c is not null) c.Damage += n; break;
            case "heal": if (c is not null) c.Damage = Math.Max(0, c.Damage - n); break;
            case "prevented": if (c?.Armor > 0) c.Armor = Math.Max(0, c.Armor.Value - n); break;
            case "ready": if (c is not null) c.Exhausted = false; break;
            case "exhaust": if (c is not null) c.Exhausted = true; break;
            case "stun": if (c is not null) c.Stunned = true; break;
            case "unstun": if (c is not null) c.Stunned = false; return (null, null, key);
            case "ward": if (c is not null) c.Warded = true; break;
            case "unward": if (c is not null) c.Warded = false; break;
            case "enrage": if (c is not null) c.Enraged = true; break;
            case "unenrage": if (c is not null) c.Enraged = false; break;
            case "counter": if (c is not null && p["counter"].Str == "power") { c.PowerCounters += n; c.Power = (c.Power ?? 0) + n; } break;
            // The pools themselves change with `aember`, sent before and after a transfer.
            case "aember": Of(p["seat"]).Aember += n; return (null, new("", "pool" + p["seat"].Int, n), null);
            case "steal": return (null, new("pool" + (1 - p["to"].Int), "pool" + p["to"].Int, n), null);
            case "pay": return (null, new("pool" + p["from"].Int, "pool" + p["to"].Int, n), null);
            case "capture": if (c is not null) c.Aember += n; return (null, new("pool" + p["seat"].Int, key, n), null);
            case "onCard": if (c is not null) c.Aember = Math.Max(0, c.Aember + n); break;
            case "forge": Of(p["seat"]).Keys.Add(key); break;
            case "unforge": Of(p["seat"]).Keys.Remove(key); break;
            case "chains": Of(p["seat"]).Chains = Math.Max(0, Of(p["seat"]).Chains + n); break;
            case "action" or "trigger" or "icon" or "chosen": return (null, null, key);
        }
        return default;
    }

    static void Become(TableCard c, TableCard now)
    {
        (c.Id, c.Name, c.Type, c.Back, c.Power, c.Armor, c.Damage, c.Aember, c.Houses, c.Icons) = (now.Id, now.Name, now.Type, now.Back, now.Power, now.Armor, now.Damage, now.Aember, now.Houses, now.Icons);
        (c.Exhausted, c.Stunned, c.Warded, c.Enraged, c.Upgrades, c.Under, c.Counters, c.PowerCounters) = (now.Exhausted, now.Stunned, now.Warded, now.Enraged, now.Upgrades, now.Under, now.Counters, now.PowerCounters);
    }

    static IEnumerable<List<TableCard>> Lists(Side s) => [s.Creatures, s.Artifacts, s.Playing, s.Prophecies, s.Hand, s.Discard, s.Purged, s.Archives];

    /// <summary>Takes a card from wherever it lies. The seat it lay with, or -1.</summary>
    int Take(string key)
    {
        foreach (var s in _b.Sides)
            foreach (var list in Lists(s))
            {
                if (list.FindIndex(c => c.Key == key) is var i and >= 0)
                {
                    list.RemoveAt(i);
                    if (list == s.Hand) s.HandCount--;
                    if (list == s.Archives) s.ArchiveCount--;
                    return s.Seat;
                }
                foreach (var host in list) if (host.Upgrades.RemoveAll(c => c.Key == key) + host.Under.RemoveAll(c => c.Key == key) > 0) return s.Seat;
            }
        return -1;
    }
    int SeatOf(string key) => key == "" ? -1 : _b.Sides.FirstOrDefault(s => Lists(s).Any(l => l.Any(c => c.All.Any(x => x.Key == key))))?.Seat ?? -1;

    /// <summary>The key the table draws a place under: open cards by their own, piles and the other hand by their name.</summary>
    string? Drawn(int seat, string zone, string? key)
    {
        if (Board.IsPile(zone)) return $"{seat}-{zone}";
        var s = _b.Sides[seat];
        if (zone != "hand" || _open && key is not null && s.Hand.Any(c => c.Key == key)) return key;
        return seat == _me && _open ? null : s.HandCount > s.Hand.Count ? $"back-{seat}-{s.HandCount - s.Hand.Count - 1}" : null;
    }
    /// <summary>The two halves of a gigantic creature are one card on the table, under the key of the lower one.</summary>
    string? Whole(string? key) => key is null ? null : _b.Sides.SelectMany(s => s.Creatures.Concat(s.Artifacts)).FirstOrDefault(c => c.Under.Any(u => u.Key == key && c.Half(u)))?.Key ?? key;

    (string From, string To)? Move(J p)
    {
        string to = p["to"].Str, from = p["from"].Str;
        var seat = p["seat"].Int;
        var old = p["fromKey"].Str is { Length: > 0 } k ? k : null;
        var card = p["card"].IsObject ? TableCard.Read(p["card"]) : null;
        // Where it lay: found by its key, else a hidden place of its owner.
        var lay = SeatOf(old ?? "");
        var owner = lay >= 0 ? lay : p.Has("fromSeat") ? p["fromSeat"].Int : card?.Owner ?? seat;
        var start = Drawn(owner, from, Whole(old));
        var left = _b.Sides[owner];
        if (lay >= 0) Take(old!);
        else if (from == "under")
        {
            // Face down beneath a card, so without a key: the one that is not there any more.
            var stays = _later.Sides.SelectMany(s => s.InPlay).Select(c => c.Key).ToHashSet();
            if (left.Creatures.Concat(left.Artifacts).SelectMany(c => c.Under).FirstOrDefault(u => !stays.Contains(u.Key)) is { } gone) Take(gone.Key);
        }
        else if (from == "deck") left.Deck = Math.Max(0, left.Deck - 1);
        else if (from == "hand") left.HandCount = Math.Max(0, left.HandCount - 1);
        else if (from == "archives") left.ArchiveCount = Math.Max(0, left.ArchiveCount - 1);
        // The next card of a revealed deck is known with the last beat.
        if (from == "deck") left.DeckTop = null;
        var s = _b.Sides[seat];
        if (to == "deck") s.DeckTop = null;
        // A card put face down under another one is only known by the place it takes.
        if (to == "under" && card is null && p["on"].Str is { Length: > 0 } onKey) card = _later.InPlay(onKey)?.Under.FirstOrDefault(u => _b.InPlay(u.Key) is null)?.Copy();
        switch (to)
        {
            case "deck": s.Deck++; break;
            case "hand": s.HandCount++; if (card is not null) s.Hand.Add(card); break;
            case "archives": s.ArchiveCount++; if (card is not null) s.Archives.Add(card); break;
            case "discard" when card is not null: s.Discard.Add(card); break;
            case "purged" when card is not null: s.Purged.Add(card); break;
            case "playing" when card is not null: s.Playing.Add(card); break;
            case "play" or "under" when card is not null: Enter(s, card, p, to); break;
        }
        var end = Drawn(seat, to, Whole(card?.Key ?? (p["key"].Str is { Length: > 0 } q ? q : null)));
        // What lay beneath a card that left just before, like the other half of a gigantic creature, was not drawn any more.
        return from == "under" && old is not null && lay < 0 || start is null || end is null || start == end ? null : (start, end);
    }

    void Enter(Side s, TableCard card, J p, string to)
    {
        var later = _later.Sides[s.Seat];
        var hostKey = p["on"].Str is { Length: > 0 } on ? on : _later.Sides.SelectMany(x => x.Creatures.Concat(x.Artifacts)).FirstOrDefault(c => c.Upgrades.Concat(c.Under).Any(u => u.Key == card.Key))?.Key;
        if (hostKey is not null && _b.InPlay(hostKey) is { } host) (to == "under" ? host.Under : host.Upgrades).Add(card);
        else if (card.Creature) Place(s.Creatures, card, p.Has("index") ? p["index"].Int : null, later.Creatures);
        else if (card.Type == "Artifact") Place(s.Artifacts, card, null, later.Artifacts);
        else s.Playing.Add(card);
    }

    /// <summary>Where a card goes in its row: as told, else as the next view has it.</summary>
    static void Place(List<TableCard> row, TableCard card, int? index, List<TableCard> later)
    {
        var at = index ?? row.Count;
        if (index is null && later.FindIndex(c => c.Key == card.Key) is var mine and >= 0 && row.FindIndex(c => later.FindIndex(l => l.Key == c.Key) > mine) is var right and >= 0) at = right;
        row.Insert(Math.Clamp(at, 0, row.Count), card);
    }
}
