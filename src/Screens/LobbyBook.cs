namespace Omnigrave.Screens;

/// <summary>A saved deck as lists need it.</summary>
public sealed class MyDeck
{
    public string Id = "", Game = "", Name = "", Format = "", Line = "", Cover = "", ChangedAt = "";
    /// <summary>Whose deck it is, when it came with a friend's shared decks.</summary>
    public string Source = "";
    public long Rev;
    public Dictionary<string, List<string>> Zones = [];
    /// <summary>The parts after siding, when cards changed places.</summary>
    public Dictionary<string, List<string>>? Sided;
    public Dictionary<string, List<string>> Played => Sided ?? Zones;
    public int Cards => Zones.Values.Sum(z => z.Count);
}

/// <summary>The player's decks in step with the server: their own in their order, then the synced ones.</summary>
public static class MyDecks
{
    static readonly Dictionary<string, MyDeck> Decks = [];
    static readonly Dictionary<string, (List<string> Ids, long Rev)> Orders = [];
    static readonly Dictionary<string, (J Moves, long Rev)> Sidings = [];
    static Dictionary<string, string> _backs = [];
    static long? _seq;
    static string _who = "";
    static Task? _loading;
    public static event Action? Changed;
    public static bool Loaded => _seq is not null && _who == Session.Me["id"].Str;

    /// <summary>Takes over what changed. Calls at the same time share one request.</summary>
    public static Task Load() => _loading is { IsCompleted: false } on ? on : _loading = Fetch();

    static async Task Fetch()
    {
        var who = Session.Me["id"].Str;
        if (_who != who) { _who = who; _seq = null; Decks.Clear(); Orders.Clear(); Sidings.Clear(); _backs = []; }
        var got = await Api.Get("/decks" + (_seq is { } s ? "?after=" + s : ""));
        if (_who != who) return;
        var first = _seq is null;
        _seq = got["seq"].Long;
        var changed = first;
        foreach (var d in got["decks"])
        {
            var id = d["id"].Str;
            if (Decks.TryGetValue(id, out var had) && had.Rev >= d["rev"].Long) continue;
            changed = true;
            if (d["deleted"].Bool) { Decks.Remove(id); continue; }
            Decks[id] = new()
            {
                Id = id, Game = d["game"].Str, Name = d["name"].Str, Format = d["format"].Str, Line = d["line"].Str, Cover = d["cover"].Str, ChangedAt = d["changedAt"].Str, Source = d["syncedFrom"].Str, Rev = d["rev"].Long,
                Zones = d["zones"].Pairs.ToDictionary(z => z.Name, z => z.Value.Strings)
            };
        }
        foreach (var o in got["orders"]) if (Orders.GetValueOrDefault(o["game"].Str).Rev < o["rev"].Long) { Orders[o["game"].Str] = (o["ids"].Strings, o["rev"].Long); changed = true; }
        foreach (var o in got["sidings"]) if (Sidings.GetValueOrDefault(o["deck"].Str).Rev < o["rev"].Long) { Sidings[o["deck"].Str] = (o["moves"], o["rev"].Long); changed = true; }
        if (changed) { foreach (var d in Decks.Values) Side(d); Changed?.Invoke(); }
        if (first) try { _backs = (await Api.Get("/decks/backs")).Pairs.ToDictionary(p => p.Name, p => p.Value.Str); } catch (ApiError) { }
    }

    /// <summary>The deck's own card back, a picture of the server under /content/backs. Null for the game's.</summary>
    public static string? Back(string deck) => _backs.GetValueOrDefault(deck);
    public static MyDeck? Get(string id) => Decks.GetValueOrDefault(id);

    public static List<MyDeck> Of(string game)
    {
        var order = Orders.GetValueOrDefault(game).Ids ?? [];
        var at = order.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
        // Decks that are not in the order are newer than it: they come first.
        return [.. Decks.Values.Where(d => d.Game == game).OrderBy(d => d.Source != "").ThenBy(d => at.GetValueOrDefault(d.Id, -1)).ThenByDescending(d => d.ChangedAt, StringComparer.Ordinal)];
    }

