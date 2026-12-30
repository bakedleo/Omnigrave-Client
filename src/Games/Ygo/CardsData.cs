using System.Text;
using Omnigrave.Screens;

namespace Omnigrave.Games.Ygo;

/// <summary>What a card is, in the order a deck shows its cards.</summary>
public enum Frame : byte { Normal, Effect, Ritual, Fusion, Synchro, Xyz, Link, Token, Spell, Trap, Skill }

/// <summary>One printing: a passcode with its picture. Cards of the same name are printings of one card.</summary>
public sealed class Card
{
    public string Id = "", Name = "", Kind = "", Race = "", Attribute = "", Archetype = "";
    /// <summary>The picture's key, empty without one.</summary>
    public string Image = "";
    public Frame Frame;
    /// <summary>Level, Rank or Link Rating, -1 for none.</summary>
    public int Level = -1;
    public int Scale = -1;
    /// <summary>-1 stands for "?".</summary>
    public int Atk = -1, Def = -1;
    public bool Extra, Pendulum, Scripted, Legend;
    /// <summary>The card pools it is in, a bit for each of <see cref="Catalog.Pools"/>.</summary>
    public uint Pools;
    /// <summary>Its place among all cards by name.</summary>
    public int Rank;
    internal int From, Length;

    public bool Monster => Frame < Frame.Spell;
    /// <summary>The part of a deck it is added to.</summary>
    public string Home => Extra ? "extra" : Frame == Frame.Skill ? "skill" : "main";
    /// <summary>"LIGHT · Dragon · Level 8", or the kind of Spell or Trap.</summary>
    public string Line => !Monster ? Kind : string.Join(" · ", new[] { Attribute, Race, Level < 0 ? "" : $"{(Frame == Frame.Link ? "Link" : Frame == Frame.Xyz ? "Rank" : "Level")} {Level}", Scale < 0 ? "" : $"Scale {Scale}" }.Where(s => s != ""));
    public string Stats => !Monster ? "" : (Atk < 0 ? "?" : Atk.ToString()) + (Frame == Frame.Link ? "" : " / " + (Def < 0 ? "?" : Def.ToString()));
}

/// <summary>A way to play: its card pool, its ban list and its deck sizes.</summary>
public sealed class Format
{
    public string Id = "", Name = "", Pool = "", Texts = "";
    /// <summary>All cards but those of Rush Duel and Speed Duel's Skills.</summary>
    public bool Any;
    public uint Bit;
    public Dictionary<string, int>? Limits;
    public int Copies = 3, Forbidden;
    public Dictionary<string, int> Most = [];
}

/// <summary>Sets, rarities and first years. `Of` holds for a name its year and then set and rarity in turn, -1 for unknown.</summary>
public sealed record Prints((string Name, string Code)[] Sets, string[] Rarities, Dictionary<string, short[]> Of);

/// <summary>All cards and formats, read once for each version of the pack. Rules texts lie in one block and are unpacked when a card is looked at.</summary>
public sealed class Catalog
{
    public const string Game = "ygo";
    public static readonly string[] Attributes = ["LIGHT", "DARK", "EARTH", "WATER", "FIRE", "WIND", "DIVINE"];

    public required Dictionary<string, Card> ById;
    /// <summary>One printing for each name, by name.</summary>
    public required Card[] Names;
    public required Dictionary<string, Card[]> Printings;
    public required Format[] Formats;
    public required string[] Archetypes, Races;
    public required SearchIndex<Card> Index;
    public required uint RushBit;
    public Prints? Prints;
    required public byte[] Texts;
    Dictionary<string, Dictionary<string, string>> _older = [];
    Dictionary<string, string> _omega = [];
    /// <summary>Names of cards only YGO Omega has, by its own numbers.</summary>
    public Dictionary<string, string> OmegaNames { get; private set; } = [];

    static string _version = "";
    static Task<Catalog>? _load;
    /// <summary>The catalog once it was read, for parts that only draw.</summary>
    public static Catalog? Now => _load is { IsCompletedSuccessfully: true } t ? t.Result : null;

    public static async Task<Catalog> Load()
    {
        var version = Session.Game(Game)["version"].Str;
        if (_load is null || version != _version || _load.IsFaulted) (_version, _load) = (version, Read());
        return await _load;
    }

