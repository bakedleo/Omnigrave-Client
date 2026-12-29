using Omnigrave.Screens;

namespace Omnigrave.Games.KeyForge;

/// <summary>A card of a deck with the house it belongs to there. Icons are the ones its enhancement added, not the printed æmber.</summary>
sealed record DeckCard(Card Card, string House, List<string> Icons);

/// <summary>How a KeyForge deck is written: the 36 cards as ID@HOUSE+ICON+ICON in `main`, and what lies beside them in its own zones.</summary>
static class Decklist
{
    public sealed record Beside(string Name, List<Card> Cards, List<Card[]> Pairs, bool Unpaired);

    public static DeckCard? Read(string entry, Catalog cards)
    {
        var at = entry.IndexOf('@');
        if (at < 0 || cards.Find(entry) is not { } card) return null;
        var parts = entry[(at + 1)..].Split('+');
        var house = Names.HouseId(parts[0]) is { Length: > 0 } id ? id : parts[0];
        if (house == "") return null;
        var printed = card.Aember;
        return new(card, house, [.. parts.Skip(1).Select(p => Names.HouseId(p) is { Length: > 0 } h ? h : p).Where(i => i != "aember" || printed-- <= 0)]);
    }

    /// <summary>The houses in the order they come, each with its cards.</summary>
    public static List<(string House, List<DeckCard> Cards)> ByHouse(J main, Catalog cards) =>
        [.. main.Select(e => Read(e.Str, cards)).OfType<DeckCard>().GroupBy(c => c.House).Select(g => (g.Key, g.ToList()))];

    /// <summary>Token creature, Archon Power and prophecies, when the deck has them.</summary>
    public static IEnumerable<Beside> Extras(J zones, Catalog cards)
    {
        foreach (var (zone, name) in new[] { ("token", "Token Creature"), ("power", "Archon Power"), ("prophecy", "Prophecies") })
        {
            var list = zones[zone].Select(e => cards.Find(e.Str)).OfType<Card>().ToList();
            if (list.Count == 0) continue;
            // Two prophecies share a card. Which two is only told by `pairs`, never guessed from the order.
            var known = zone == "prophecy" && list.Count == 4 && zones["pairs"].Count == 4;
            yield return new(name, list, known ? [[list[0], list[1]], [list[2], list[3]]] : [], zone == "prophecy" && !known);
        }
    }

    /// <summary>The three houses of a deck: from its cards, else from the line under its name.</summary>
    public static string[] HousesOf(J deck)
    {
        var main = deck["zones"]["main"];
        var named = main.Count > 0 ? main.Select(e => e.Str.Split('+')[0].Split('@') is { Length: > 1 } p ? p[1] : "") : deck["line"].Str.Split(" · ");
        return [.. named.Select(Names.HouseId).Where(h => h != "").Distinct().Take(3)];
    }

    /// <summary>The 36 cards without what was added to them: no two decks of the game share them.</summary>
    static string Same(J zones) => string.Join(',', zones["main"].Select(e => e.Str.Split('+')[0].Split('@')).Select(p => p[0] + "@" + (p.Length > 1 ? Names.HouseId(p[1]) is { Length: > 0 } h ? h : p[1] : "")).Order(StringComparer.Ordinal));

    /// <summary>Keeps an imported deck. Null when it was added, else the name under which it is there already.</summary>
    public static async Task<string?> Keep(J from)
    {
        await DeckBook.Load();
        var (deck, same) = (Deck.From(from), Same(from["zones"]));
        (deck.Id, deck.Game) = ("", Catalog.Game);
        if (DeckBook.Of(Catalog.Game).FirstOrDefault(d => Same(d["zones"]) == same) is { None: false } had)
        {
            // One saved before its token, prophecies or Archon Power could be read gets them now.
            if (deck.Zones.All(z => z.Value.Count == 0 || had["zones"][z.Key].Count > 0)) return had["name"].Str;
            var full = Deck.From(had);
            full.Zones = deck.Zones;
            await DeckBook.Save(full, had["rev"].Long);
            return null;
        }
        deck.Name = DeckBook.FreeName(Catalog.Game, deck.Name);
        await DeckBook.Create(deck);
        return null;
    }
}
