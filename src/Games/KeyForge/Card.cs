using System.Text;

namespace Omnigrave.Games.KeyForge;

readonly record struct Printing(string Set, string Number, string Rarity);

/// <summary>A card of the list: one for each name, with every set it was printed in.</summary>
sealed class Card
{
    public required string Id, Name, Type, Text, Flavor, Image;
    public required List<string> Houses, Traits;
    public required Printing[] Printings;
    public int Aember, Power, Armor;
    /// <summary>A creature made of two cards.</summary>
    public bool Gigantic;
    public bool Creature => Type is "Creature" or "Token Creature";

    public static Card Read(J j) => new()
    {
        Id = j["id"].Str, Name = j["name"].Str, Type = j["type"].Str, Text = j["text"].Str, Flavor = j["flavor"].Str, Image = j["image"].Str, Houses = j["houses"].Strings, Traits = j["traits"].Strings,
        Printings = [.. j["printings"].Select(p => new Printing(p["set"].Str, p["number"].Str, p["rarity"].Str))], Aember = j["aember"].Int, Power = j["power"].Int, Armor = j["armor"].Int, Gigantic = j["gigantic"].Bool,
    };
}

/// <summary>Every card of the installed pack, by name.</summary>
sealed class Catalog
{
    public const string Game = "keyforge";
    public required List<Card> Cards;
    public required Dictionary<string, Card> ById;
    public required List<string> Traits;

    static Task<J>? _from;
    static Task<Catalog>? _made;

    /// <summary>Read once for each version of the pack.</summary>
    public static Task<Catalog> Load()
    {
        var from = Content.Json(Game, "data/cards.json");
        if (_from != from || _made is null or { IsFaulted: true }) { _from = from; _made = Make(from); }
        return _made;
    }

    static async Task<Catalog> Make(Task<J> from)
    {
        var data = await from;
        return await Task.Run(() =>
        {
            var cards = data["cards"].Select(Card.Read).ToList();
            cards.Sort(ByName);
            return new Catalog { Cards = cards, ById = cards.ToDictionary(c => c.Id), Traits = [.. cards.SelectMany(c => c.Traits).Distinct().Order(Natural)] };
        });
    }

    /// <summary>The card of a list's id, a deck's entry ("punch@logos+draw") or a card on the table.</summary>
    public Card? Find(string? id) => string.IsNullOrEmpty(id) ? null : ById.GetValueOrDefault(id.IndexOf('@') is var at and > 0 ? id[..at] : id);
    public string NameOf(string? id) => Find(id)?.Name ?? "";
    public string NameOf(TableCard? c) => c is null ? "" : c.Name != "" ? c.Name : NameOf(c.Id);

    /// <summary>How a reader looks a name up: Æ as AE, and quotes or brackets in front don't count.</summary>
    public static string Plain(string name)
    {
        var s = name.Replace("Æ", "Ae").Replace("æ", "ae");
        var i = 0;
        while (i < s.Length && !char.IsLetterOrDigit(s[i])) i++;
        return s[i..];
    }
    public static int ByName(Card a, Card b) => Natural.Compare(Plain(a.Name), Plain(b.Name));

    /// <summary>Text in alphabetical order, with the numbers in it by size.</summary>
    public static readonly IComparer<string> Natural = Comparer<string>.Create((a, b) =>
    {
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            if (char.IsAsciiDigit(a[i]) && char.IsAsciiDigit(b[j]))
            {
                int m = i, n = j;
                while (m < a.Length && char.IsAsciiDigit(a[m])) m++;
                while (n < b.Length && char.IsAsciiDigit(b[n])) n++;
                ReadOnlySpan<char> x = a.AsSpan(i, m - i).TrimStart('0'), y = b.AsSpan(j, n - j).TrimStart('0');
                var c = x.Length != y.Length ? x.Length - y.Length : x.CompareTo(y, StringComparison.Ordinal);
                if (c != 0) return c;
                i = m; j = n;
                continue;
            }
            var d = Fold(a[i]) - Fold(b[j]);
            if (d != 0) return d;
            i++; j++;
        }
        return a.Length - i - (b.Length - j);
    });
    // Letters without their accents, so É stands beside E.
    static char Fold(char c) => char.IsAscii(c) ? char.ToLowerInvariant(c) : char.ToLowerInvariant(c.ToString().Normalize(NormalizationForm.FormD)[0]);
}

