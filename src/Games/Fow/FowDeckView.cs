namespace Omnigrave.Games.Fow;

/// <summary>Copies that are shown as one row.</summary>
public sealed record FowRow(string Id, int Copies);
public sealed record FowGroup(string Title, List<FowRow> Rows);

/// <summary>How the deck panel orders and shows cards. It belongs to the player, not to the deck.</summary>
public sealed class FowDeckView
{
    public static readonly (string, string)[] Sorts = [("custom", "Custom"), ("cost", "Cost"), ("name", "Name"), ("type", "Type"), ("attribute", "Attribute"), ("newest", "Newest")];
    public static readonly (string, string)[] Groups = [("none", "None"), ("type", "Type"), ("attribute", "Attribute"), ("cost", "Cost"), ("race", "Race")];
    static readonly string[] Types = ["Ruler", "J-Ruler", "Resonator", "Addition", "Regalia", "Chant", "Magic Stone"];
    static readonly string[] Attributes = ["Light", "Fire", "Water", "Wind", "Darkness", "Void", "Multi", "None"];

    public string Sort = "cost", Group = "none", Zoom = "S";
    public bool Art, Stack = true;
    public float TileWidth => Zoom switch { "L" => 120, "M" => 84, _ => 58 };

    const string Key = "fow.deckView";
    public static FowDeckView Load()
    {
        var v = new FowDeckView();
        if (!Settings.More.TryGetValue(Key, out var kept) || kept.Split(' ') is not [var sort, var group, var zoom, var art, var stack]) return v;
        if (Sorts.Any(s => s.Item1 == sort)) v.Sort = sort;
        if (Groups.Any(g => g.Item1 == group)) v.Group = group;
        if (zoom is "M" or "L") v.Zoom = zoom;
        v.Art = art == "1"; v.Stack = stack == "1";
        return v;
    }
    public void Save() { Settings.More[Key] = $"{Sort} {Group} {Zoom} {(Art ? 1 : 0)} {(Stack ? 1 : 0)}"; Settings.Save(); }

    static string TypeOf(FowCard? c)
    {
        var t = (c?.Type ?? "").Split(':', '(', '/')[0];
        if (t.Contains("Magic Stone")) return "Magic Stone";
        t = string.Join(' ', t.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w is not ("Basic" or "Special" or "True")));
        return t switch { "Spell" => "Chant", "" => "Other", _ => t };
    }
    static string AttributeOf(FowCard? c) => c?.Attribute is not { Length: > 0 } a ? "None" : a.Length > 1 ? "Multi" : FowFilters.AttributeName(a);
    static string RaceOf(FowCard? c) => c?.Race.Trim() is { Length: > 0 } r ? r : "None";
    static int In(string[] list, string v) => Array.IndexOf(list, v) is >= 0 and var i ? i : list.Length;

    /// <summary>The cards of one part in groups, in the order on the screen. Without grouping there is one group without a title.</summary>
    public List<FowGroup> Shown(FowCatalog cards, IEnumerable<string> ids)
    {
        IEnumerable<FowRow> rows = Stack ? ids.GroupBy(id => id).Select(g => new FowRow(g.Key, g.Count())) : ids.Select(id => new FowRow(id, 1));
        if (Sort != "custom")
        {
            int First(FowCard? c) => Sort switch { "cost" => c?.CostOr(0) ?? 0, "newest" => -(c?.At ?? 0), "type" => In(Types, TypeOf(c)), "attribute" => In(Attributes, AttributeOf(c)), _ => 0 };
            rows = rows.Select(r => (Row: r, Card: cards.Get(r.Id))).OrderBy(x => First(x.Card)).ThenBy(x => Sort == "name" ? 0 : x.Card?.CostOr(0) ?? 0).ThenBy(x => x.Card?.Rank ?? int.MaxValue).Select(x => x.Row);
        }
        var list = rows.ToList();
        if (Group == "none") return list.Count == 0 ? [] : [new("", list)];
        string Title(FowCard? c) => Group switch { "type" => TypeOf(c), "attribute" => AttributeOf(c), "race" => RaceOf(c), _ => $"Cost {c?.CostOr(0) ?? 0}" };
        int Place(string t) => Group switch { "type" => In(Types, t), "attribute" => In(Attributes, t), "race" => t == "None" ? 1 : 0, _ => int.Parse(t[5..]) };
        return [.. list.GroupBy(r => Title(cards.Get(r.Id))).OrderBy(g => Place(g.Key)).ThenBy(g => Group == "race" ? g.Key : "", StringComparer.InvariantCultureIgnoreCase).Select(g => new FowGroup(g.Key, [.. g]))];
    }

    /// <summary>The same as plain ids: what an export writes, and what Custom starts from.</summary>
    public List<string> Order(FowCatalog cards, IEnumerable<string> ids) => [.. Shown(cards, ids).SelectMany(g => g.Rows).SelectMany(r => Enumerable.Repeat(r.Id, r.Copies))];

    /// <summary>Main and Side have the same parts: a card can be dragged between the two.</summary>
    public static string? Partner(string zone) => zone switch
    {
        "ruler" => "sideRuler", "subruler" => "sideSub", "main" => "sideMain", "stone" => "sideStone", "rune" => "sideRune", "stranger" => "sideStranger", "extra" => "sideExtra", "ex" => "sideEx",
        "sideRuler" => "ruler", "sideSub" => "subruler", "sideMain" => "main", "sideStone" => "stone", "sideRune" => "rune", "sideStranger" => "stranger", "sideExtra" => "extra", "sideEx" => "ex", _ => null
    };

    /// <summary>
    /// Puts copies of a card in front of another one, or at the end. `shown` holds every part as it stands on the screen, so that the new order starts from what the player sees.
    /// </summary>
    public static Dictionary<string, List<string>> Move(Dictionary<string, List<string>> shown, string from, string id, string to, string? before, bool copy, bool one)
    {
        var res = shown.ToDictionary(z => z.Key, z => z.Value.ToList());
        if (!res.TryGetValue(from, out var source) || !source.Contains(id)) return res;
        var count = one ? 1 : source.Count(x => x == id);
        if (!copy || from == to)
        {
            if (one) source.RemoveAt(source.LastIndexOf(id)); else source.RemoveAll(x => x == id);
        }
        if (!res.TryGetValue(to, out var target)) res[to] = target = [];
        var at = before is null ? -1 : target.IndexOf(before);
        target.InsertRange(at < 0 ? target.Count : at, Enumerable.Repeat(id, count));
        return res;
    }
}
