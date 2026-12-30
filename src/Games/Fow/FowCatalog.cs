namespace Omnigrave.Games.Fow;

public sealed record FowFormat(string Id, string Name, bool Default, List<string>? Clusters, List<string>? NotClusters, List<string>? Sets, List<string> BanLists);

/// <summary>Every card of the game and how printings, sides and versions belong together. Read once for each version of the pack.</summary>
public sealed class FowCatalog
{
    static readonly List<FowCard> None = [];
    /// <summary>Oldest first.</summary>
    public List<FowCard> Cards { get; private init; } = [];
    public Dictionary<string, FowCard> ById { get; private init; } = [];
    /// <summary>One for each card, its best picture, by name.</summary>
    public List<FowCard> Newest { get; private set; } = [];
    public List<FowFormat> Formats { get; private init; } = [];
    /// <summary>Printings the engine knows how to play.</summary>
    public HashSet<string> Scripted { get; private init; } = [];
    /// <summary>Newest first.</summary>
    public List<string> Sets { get; private set; } = [];
    /// <summary>How many entries the library shows with one for each card.</summary>
    public int Entries { get; private set; }
    /// <summary>Every printing.</summary>
    public int Fronts => _listed ??= Cards.Count(Listed);
    int? _listed;
    /// <summary>A back side is listed only when the card has no front, as some J-rulers.</summary>
    public bool Listed(FowCard c) => !c.Back || Printings(c.Script).All(p => p.Back);

    readonly Dictionary<string, List<FowCard>> _printings = [], _backs = [];
    readonly Dictionary<string, List<List<FowCard>>> _versions = [];
    readonly Dictionary<string, List<(string Card, bool Part)>> _bans = [];
    J _quality;

    public List<FowCard> Printings(string script) => _printings.GetValueOrDefault(script, None);
    public List<FowCard> Backs(string front) => _backs.GetValueOrDefault(front, None);
    public FowCard? Get(string? id) => id is not null && ById.TryGetValue(id, out var c) ? c : null;
    /// <summary>The front of a card, which is what a deck holds.</summary>
    public FowCard FrontOf(FowCard c) => Get(c.Front) ?? c;

    static string _of = "";
    static Task<FowCatalog>? _read;
    /// <summary>The cards of the installed pack.</summary>
    public static Task<FowCatalog> Load()
    {
        var version = Session.Game("fow")["version"].Str;
        if (_read is null || _of != version || _read.IsFaulted) { _of = version; _read = Read(); }
        return _read;
    }

    static async Task<FowCatalog> Read()
    {
        Task<J> File(string path) => Content.Json("fow", "data/" + path);
        var (cards, formats, bans, quality, scripted) = (File("cards.json"), File("formats.json"), File("banlists.json"), File("art-quality.json"), Api.Get("/games/fow/scripted"));
        await Task.WhenAll(cards, formats, bans, scripted, FowSymbols.Load());
        var looks = default(J);
        try { looks = await quality; } catch (ApiError) { }
        J c = await cards, f = await formats, b = await bans, s = await scripted;
        return await Task.Run(() =>
        {
            var made = new FowCatalog
        {
            Cards = [.. c["cards"].Select(FowCard.Read)],
            Formats = [.. f["formats"].Select(x => new FowFormat(x["id"].Str, x["name"].Str, x["isDefault"].Bool, List(x["clusters"]), List(x["notClusters"]), List(x["sets"]), x["banLists"].Strings))],
            Scripted = [.. (s.IsList ? s : s["cards"]).Strings], ById = [], _quality = looks
        }.Sort(b["lists"]);
            FowFilters.Ready(made);
            // The first list anyone sees; what it works out stays.
            new FowFilters().Find(made, "match");
            return made;
        });
    }
    static List<string>? List(J j) => j.IsList ? j.Strings : null;

    FowCatalog Sort(J bans)
    {
        foreach (var c in Cards)
        {
            ById[c.Id] = c;
            Add(_printings, c.Script, c);
            if (c.Back) Add(_backs, c.Front, c);
        }
        var by = StringComparer.InvariantCultureIgnoreCase;
        // Names that start with a sign come after the others, back sides last.
        var named = Cards.OrderBy(c => c.Back).ThenBy(c => c.Name == "" || !char.IsLetterOrDigit(c.Name[0])).ThenBy(c => c.Name, by).ThenBy(c => c.Id, by).ToList();
        for (var i = 0; i < named.Count; i++) named[i].Rank = i;
        ByName = named;
        foreach (var script in _printings.Keys) Entries += (_versions[script] = Split(script)).Count;
        Newest = [.. _printings.Values.Select(NewestOf).OrderBy(c => c.Name, by)];
        Sets = [.. Cards.Select(c => c.Set).Distinct().Reverse()];
        foreach (var (name, list) in bans.Pairs) _bans[name] = [.. list["banned"].Select(x => (x["card"].Str, x.Has("onlyIn")))];
        return this;
    }
    /// <summary>All printings by name, back sides last.</summary>
    public List<FowCard> ByName { get; private set; } = [];