    static async Task<Catalog> Read()
    {
        var scripted = Api.Get("/games/ygo/scripted");
        var speed = CardData.Read(Game, "data/speed.json", j => (Pool: j["cards"].Strings.ToHashSet(), Skills: J.Parse(j["skills"].Raw)));
        var limits = Lists("data/banlists.json");
        var more = Lists("data/format-lists.json");
        var older = CardData.Read(Game, "data/older-texts.json", j => j.Pairs.ToDictionary(p => p.Name, p => p.Value.Pairs.ToDictionary(c => c.Name, c => c.Value.Str)));
        var formats = CardData.Read(Game, "data/formats.json", j => J.Parse(j.Raw));
        var prints = Printed();
        var omega = Numbers();
        var written = (await scripted).Strings.ToHashSet();
        var (pool, skills) = await speed;
        var made = await CardData.Read(Game, "data/cards.json", j => Make(j["cards"], skills, pool, written));
        foreach (var (name, list) in await more) (await limits)[name] = list;
        made.Formats = Rows(await formats, await limits, made.pools);
        made.All._older = await older;
        made.All.Prints = await prints;
        (made.All._omega, made.All.OmegaNames) = await omega;
        made.All.Formats = made.Formats;
        CardData.Tidy();
        return made.All;
    }

    static Task<Dictionary<string, Dictionary<string, int>>> Lists(string file) => CardData.Read(Game, file, j => j["lists"].Pairs.ToDictionary(l => l.Name, l => l.Value.Pairs.ToDictionary(c => c.Name, c => c.Value.Int)));

    static async Task<(Dictionary<string, string>, Dictionary<string, string>)> Numbers()
    {
        static Dictionary<string, string> Map(J j) => j.Pairs.ToDictionary(p => p.Name, p => p.Value.Str);
        try { return await CardData.Read(Game, "data/omega.json", j => (Map(j["cards"]), Map(j["names"]))); } catch (ApiError) { return ([], []); }
    }

    static async Task<Prints?> Printed()
    {
        try
        {
            return await CardData.Read(Game, "data/prints.json", j => !j["sets"].IsList ? null : new Prints([.. j["sets"].Select(s => (s[0].Str, s[1].Str))], [.. j["rarities"].Strings],
                j["cards"].Pairs.ToDictionary(p => p.Name, p => (short[])[(short)p.Value["y"].Int, .. p.Value["p"].Select(n => (short)n.Int)])));
        }
        catch (ApiError) { return null; }
    }

    static Format[] Rows(J file, Dictionary<string, Dictionary<string, int>> limits, Dictionary<string, uint> pools) => [.. file["formats"].Select(f => new Format
    {
        Id = f["id"].Str, Name = f["name"].Str, Pool = f["pool"].Str, Any = f["pool"].Str == "any", Bit = pools.GetValueOrDefault(f["pool"].Str), Limits = limits.GetValueOrDefault(f["banlist"].Str),
        Copies = f["copies"].IntOr(3), Forbidden = f["forbidden"].Int, Texts = file["duels"][f["duel"].Str]["cards"].Str, Most = f["sizes"].Pairs.Where(s => s.Value.Has("max")).ToDictionary(s => s.Name, s => s.Value["max"].Int)
    })];

    sealed class Half { public Catalog All = null!; public Dictionary<string, uint> pools = []; public Format[] Formats = []; }

    static string Single(string text) => text.Contains("\"\"") ? text.Replace("\"\"", "\"") : text;

