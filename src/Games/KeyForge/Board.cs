namespace Omnigrave.Games.KeyForge;

/// <summary>A card of the table, as the engine tells this seat. Playback changes copies of it.</summary>
sealed class TableCard
{
    public string Key = "", Id = "", Name = "", Type = "", Back = "";
    public int? Owner, Power, Armor;
    public int Damage, Aember, PowerCounters;
    public bool Exhausted, Stunned, Warded, Enraged, Active;
    public List<string> Houses = [], Icons = [];
    public List<TableCard> Upgrades = [], Under = [];
    public Dictionary<string, int> Counters = [];

    public bool Creature => Type.Contains("Creature");

    public static TableCard Read(J j) => new()
    {
        Key = j["key"].Str, Id = j["id"].Str, Name = j["name"].Str, Type = j["type"].Str, Back = j["back"].Str, Owner = j.Has("owner") ? j["owner"].Int : null, Power = j.Has("power") ? j["power"].Int : null, Armor = j.Has("armor") ? j["armor"].Int : null,
        Damage = j["damage"].Int, Aember = j["aember"].Int, PowerCounters = j["powerCounters"].Int, Exhausted = j["exhausted"].Bool, Stunned = j["stunned"].Bool, Warded = j["warded"].Bool, Enraged = j["enraged"].Bool, Active = j["active"].Bool,
        Houses = j["houses"].Strings, Icons = j["icons"].Strings, Upgrades = List(j["upgrades"]), Under = List(j["under"]), Counters = j["counters"].Pairs.ToDictionary(p => p.Name, p => p.Value.Int),
    };
    public static List<TableCard> List(J j) => [.. j.Select(Read)];

    public TableCard Copy()
    {
        var c = (TableCard)MemberwiseClone();
        c.Upgrades = Copy(Upgrades); c.Under = Copy(Under); c.Counters = new(Counters);
        return c;
    }
    public static List<TableCard> Copy(List<TableCard> all) => [.. all.Select(c => c.Copy())];
    /// <summary>The card itself, what lies on it and what lies beneath.</summary>
    public IEnumerable<TableCard> All => [this, .. Upgrades, .. Under];
    /// <summary>The upper half of a gigantic creature lies under the lower one, a card of the same id. Either picture shows the whole.</summary>
    public bool Half(TableCard under) => under.Id != "" && under.Id == Id;

    /// <summary>What lies on the card, in words. Damage, armor and power counters are in its numbers.</summary>
    public IEnumerable<string> States()
    {
        if (Aember > 0) yield return $"{Aember} Æmber";
        if (Stunned) yield return "Stun";
        if (Warded) yield return "Ward";
        if (Enraged) yield return "Enrage";
    }
    /// <summary>Counters such as time or doom. Power is in the numbers, "used" is the engine's own note.</summary>
    public IEnumerable<(string Name, int Count)> Collected => Counters.Where(c => c.Value > 0 && c.Key is not ("power" or "used")).Select(c => (c.Key, c.Value));
    /// <summary>The same in signs, for a crowded row.</summary>
    public IEnumerable<string> Marks()
    {
        if (Aember > 0) yield return $"{Aember}◊";
        if (Stunned) yield return "ϟ";
        if (Warded) yield return "◈";
        if (Enraged) yield return "◮";
        foreach (var (name, n) in Collected) yield return $"{n}{char.ToUpperInvariant(name[0])}";
    }
    /// <summary>Power / what damage has left of it, + armor left this turn.</summary>
    public string Stats => Power is not { } p || Type != "" && !Creature ? "" : $"{p} / {Math.Max(0, p - Damage)}{(Armor > 0 ? $"+{Armor}" : "")}";
}

sealed class Side
{
    public int Seat, Aember, KeyCost, Chains, Deck, HandCount, ArchiveCount, KeysToWin = 3;
    public List<string> Keys = [], Houses = [];
    public List<TableCard> Hand = [], Archives = [], Discard = [], Purged = [], Creatures = [], Artifacts = [], Playing = [], Prophecies = [];
    public TableCard? Power, DeckTop;
    public string Token = "", DeckName = "";
    public Dictionary<string, int> KeyCosts = [];