    static void Add(Dictionary<string, List<FowCard>> to, string key, FowCard c) { if (!to.TryGetValue(key, out var l)) to[key] = l = []; l.Add(c); }

    /// <summary>The printing that stands for a card: the clearly best picture, then the newest. Promotional doubles only when there is nothing else.</summary>
    public FowCard NewestOf(List<FowCard> printings) => _newest.GetOrAdd(printings, Best);
    /// <summary>Asked for thousands of cards with every search.</summary>
    readonly System.Collections.Concurrent.ConcurrentDictionary<List<FowCard>, FowCard> _newest = new(ReferenceEqualityComparer.Instance);
    FowCard Best(List<FowCard> printings)
    {
        var faces = printings.Where(c => !c.Back).ToList();
        if (faces.Count == 0) faces = printings;
        int Looks(FowCard c) => (int)Math.Floor(_quality[c.Id].Num / 10);
        var best = faces.Max(Looks);
        var pool = faces.Where(c => Looks(c) == best).ToList();
        return pool.LastOrDefault(c => c.Set != "ADD") ?? pool[^1];
    }

    // ---- versions: cards of one name that are not the same card ----
    /// <summary>A card's entries: one; one for each J-ruler a ruler flips into; one for each printing that plays differently.</summary>
    public List<List<FowCard>> Versions(string script) => _versions.GetValueOrDefault(script) ?? [Printings(script)];
    public int VersionOf(FowCard c) => Versions(c.Script).FindIndex(v => v.Contains(c));
    public bool Same(FowCard a, FowCard b) => a.Script == b.Script && VersionOf(a) == VersionOf(b);

    List<List<FowCard>> Split(string script)
    {
        var all = Printings(script);
        var fronts = all.Where(c => !c.Back).ToList();
        if (fronts.Count == 0) return [all];
        List<List<FowCard>> parts;
        if (fronts[0].Ruler)
        {
            var byJ = fronts.GroupBy(c => JOf(c)?.Script ?? "").ToDictionary(g => g.Key, g => g.ToList());
            byJ.Remove("", out var bare);
            if (byJ.Count == 0) return [all];
            parts = [.. byJ.Values.OrderByDescending(v => v.Count)];
            if (bare is not null) parts[0].AddRange(bare);
        }
        else parts = [.. fronts.GroupBy(c => (c.Paradoxical, c.Cost, c.Atk, c.Def, c.Attribute)).Select(g => g.ToList()).OrderBy(v => v[0].Paradoxical).ThenByDescending(v => v.Count)];
        return [.. parts.Select(v => v.Concat(v.SelectMany(c => Backs(c.Id))).ToList())];
    }

    /// <summary>The J-ruler a printing of a ruler flips into.</summary>
    public FowCard? JOf(FowCard c) => Backs(c.Id).FirstOrDefault(b => b.JRuler);

    /// <summary>What tells entries of one name apart on their pictures. Empty when there is only one.</summary>
    public string Badge(FowCard c)
    {
        if (c.Back || Versions(c.Script) is not { Count: > 1 } all) return "";
        if (c.Ruler) return (JOf(c) ?? all.SelectMany(v => v).Where(x => !x.Back).Select(JOf).FirstOrDefault(j => j is not null)) is { } j ? "J: " + j.Name : "";
        static string SetOf(List<FowCard> v) => v.LastOrDefault(x => !x.Back)?.Set ?? "";
        static string Name(List<FowCard> v) => v[0].Paradoxical ? "Paradoxical" : SetOf(v);
        var mine = all.First(v => v.Contains(c));
        return all.Count(v => Name(v) == Name(mine)) > 1 ? $"{Name(mine)} {SetOf(mine)}" : Name(mine);
    }

    /// <summary>What a bare name stands for: the first version, with its best picture.</summary>
    public FowCard DefaultOf(string script) => NewestOf(Versions(script)[0]);

    /// <summary>A format holds a card when it holds any printing. A ban for one part of a deck only doesn't hide it.</summary>
    public bool Allows(FowFormat f, string script)
    {
        var all = Printings(script);
        if (f.NotClusters is { } not && all.All(p => not.Contains(p.Cluster))) return false;
        if (f.Clusters is { } only && !all.Any(p => f.Sets?.Contains(p.Set) == true || only.Contains(p.Cluster) && !p.Set.StartsWith("MC") && !p.Type.StartsWith("Paradoxical"))) return false;
        return !f.BanLists.Any(l => _bans.TryGetValue(l, out var banned) && banned.Contains((script, false)));
    }

    /// <summary>Old decks kept one list "side". Its cards go to the side decks of today.</summary>
    public Dictionary<string, List<string>> Refile(Dictionary<string, List<string>> zones)
    {
        if (!zones.TryGetValue("side", out var side)) return zones;
        var res = zones.Where(z => z.Key != "side").ToDictionary(z => z.Key, z => z.Value.ToList());
        foreach (var id in side)
        {
            var zone = Get(id)?.Side ?? "sideMain";
            if (!res.TryGetValue(zone, out var list)) res[zone] = list = [];
            list.Add(id);
        }
        return res;
    }
}
