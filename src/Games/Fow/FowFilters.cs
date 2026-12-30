using Omnigrave.Screens;

namespace Omnigrave.Games.Fow;

/// <summary>What the player is looking for among the cards.</summary>
public sealed class FowFilters
{
    public static readonly (string Id, string Name)[] Attributes = [("W", "Light"), ("R", "Fire"), ("U", "Water"), ("G", "Wind"), ("B", "Darkness"), ("V", "Void")];
    public static readonly string[] Kinds = ["Ruler", "J-Ruler", "Ruler / J-Ruler", "Resonator", "Chant", "Addition", "Regalia", "Magic Stone", "Rune"];
    public static readonly string[] Costs = ["0", "1", "2", "3", "4", "5+"];
    public static readonly (string, string)[] Sorts = [("match", "Best Match"), ("name", "Name"), ("newest", "Newest Set"), ("cost", "Cost"), ("atk", "ATK")];
    public static string AttributeName(string id) => Attributes.FirstOrDefault(a => a.Id == id).Name ?? id;

    public string Words = "", Kind = "", Cost = "", Set = "", Format = "";
    public readonly HashSet<string> Colours = [];
    /// <summary>One entry for each printing instead of one for each card. Remembered.</summary>
    public bool Printings = Settings.More.GetValueOrDefault("fow.printings") == "1";
    public void SetPrintings(bool on) { Printings = on; Settings.More["fow.printings"] = on ? "1" : "0"; Settings.Save(); }

    /// <summary>How many of the filters behind the button are set.</summary>
    public int Count => (Colours.Count > 0 ? 1 : 0) + new[] { Kind, Cost, Set, Format }.Count(x => x != "");
    public bool Any => Count > 0 || Words != "";
    public void Clear() { Words = Kind = Cost = Set = Format = ""; Colours.Clear(); }

    bool IsKind(FowCard c) => IsKind(c, Kind);
    /// <summary>The first kind that fits a card.</summary>
    public static string KindOf(FowCard? c) => c is null ? "Other" : Kinds.FirstOrDefault(k => k != "Ruler / J-Ruler" && IsKind(c, k)) ?? "Other";
    static bool IsKind(FowCard c, string kind) => kind switch
    {
        "" => true,
        "Ruler" => c.Ruler || c.SubRuler,
        "J-Ruler" => c.JRuler,
        "Ruler / J-Ruler" => c.Ruler || c.SubRuler || c.JRuler,
        "Resonator" => c.Type.Contains("Resonator") && !c.Type.StartsWith("Addition"),
        "Rune" => c.Rune,
        _ => c.Type.Contains(kind)
    };

    bool Fits(FowCard c)
    {
        if (!IsKind(c) || Set != "" && c.Set != Set) return false;
        if (Colours.Count > 0 && !Colours.Any(c.Attribute.Contains)) return false;
        return Cost == "" || (Cost == "5+" ? c.CostOr(-1) >= 5 : c.Cost == Cost);
    }

    static SearchIndex<FowCard>? _index;
    static FowCatalog? _indexed;

    static readonly object Making = new();
    /// <summary>Takes in the words of all cards. That takes a while, so it is done beside the game as soon as they are read.</summary>
    public static void Ready(FowCatalog cards)
    {
        lock (Making)
        {
            if (_indexed == cards) return;
            _index = new(cards.ByName, c => (c.Name, $"{c.Type} {c.Text} {c.Race} {c.Id}"));
            _indexed = cards;
        }
    }

    /// <summary>What the filters let through. One entry for each card, or each printing; the best match first when there are words.</summary>
    public List<FowCard> Find(FowCatalog cards, string sort)
    {
        Ready(cards);
        var hits = _index!.Find(Words);
        IEnumerable<FowCard> found;
        if (Printings || Set != "")
        {
            found = hits.Where(c => Fits(c) && cards.Listed(c));
            if (!Printings) found = found.DistinctBy(c => (c.Script, cards.VersionOf(c)));
        }
        else found = hits.DistinctBy(c => c.Script).SelectMany(c => cards.Versions(c.Script)).Select(cards.NewestOf).Where(Fits);
        if (cards.Formats.FirstOrDefault(f => f.Id == Format) is { } format) found = found.Where(c => cards.Allows(format, c.Script));
        if (sort != "match" && Words.Trim() != "") found = found.OrderBy(c => c.Rank);
        static int Number(string? s, int none) => int.TryParse(s, out var n) ? n : none;
        return [.. sort switch
        {
            "newest" => found.OrderByDescending(c => c.At),
            "cost" => found.OrderBy(c => Number(c.Cost, 99)),
            "atk" => found.OrderByDescending(c => Number(c.Atk, -1)),
            _ => found
        }];
    }
}