    public static Side Read(J j) => new()
    {
        Seat = j["seat"].Int, Aember = j["aember"].Int, KeyCost = j["keyCost"].Int, Chains = j["chains"].Int, Deck = j["deck"].Int, HandCount = j["handCount"].Int, ArchiveCount = j["archiveCount"].Int, KeysToWin = j["keysToWin"].IntOr(3),
        Keys = j["keys"].Strings, Houses = j["houses"].Strings, Hand = TableCard.List(j["hand"]), Archives = TableCard.List(j["archives"]), Discard = TableCard.List(j["discard"]), Purged = TableCard.List(j["purged"]),
        Creatures = TableCard.List(j["creatures"]), Artifacts = TableCard.List(j["artifacts"]), Playing = TableCard.List(j["playing"]), Prophecies = TableCard.List(j["prophecies"]),
        Power = j["power"].IsObject ? TableCard.Read(j["power"]) : null, DeckTop = j["deckTop"].IsObject ? TableCard.Read(j["deckTop"]) : null, Token = j["tokenCard"].Str, DeckName = j["deckName"].Str,
        KeyCosts = j["keyCosts"].Pairs.ToDictionary(p => p.Name, p => p.Value.Int),
    };

    public Side Copy()
    {
        var s = (Side)MemberwiseClone();
        s.Keys = [.. Keys]; s.Hand = TableCard.Copy(Hand); s.Archives = [.. Archives]; s.Discard = [.. Discard]; s.Purged = [.. Purged];
        s.Creatures = TableCard.Copy(Creatures); s.Artifacts = TableCard.Copy(Artifacts); s.Playing = TableCard.Copy(Playing); s.Prophecies = TableCard.Copy(Prophecies);
        return s;
    }

    /// <summary>Creatures, artifacts and cards being played, with what lies on and under them.</summary>
    public IEnumerable<TableCard> InPlay => Creatures.Concat(Artifacts).Concat(Playing).SelectMany(c => c.All);
    /// <summary>The keys of the plate. A fourth one, for a game to four, has no colour and comes last.</summary>
    public IEnumerable<(string Color, bool Forged, int? Cost)> Plate => (KeysToWin > 3 || Keys.Contains("colorless") ? [.. Names.Keys, "colorless"] : Names.Keys)
        .Select(k => (k, Keys.Contains(k), KeyCosts.TryGetValue(k, out var c) ? c : (int?)null));

    /// <summary>The prophecy cards as they lie: the active side up, else the first. 0 and 1 are the sides of one card, 2 and 3 of the other.</summary>
    public IEnumerable<(TableCard Up, TableCard? Down)> ProphecyCards()
    {
        for (var i = 0; i < Prophecies.Count; i += 2)
        {
            var (a, b) = (Prophecies[i], i + 1 < Prophecies.Count ? Prophecies[i + 1] : null);
            yield return b?.Active == true ? (b, a) : (a, b);
        }
    }
    public int Count(string pile) => pile switch { "deck" => Deck, "archives" => ArchiveCount, "discard" => Discard.Count, "purged" => Purged.Count, _ => 0 };
}

/// <summary>The board one seat sees.</summary>
sealed class Board
{
    public static readonly (string Id, string Name)[] Piles = [("deck", "Deck"), ("discard", "Discard"), ("archives", "Archives"), ("purged", "Purged")];
    public static bool IsPile(string zone) => Piles.Any(p => p.Id == zone);
    /// <summary>Piles whose order everybody may know.</summary>
    public static bool Ordered(string pile) => pile is "discard" or "purged";

    public List<Side> Sides = [];
    public string House = "";
    /// <summary>False when neither deck speaks of the tide. High is the seat it is high for, or null.</summary>
    public bool Tides;
    public int? High;
    public (string From, string To)? Attack;
    public string Title = "", About = "";
    public J Fights;
    public List<TableCard> Shown = [], DeckLeft = [];
    public List<(string Id, string House, string Name, List<string> On)> Effects = [];

    public static Board Read(J j) => new()
    {
        Sides = [.. j["sides"].Select(Side.Read)], House = j["house"].Str, Tides = j["tide"].IsObject, High = j["tide"].Has("high") ? j["tide"]["high"].Int : null,
        Attack = j["attack"].IsObject ? (j["attack"]["from"].Str, j["attack"]["to"].Str) : null, Title = j["asking"]["title"].Str, About = j["asking"]["about"].Str, Fights = j["asking"]["fights"],
        Shown = TableCard.List(j["shown"]), DeckLeft = TableCard.List(j["deckLeft"]), Effects = [.. j["effects"].Select(e => (e["id"].Str, e["house"].Str, e["name"].Str, e["on"].Strings))],
    };
    public Board Copy() { var b = (Board)MemberwiseClone(); b.Sides = [.. Sides.Select(s => s.Copy())]; return b; }

    public TableCard? InPlay(string key) => key == "" ? null : Sides.SelectMany(s => s.InPlay.Concat(s.Prophecies.SelectMany(p => p.All))).FirstOrDefault(c => c.Key == key);