    // ---- siding ----
    static void Side(MyDeck d)
    {
        d.Sided = null;
        var moves = Sidings.GetValueOrDefault(d.Id).Moves;
        if (moves.Count == 0) return;
        var now = d.Zones.ToDictionary(z => z.Key, z => z.Value.Select(c => (string?)c).ToList());
        // A card that comes in takes the place of one that went out. A move whose card left the deck since is skipped.
        List<(string Card, string To)> taken = [];
        foreach (var m in moves)
        {
            var (card, from) = (m["card"].Str, m["from"].Str);
            var at = now.TryGetValue(from, out var part) ? part.LastIndexOf(card) : -1;
            if (at < 0) continue;
            part![at] = null;
            taken.Add((card, m["to"].Str));
        }
        foreach (var (card, to) in taken)
        {
            if (!now.TryGetValue(to, out var part)) now[to] = part = [];
            var free = part.IndexOf(null);
            if (free < 0) part.Add(card); else part[free] = card;
        }
        var sided = now.ToDictionary(z => z.Key, z => z.Value.OfType<string>().ToList());
        if (Moves(d.Zones, sided).Count > 0) d.Sided = sided;
    }

    /// <summary>What changed places between a deck as it is saved and as it is sided.</summary>
    public static List<(string Card, string From, string To)> Moves(Dictionary<string, List<string>> saved, Dictionary<string, List<string>> sided)
    {
        static IEnumerable<string> Missing(List<string>? a, List<string>? b) { var left = new List<string>(b ?? []); return (a ?? []).Where(c => !left.Remove(c)).ToList(); }
        var parts = saved.Keys.Union(sided.Keys).ToList();
        var gone = parts.SelectMany(p => Missing(saved.GetValueOrDefault(p), sided.GetValueOrDefault(p)).Select(c => (Card: c, From: p))).ToList();
        List<(string, string, string)> moves = [];
        foreach (var to in parts)
            foreach (var card in Missing(sided.GetValueOrDefault(to), saved.GetValueOrDefault(to)))
            {
                var at = gone.FindIndex(g => g.Card == card);
                if (at < 0) continue;
                moves.Add((card, gone[at].From, to));
                gone.RemoveAt(at);
            }
        return moves;
    }

    public static bool IsSide(string game, string zone) => (zone + " " + Session.Game(game)["zones"].FirstOrDefault(z => z["id"].Str == zone)["name"].Str).Contains("side", StringComparison.OrdinalIgnoreCase);
    /// <summary>A deck without side cards has nothing to swap.</summary>
    public static bool HasSide(MyDeck d) => d.Zones.Any(z => z.Value.Count > 0 && IsSide(d.Game, z.Key));
    public static int CameIn(MyDeck d) => d.Sided is null ? 0 : Moves(d.Zones, d.Sided).Count(m => IsSide(d.Game, m.From) && !IsSide(d.Game, m.To));

    /// <summary>Keeps how a deck is sided. The deck as saved again, or null, takes the siding away.</summary>
    public static async Task KeepSide(MyDeck d, Dictionary<string, List<string>>? sided)
    {
        var moves = sided is null ? [] : Moves(d.Zones, sided).Select(m => new Body { ["card"] = m.Card, ["from"] = m.From, ["to"] = m.To }).ToList();
        var got = await Api.Put($"/decks/{d.Id}/side", new Body { ["moves"] = moves });
        Sidings[d.Id] = (got["moves"], got["rev"].Long);
        Side(d);
        Changed?.Invoke();
    }
}

/// <summary>Which decks a table takes. The game's own rules decide, so a legal deck saved in another format counts too.</summary>
public sealed class TableFit(string game, Action told)
{
    readonly Dictionary<string, string> _answers = [];
    readonly HashSet<string> _asked = [];
    public string Format = "";
    string Key(MyDeck d) => $"{Format}|{d.Id}|{d.Rev}|{(d.Sided is null ? "" : string.Join(",", d.Sided.Select(z => z.Key + ":" + string.Join(",", z.Value))))}";

    public async void Ask(List<MyDeck> decks)
    {
        var (format, fresh) = (Format, decks.Where(d => _asked.Add(Key(d))).ToList());
        var keys = fresh.Select(Key).ToList();
        for (var i = 0; i < fresh.Count; i += 100)
        {
            var part = fresh.Skip(i).Take(100).ToList();
            try
            {
                var got = await Api.Post($"/games/{game}/table-decks", new Body { ["format"] = format, ["decks"] = part.Select(d => new Body { ["format"] = d.Format, ["zones"] = d.Played }).ToList() });
                for (var n = 0; n < part.Count; n++) _answers[keys[i + n]] = got[n].Str;
            }
            // Without an answer decks of the table's format stay open: the table checks again at Ready.
            catch (ApiError) { foreach (var k in keys.Skip(i)) _asked.Remove(k); break; }
        }
        if (fresh.Count > 0) told();
    }

    public bool Playable(MyDeck d) => _answers.TryGetValue(Key(d), out var no) ? no == "" : d.Format == Format;
    /// <summary>Why the deck cannot be played here, or nothing.</summary>
    public string Why(MyDeck d) => _answers.GetValueOrDefault(Key(d), "");
}