    static Half Make(J cards, J skills, HashSet<string> speed, HashSet<string> scripted)
    {
        Dictionary<string, string> same = [];
        string One(string s) => same.TryGetValue(s, out var had) ? had : same[s] = s;
        Dictionary<string, uint> pools = [];
        uint Pool(string name) => pools.TryGetValue(name, out var bit) ? bit : pools[name] = 1u << pools.Count;
        var speedBit = Pool("speed duel");
        static int Num(string v) => int.TryParse(v, out var n) ? n : -1;
        var texts = new MemoryStream(6 << 20);
        var byId = new Dictionary<string, Card>(20000);
        var printings = new Dictionary<string, List<Card>>(19000);
        foreach (var c in cards.Concat(skills))
        {
            var f = c["facts"];
            var frame = f["frame"].Str;
            var kind = frame.EndsWith("_pendulum") ? frame[..^9] : frame;
            var card = new Card
            {
                Id = c["id"].Str, Kind = One(c["kind"].Str), Race = One(f["race"].Str), Attribute = One(f["attribute"].Str), Archetype = One(f["archetype"].Str), Pendulum = kind != frame,
                Frame = Enum.TryParse<Frame>(kind, true, out var known) ? known : Frame.Effect, Level = Num(f["level"].Or(f["rank"].Or(f["link"].Str))), Scale = Num(f["scale"].Str), Atk = Num(f["atk"].Str), Def = Num(f["def"].Str),
                Extra = c["extra"].Bool, Legend = !f["legend"].None
            };
            var name = c["name"].Str;
            if (!printings.TryGetValue(name, out var others)) printings[name] = others = [];
            card.Name = others.Count > 0 ? others[0].Name : name;
            card.Image = c["image"].Str == card.Id ? card.Id : c["image"].Str;
            card.Scripted = scripted.Contains(card.Id);
            foreach (var p in c["formats"]) card.Pools |= Pool(p.Str);
            card.Pools = speed.Contains(name) || card.Frame == Frame.Skill ? card.Pools | speedBit : card.Pools & ~speedBit;
            // A few hundred texts came with every quotation mark doubled.
            var text = Single(c["text"].Str);
            var twin = others.Find(o => o.Length > 0);
            if (twin is not null && Encoding.UTF8.GetByteCount(text) == twin.Length && Encoding.UTF8.GetString(texts.GetBuffer(), twin.From, twin.Length) == text) (card.From, card.Length) = (twin.From, twin.Length);
            else { var bytes = Encoding.UTF8.GetBytes(text); (card.From, card.Length) = ((int)texts.Length, bytes.Length); texts.Write(bytes); }
            byId[card.Id] = card;
            others.Add(card);
        }
        var block = texts.ToArray();
        // "???" stands for a card nobody has seen yet.
        var names = printings.Where(p => p.Key.Any(ch => ch != '?')).Select(p => p.Value.Find(c => c.Image != "") ?? p.Value[0]).ToArray();
        Array.Sort(names, (a, b) => string.Compare(a.Name, b.Name, StringComparison.InvariantCultureIgnoreCase));
        for (var i = 0; i < names.Length; i++) foreach (var c in printings[names[i].Name]) c.Rank = i;
        var all = new Catalog
        {
            ById = byId, Names = names, Printings = printings.ToDictionary(p => p.Key, p => p.Value.ToArray()), Formats = [], Texts = block, RushBit = pools.GetValueOrDefault("rush duel"),
            Archetypes = [.. names.Select(c => c.Archetype).Where(a => a != "").Distinct().Order(StringComparer.InvariantCultureIgnoreCase)],
            Races = [.. names.Where(c => c.Monster).Select(c => c.Race).Distinct().Order(StringComparer.InvariantCultureIgnoreCase)],
            Index = new(names, c => (c.Name, $"{c.Kind} {c.Race} {c.Archetype} {Encoding.UTF8.GetString(block, c.From, c.Length)}"))
        };
        return new() { All = all, pools = pools };
    }

    public Card? Get(string id) => ById.GetValueOrDefault(id);
    /// <summary>The card a passcode means: our own number first, then YGO Omega's.</summary>
    public Card? ByCode(string code) => Get(code) ?? Get(_omega.GetValueOrDefault(code, ""));
    public Format? FormatOf(string id) => Array.Find(Formats, f => f.Id == id);
    public bool Rush(Card c) => (c.Pools & RushBit) != 0;

    /// <summary>The card's printings with different pictures.</summary>
    public Card[] Artworks(Card c) => [.. (Printings.GetValueOrDefault(c.Name) ?? []).Where(p => p.Image != "").DistinctBy(p => p.Image)];

    /// <summary>Its text as the format plays it: older formats have cards from before their errata.</summary>
    public string TextOf(Card c, string format = "") =>
        FormatOf(format) is { Texts: not "" } f && _older.GetValueOrDefault(f.Texts)?.GetValueOrDefault(c.Name) is { } old ? old : Encoding.UTF8.GetString(Texts, c.From, c.Length);

    /// <summary>Whether a format's card pool has the card. No format: every card but Skills and those of Rush Duel.</summary>
    public bool InPool(Format? f, Card c) => (c.Frame != Frame.Skill || f is not null && f.Most.GetValueOrDefault("skill") > 0) && (f is null || f.Any ? !Rush(c) : (c.Pools & f.Bit) != 0);

    /// <summary>How many copies a deck of the format may hold. 0: Forbidden, or not in the format.</summary>
    public int LimitOf(Format? f, Card c)
    {
        if (f is null) return 3;
        if (!InPool(f, c)) return 0;
        if (c.Legend) return 1;
        return f.Limits is not null && f.Limits.TryGetValue(c.Name, out var n) ? Math.Min(Math.Max(n, f.Forbidden), f.Copies) : f.Copies;
    }

    /// <summary>The order in which a deck shows and writes its cards.</summary>
    public List<string> InOrder(IEnumerable<string> ids) => [.. ids.OrderBy(id => Get(id) is { } c ? (int)c.Frame : 99).ThenByDescending(id => Get(id)?.Level ?? 0).ThenBy(id => Get(id)?.Rank ?? 0).ThenBy(id => id, StringComparer.Ordinal)];
}