enum Sort { Match, Name, Set, Power, Aember }

/// <summary>What the card browser looks for. Empty values filter nothing.</summary>
sealed record Filters
{
    public string Words = "", Type = "", Set = "", Rarity = "", Trait = "", Aember = "";
    public string[] Houses = [];
    public int? MinPower, MaxPower;

    public static readonly (Sort Id, string Name)[] Sorts = [(Sort.Match, "Best Match"), (Sort.Name, "Name"), (Sort.Set, "Set and Number"), (Sort.Power, "Power"), (Sort.Aember, "Æmber")];
    public static readonly string[] Aembers = ["0", "1", "2", "3+"];

    /// <summary>How many filters are set, without the words.</summary>
    public int Count => new[] { Houses.Length > 0, Type != "", Set != "", Rarity != "", Trait != "", Aember != "", MinPower is not null, MaxPower is not null }.Count(x => x);

    /// <summary>The printings that are left: set and rarity have to be true of the same one.</summary>
    public IEnumerable<Printing> Of(Card c) => c.Printings.Where(p => (Set == "" || p.Set == Set) && (Rarity == "" || p.Rarity == Rarity));

    public bool Fits(Card c) =>
        (Houses.Length == 0 || Houses.Any(c.Houses.Contains)) && (Type == "" || c.Type == Type) && (Set == "" && Rarity == "" || Of(c).Any()) && (Trait == "" || c.Traits.Contains(Trait))
        && (Aember == "" || (Aember == "3+" ? c.Aember >= 3 : c.Aember.ToString() == Aember))
        && (MinPower is null && MaxPower is null || c.Creature && c.Power >= (MinPower ?? 0) && c.Power <= (MaxPower ?? int.MaxValue));

    public static int NewestFirst(Printing a, Printing b) => Names.SetOrder(a.Set) != Names.SetOrder(b.Set) ? Names.SetOrder(a.Set) - Names.SetOrder(b.Set) : Catalog.Natural.Compare(a.Number, b.Number);

    /// <summary>What fits, sorted. `found` comes from the search, best first, or is the whole list.</summary>
    public List<Card> Pick(IEnumerable<Card> found, Sort by)
    {
        var list = found.Where(Fits).ToList();
        int Then(int c, Card a, Card b) => c != 0 ? c : Catalog.ByName(a, b);
        switch (by)
        {
            case Sort.Name: list.Sort(Catalog.ByName); break;
            case Sort.Power: list.Sort((a, b) => Then((b.Creature ? b.Power : -1) - (a.Creature ? a.Power : -1), a, b)); break;
            case Sort.Aember: list.Sort((a, b) => Then(b.Aember - a.Aember, a, b)); break;
            case Sort.Set:
                var first = list.ToDictionary(c => c, c => Of(c).Order(Comparer<Printing>.Create(NewestFirst)).FirstOrDefault());
                list.Sort((a, b) => Then(NewestFirst(first[a], first[b]), a, b));
                break;
        }
        return list;
    }

    /// <summary>What the search reads of a card beside its name.</summary>
    public static string TextOf(Card c) => string.Join(' ', [c.Type, .. c.Traits, .. c.Houses.Select(Names.House), .. c.Printings.Select(p => Names.Set(p.Set)), c.Text.Replace('{', ' ').Replace('}', ' ')]);
    /// <summary>Both spellings of Æ are found.</summary>
    public static string NameOf(Card c) => Catalog.Plain(c.Name) is var plain && plain == c.Name ? plain : $"{plain} {c.Name}";
}
