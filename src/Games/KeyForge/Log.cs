namespace Omnigrave.Games.KeyForge;

/// <summary>The lines of the duel log. Feed it every event once; a card keeps the name it had under a key, also after it left the table.</summary>
sealed class Log(int seat, Func<int, string> seatName)
{
    public readonly record struct Line(long Seq, string Text, bool Turn);
    readonly Dictionary<string, string> _names = [];
    J _left;

    public static List<Line> Of(List<Event> events, int seat, Func<int, string> seatName, IEnumerable<TableCard> onTable)
    {
        var log = new Log(seat, seatName);
        // The log of a long duel no longer has the event that brought a card: what lies there tells its name.
        foreach (var c in onTable) if (c.Name != "") log._names[c.Key] = c.Name;
        var ends = Event.PoolEnds(events);
        var lines = new List<Line>();
        for (var i = 0; i < events.Count; i++) if (!ends.Contains(i) && log.Add(events[i]) is { } text) lines.Add(new(events[i].Seq, text, events[i].Kind == "turn"));
        return lines;
    }

    void Note(J card) { if (card["name"].Str is { Length: > 0 } name) _names[card["key"].Str] = name; }
    string Name(J key) => _names.GetValueOrDefault(key.Str, "A card");

    string? Add(Event e)
    {
        var p = e.Data;
        // A flipped card is told by the name it had.
        if (e.Kind != "flip") Note(p["card"]);
        // The halves of a gigantic creature leave one after the other: told once.
        var half = e.Kind == "move" && p["from"].Str == "under" && _left["from"].Str == "play" && _left["reason"].Str == p["reason"].Str && _left["card"]["id"].Str == p["card"]["id"].Str;
        if (e.Kind == "move") _left = p;
        if (half) return null;
        foreach (var c in p["cards"]) Note(c);
        var line = Tell(e.Kind, p);
        Note(p["card"]);
        return line;
    }

    string Who(J s) => seat < 0 ? seatName(s.Int) : s.Int == seat ? "You" : "Opponent";

    string? Tell(string kind, J p)
    {
        var who = Who(p["seat"]);
        var n = p["amount"].Int;
        // What leaves play is told by the name it had there: a token creature is another card everywhere else.
        var was = kind == "move" && p["from"].Str == "play" ? Name(p["fromKey"]) : "A card";
        var card = was != "A card" ? was : p["card"]["name"].Or(Name(p["key"]));
        switch (kind)
        {
            case "turn": return $"Turn {p["turn"].Int}: {(seat < 0 ? seatName(p["seat"].Int) : p["seat"].Int == seat ? "yours" : "opponent's")}";
            case "house": return $"{who} chose {Names.House(p["house"].Str)}";
            case "chose": return $"{who} chose {Names.House(p["value"].Str)}";
            case "mulligan": return $"{who} took a mulligan";
            case "play": return $"{who} played {card}";
            case "reap": return $"{card} reaped";
            case "fight": return $"{Name(p["from"])} fought {Name(p["to"])}";
            case "action": return $"{card} used its {(p["omni"].Bool ? "omni" : "action")}";
            case "unstun": return $"{card} removed its stun";
            case "damage": return $"{card} took {n} damage";
            case "steal": return $"{Who(p["to"])} stole {n} æmber";
            case "capture": return $"{card} captured {n} æmber";
            case "aember": return n > 0 ? $"{who} gained {n} æmber" : $"{who} lost {-n} æmber";
            case "forge": return $"{who} forged the {p["key"].Str} key for {p["cost"].Int}";
            case "unforge": return $"{who} unforged the {p["key"].Str} key";
            case "chains": return $"{who} {(n > 0 ? "gained" : "shed")} {Math.Abs(n)} {(Math.Abs(n) == 1 ? "chain" : "chains")}";
            case "prophecy": return p["state"].Str switch { "active" => $"{who} made {card} active", "fulfilled" => $"{card} was fulfilled", _ => $"{card} was turned up" };
            case "tide": return p["seat"].None ? "The tide is neutral" : $"{who} raised the tide";
            case "flip": return p["card"]["name"].Str is { Length: > 0 } now && now != Name(p["key"]) ? $"{Name(p["key"])} became {now}" : null;
            case "win": return p["seat"].None ? "Draw" : $"{who} won";
            case "move": return Moved(p, who, card);
            default: return null;
        }
    }

    string? Moved(J p, string who, string card)
    {
        var (from, to) = (p["from"].Str, p["to"].Str);
        switch (p["reason"].Str)
        {
            case "token": return $"{who} made {card}";
            case "discard": return $"{who} discarded {card}";
            case "draw": return p["card"].None ? null : $"{who} drew {card}";
            case "put" when to == "play": return $"{card} entered play";
            case "return" when to != "hand": return p["card"].None ? null : $"{card} returned to {(to == "deck" ? "the deck" : to)}";
            case "return": return $"{card} returned to hand";
            case "attach": return from != "play" ? null : $"{card} {(to == "under" ? "was put beneath" : "moved to")} {Name(p["on"])}";
            case "become": return $"{card} became {(p["card"]["type"].Str.Contains("Creature") ? "a creature" : "an artifact")}";
            case "destroy": return $"{card} was destroyed";
            case "sacrifice": return $"{card} was sacrificed";
            case "purge": return $"{card} was purged";
            case "archive": return $"{card} was archived";
            case "control": return $"{who} took control of {card}";
            default: return null;
        }
    }
}