    /// <summary>Every card this seat is shown, by its key.</summary>
    public Dictionary<string, TableCard> ByKey()
    {
        var all = new Dictionary<string, TableCard>();
        foreach (var s in Sides)
            foreach (var c in s.Hand.Concat(s.Archives).Concat(s.Discard).Concat(s.Purged).Concat(s.InPlay).Concat(s.Prophecies.SelectMany(p => p.All)).Concat(s.Power is null ? [] : [s.Power])) all[c.Key] = c;
        foreach (var c in Shown) all.TryAdd(c.Key, c);
        return all;
    }

    /// <summary>Both sides of the prophecy card a side belongs to, or the key alone.</summary>
    public string[] ProphecySides(string key)
    {
        foreach (var s in Sides)
            if (s.Prophecies.FindIndex(p => p.Key == key) is var i and >= 0) return i / 2 * 2 + 1 < s.Prophecies.Count ? [key, s.Prophecies[i ^ 1].Key] : [key];
        return [key];
    }

    /// <summary>What a seat may see of a pile, newest first. Its own deck comes sorted, nobody else's comes at all.</summary>
    public List<TableCard> Pile(int me, int seat, string pile)
    {
        if (pile == "deck") return seat == me ? DeckLeft : [];
        var list = pile switch { "discard" => Sides[seat].Discard, "purged" => Sides[seat].Purged, "archives" => Sides[seat].Archives, _ => [] };
        return [.. Enumerable.Reverse(list)];
    }
    /// <summary>Where a card lies, in words for a choice.</summary>
    public string PlaceOf(string key, int me)
    {
        foreach (var s in Sides)
            foreach (var (list, name) in new[] { (s.Discard, "Discard"), (s.Archives, "Archives"), (s.Purged, "Purged"), (s.Hand, "Hand"), (s.Creatures, "In Play"), (s.Artifacts, "In Play") })
                if (list.Any(c => c.Key == key)) return s.Seat == me ? name : "Opponent · " + name;
        return Shown.Any(c => c.Key == key) ? "Deck" : "In Play";
    }
}

/// <summary>Something that happened. Its data stays as the engine sent it.</summary>
readonly record struct Event(long Seq, string Kind, J Data)
{
    /// <summary>As it came from the server.</summary>
    public J Raw { get; init; }
    public static Event Read(J e) { var kind = e["kind"].Str; return new(e["seq"].Long, kind.EndsWith("_seen") ? kind[..^5] : kind, e["payload"]) { Raw = e }; }

    /// <summary>The events for this seat: what only it may know takes the place of what everybody was told just before.</summary>
    public static List<Event> Own(IEnumerable<J> events)
    {
        var all = new List<Event>();
        foreach (var e in events)
        {
            var one = Read(e);
            if (e["kind"].Str.EndsWith("_seen") && all.Count > 0 && all[^1].Kind == one.Kind) all.RemoveAt(all.Count - 1);
            all.Add(one);
        }
        return all;
    }

    /// <summary>The `aember` events that are only the two ends of a steal, payment, capture or forged key. They change the pools; the transfer is what is shown and told.</summary>
    public static HashSet<int> PoolEnds(List<Event> events)
    {
        var ends = new HashSet<int>();
        for (var i = 0; i < events.Count; i++)
        {
            var (_, kind, p) = events[i];
            if (kind is not ("steal" or "pay" or "capture" or "forge")) continue;
            var from = kind == "steal" ? 1 - p["to"].Int : kind == "pay" ? p["from"].Int : p["seat"].Int;
            if (i > 0 && events[i - 1] is { Kind: "aember" } before && before.Data["seat"].Int == from && -before.Data["amount"].Int is var paid and > 0
                && (kind == "forge" ? paid <= p["cost"].Int : paid == p["amount"].Int)) ends.Add(i - 1); // A part of a key's cost may come from a card.
            if (kind is "steal" or "pay" && i + 1 < events.Count && events[i + 1] is { Kind: "aember" } after && after.Data["seat"].Int == p["to"].Int && after.Data["amount"].Int > 0) ends.Add(i + 1);
        }
        return ends;
    }

    /// <summary>The sound of an event (client/sounds of the pack), or empty. Turning, impacts and flights sound from the table itself.</summary>
    public string Sound(int me) => Kind switch
    {
        "move" => Data["reason"].Str == "draw" ? "draw" : Data["to"].Str is "play" or "playing" ? "play" : "",
        "fight" => "attack", "aember" => Data["amount"].Int > 0 ? "aember" : "", "steal" or "capture" or "pay" => "aember", "forge" => "forge",
        "action" or "trigger" or "tide" or "flip" => "chain", "shuffle" => "shuffle", "turn" => Data["seat"].Int == me ? "turn" : "", _ => "",
    };
}
