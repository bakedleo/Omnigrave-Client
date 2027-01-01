namespace Omnigrave.Screens;

/// <summary>The parts of a deck: card ids by the part's id, a card that is in three times listed three times.</summary>
public sealed class Zones : Dictionary<string, List<string>>
{
    public Zones() { }
    public Zones(IEnumerable<KeyValuePair<string, List<string>>> from) { foreach (var (k, v) in from) this[k] = [.. v]; }
    public static Zones From(J zones) { var z = new Zones(); foreach (var (name, ids) in zones.Pairs) z[name] = ids.Strings; return z; }
    public List<string> Part(string id) => TryGetValue(id, out var had) ? had : this[id] = [];
    public IEnumerable<string> All => Values.SelectMany(v => v);
    public int Cards => Values.Sum(v => v.Count);
    public bool Same(Zones o) => Keys.Union(o.Keys).All(k => (TryGetValue(k, out var a) ? a : []).SequenceEqual(o.TryGetValue(k, out var b) ? b : []));
}

/// <summary>A deck as a screen changes it. `Id` is empty until it is saved for the first time.</summary>
public sealed class Deck
{
    public string Id = "", Game = "", Name = "New Deck", Format = "", Line = "";
    public string? Cover;
    public Zones Zones = [];
    public DateTimeOffset ChangedAt;
    public static Deck From(J d) => new() { Id = d["id"].Str, Game = d["game"].Str, Name = d["name"].Str, Format = d["format"].Str, Line = d["line"].Str, Cover = d["cover"].None ? null : d["cover"].Str, Zones = Zones.From(d["zones"]), ChangedAt = d["changedAt"].Time ?? default };
    public Deck Copy() { var d = (Deck)MemberwiseClone(); d.Zones = new(Zones); return d; }
    /// <summary>As the server's list has it, so that parts made for saved decks can show one that is not.</summary>
    public J ToJ() => J.Of(new Body { ["id"] = Id, ["game"] = Game, ["name"] = Name, ["format"] = Format, ["line"] = Line, ["cover"] = Cover, ["zones"] = Zones });
}

/// <summary>One card that plays in another part of its deck.</summary>
public readonly record struct SideMove(string Card, string From, string To);

/// <summary>
/// The player's decks of all games, kept in step with the server. Every save names the change it was made on: a deck that was changed
/// on another device meanwhile is kept, and ours becomes a new deck. Lists hold the server's own objects: id, game, name, format, line,
/// cover, zones, changedAt, rev, syncedFrom.
/// </summary>
public static class DeckBook
{
    static readonly Dictionary<string, J> Decks = [];
    static readonly Dictionary<string, (List<string> Ids, long Rev)> Orders = [];
    static readonly Dictionary<string, J> Sidings = [];
    static Dictionary<string, string> _backs = [];
    static long _seq = -1;
    static string _who = "";
    static Task? _loading;

    /// <summary>A deck, an order or a card back changed, here or on another device. Take the handler away when your control leaves the tree.</summary>
    public static event Action? Changed;
    /// <summary>The server names a card the game does not have by its number only.</summary>
    public static bool Missing(string problem) => problem.StartsWith("Unknown card ");
    /// <summary>False until the decks were read once.</summary>
    public static bool Known => _seq >= 0 && _who == Session.Me["id"].Str;

    /// <summary>Takes over what changed on the server. Calls at the same time share one request.</summary>
    public static Task Load()
    {
        Reset();
        if (_loading is { IsCompleted: false } on) return on;
        return _loading = Fetch();
    }

    static void Reset()
    {
        var me = Session.Me["id"].Str;
        if (me == _who) return;
        _who = me; _seq = -1; _loading = null;
        Decks.Clear(); Orders.Clear(); Sidings.Clear(); _backs = [];
    }

    static DeckBook() => Changed += () => { if (_due || !LocalDuels.Can) return; _due = true; App.It.GetTree().CreateTimer(2).Timeout += () => { _due = false; if (Known && !Outage.On) Outage.Keep("GET", "/api/v1/decks", System.Text.Encoding.UTF8.GetBytes(J.Text(All))); }; };
    static bool _due;
    /// <summary>Everything as the server would say it, for a start without the server.</summary>
    static Body All => new() { ["seq"] = _seq, ["decks"] = Decks.Values.ToList(), ["orders"] = Orders.Select(o => new Body { ["game"] = o.Key, ["ids"] = o.Value.Ids, ["rev"] = o.Value.Rev }).ToList(), ["sidings"] = Sidings.Values.ToList() };

    static async Task Fetch()
    {
        var who = _who;
        var first = _seq < 0;
        if (!first && Outage.On) return;
        var got = await Api.Get("/decks" + (first ? "" : "?after=" + _seq));
        if (who != _who) return;
        _seq = got["seq"].Long;
        var changed = first;
        foreach (var d in got["decks"])
        {
            var id = d["id"].Str;
            if (Decks.TryGetValue(id, out var had) && had["rev"].Long >= d["rev"].Long) continue;
            if (d["deleted"].Bool) Decks.Remove(id); else Decks[id] = d;
            changed = true;
        }
        foreach (var o in got["orders"]) if (!Orders.TryGetValue(o["game"].Str, out var had) || had.Rev < o["rev"].Long) { Orders[o["game"].Str] = (o["ids"].Strings, o["rev"].Long); changed = true; }
        foreach (var s in got["sidings"]) if (!Sidings.TryGetValue(s["deck"].Str, out var had) || had["rev"].Long < s["rev"].Long) { Sidings[s["deck"].Str] = s; changed = true; }
        if (changed) Changed?.Invoke();
        if (first) { _ = LoadBacks(); _ = Drafts.Send(); }
    }

    /// <summary>A game's decks: the player's own before the synced ones, each in the player's order. Decks newer than that order come first.</summary>
    public static List<J> Of(string game)
    {
        var order = Orders.TryGetValue(game, out var o) ? o.Ids : [];
        var at = new Dictionary<string, int>();
        for (var i = 0; i < order.Count; i++) at[order[i]] = i;
        return [.. Decks.Values.Where(d => d["game"].Str == game).OrderBy(d => d["syncedFrom"].None ? 0 : 1).ThenBy(d => at.GetValueOrDefault(d["id"].Str, -1)).ThenByDescending(d => d["changedAt"].Time ?? default)];
    }

    /// <summary>One deck as last heard of. Empty when it is gone.</summary>
    public static J Get(string id) => Decks.GetValueOrDefault(id);

    /// <summary>Puts these decks in this order; decks that are not named keep their places. Shows at once and goes back when the server refuses.</summary>
    public static async Task Arrange(string game, IEnumerable<string> ids)
    {
        var some = ids.ToList();
        var moved = some.ToHashSet();
        var next = new Queue<string>(some);
        var all = Of(game).Select(d => d["id"].Str).Select(id => moved.Contains(id) && next.Count > 0 ? next.Dequeue() : id).ToList();
        var had = Orders.TryGetValue(game, out var before);
        Orders[game] = (all, before.Rev);
        Changed?.Invoke();
        try { var saved = await Api.Put("/decks/order/" + Api.Part(game), new Body { ["ids"] = all }); if (Orders[game].Rev < saved["rev"].Long) Orders[game] = (saved["ids"].Strings, saved["rev"].Long); }
        catch (ApiError)
        {
            if (ReferenceEquals(Orders[game].Ids, all)) { if (had) Orders[game] = before; else Orders.Remove(game); Changed?.Invoke(); }
            throw;
        }
    }

    static Body Sent(Deck d, long on) => new() { ["game"] = d.Game, ["name"] = d.Name, ["format"] = d.Format, ["zones"] = d.Zones, ["cover"] = d.Cover, ["line"] = d.Line, ["base"] = on };
    static J Put(J d) { Decks[d["id"].Str] = d; Changed?.Invoke(); return d; }

    /// <summary>Saves a new deck and returns it as the server has it.</summary>
    public static async Task<J> Create(Deck deck) { Reset(); return Put(await Api.Put("/decks/" + NewId(), Sent(deck, 0))); }

    /// <summary>Saves a deck that was changed from revision `on`. When it was changed elsewhere since, both are kept: the answer is then a copy with another id.</summary>
    public static async Task<J> Save(Deck deck, long on)
    {
        try { return Put(await Api.Put("/decks/" + deck.Id, Sent(deck, on))); }
        catch (ApiError e) when (e.Code == "deck_changed")
        {
            var ours = deck.Copy();
            ours.Name = Cut(deck.Name, 53) + " (copy)";
            var copy = await Create(ours);
            App.Say($"Changed on another device too. Yours is saved as \"{ours.Name}\".");
            try { await Load(); } catch (ApiError) { }
            return copy;
        }
    }

    /// <summary>Deletes a deck, but not one that was changed since the player saw it.</summary>
    public static async Task Remove(string id)
    {
        var shown = Get(id)["rev"].Long;
        await Load();
        var d = Get(id);
        if (d.None) return;
        if (shown != 0 && shown != d["rev"].Long) throw new ApiError("deck_changed", "It was changed on another device. Look at it again.", 409);
        await Api.Delete($"/decks/{id}?on={d["rev"].Long}");
        Decks.Remove(id);
        Changed?.Invoke();
    }

    /// <summary>A name no deck of the game has yet: "Name", else "Name (2)", "Name (3)".</summary>
    public static string FreeName(string game, string name)
    {
        var taken = Of(game).Select(d => d["name"].Str.ToLowerInvariant()).ToHashSet();
        name = Cut(name.Trim(), 60);
        if (name == "") name = "New Deck";
        if (!taken.Contains(name.ToLowerInvariant())) return name;
        for (var i = 2; ; i++) { var n = $"{Cut(name, 54)} ({i})"; if (!taken.Contains(n.ToLowerInvariant())) return n; }
    }
    internal static string Cut(string s, int most) => s.Length <= most ? s : s[..most];

    // ---- side decks ----
    /// <summary>The parts a duel is played with: as the player sided them, else as they are saved.</summary>
    public static Zones Played(J deck) => Sided(deck) ?? Zones.From(deck["zones"]);

    /// <summary>The parts as they are sided until the player puts the original back. Null when nothing is swapped.</summary>
    public static Zones? Sided(J deck)
    {
        if (!Sidings.TryGetValue(deck["id"].Str, out var s) || s["moves"].Count == 0) return null;
        var saved = Zones.From(deck["zones"]);
        var now = ApplySiding(saved, s["moves"].Select(m => new SideMove(m["card"].Str, m["from"].Str, m["to"].Str)));
        return SideMoves(saved, now).Count > 0 ? now : null;
    }
    /// <summary>How many cards came in from a side part.</summary>
    public static int SidedBy(J deck) => Sided(deck) is { } now ? SideMoves(Zones.From(deck["zones"]), now).Count(m => IsSide(m.From) && !IsSide(m.To)) : 0;
    public static bool IsSide(string part) => part.Contains("side", StringComparison.OrdinalIgnoreCase);

    /// <summary>Keeps the swaps beside the saved deck. No moves put the original back.</summary>
    public static async Task Side(string id, IEnumerable<SideMove> moves)
    {
        var saved = await Api.Put($"/decks/{id}/side", new Body { ["moves"] = moves.Select(m => new Body { ["card"] = m.Card, ["from"] = m.From, ["to"] = m.To }).ToList() });
        if (!Sidings.TryGetValue(id, out var had) || had["rev"].Long < saved["rev"].Long) Sidings[id] = saved;
        Changed?.Invoke();
    }

    /// <summary>What changed places between a deck as it is saved and as it is sided.</summary>
    public static List<SideMove> SideMoves(Zones saved, Zones sided)
    {
        static List<string> Missing(List<string> a, List<string> b) { var left = b.ToList(); return a.Where(id => !left.Remove(id)).ToList(); }
        static List<string> Part(Zones z, string p) => z.TryGetValue(p, out var v) ? v : [];
        var parts = saved.Keys.Union(sided.Keys).ToList();
        var gone = parts.SelectMany(p => Missing(Part(saved, p), Part(sided, p)).Select(c => (Card: c, From: p))).ToList();
        List<SideMove> res = [];
        foreach (var to in parts)
            foreach (var card in Missing(Part(sided, to), Part(saved, to)))
            {
                var at = gone.FindIndex(g => g.Card == card);
                if (at < 0) continue;
                res.Add(new(card, gone[at].From, to));
                gone.RemoveAt(at);
            }
        return res;
    }

    /// <summary>A deck with its swaps: a card that comes in takes the place of one that went out. A move whose card is no longer there is left out.</summary>
    public static Zones ApplySiding(Zones saved, IEnumerable<SideMove> moves)
    {
        var now = saved.ToDictionary(p => p.Key, p => p.Value.Select(id => (string?)id).ToList());
        List<SideMove> taken = [];
        foreach (var m in moves)
        {
            var at = now.TryGetValue(m.From, out var from) ? from.LastIndexOf(m.Card) : -1;
            if (at < 0) continue;
            from![at] = null;
            taken.Add(m);
        }
        foreach (var m in taken)
        {
            if (!now.TryGetValue(m.To, out var to)) now[m.To] = to = [];
            var at = to.IndexOf(null);
            if (at < 0) to.Add(m.Card); else to[at] = m.Card;
        }
        return new(now.Select(p => new KeyValuePair<string, List<string>>(p.Key, [.. p.Value.OfType<string>()])));
    }

    // ---- card backs ----
    /// <summary>The path of the deck's own card back for <see cref="Art.Get"/>, or null when it has the game's.</summary>
    public static string? BackOf(string deck) => _backs.TryGetValue(deck, out var id) ? "/content/backs/" + id : null;
    static async Task LoadBacks()
    {
        try { _backs = (await Api.Get("/decks/backs")).Pairs.ToDictionary(p => p.Name, p => p.Value.Str); Changed?.Invoke(); } catch (ApiError) { }
    }
    /// <summary>Gives a deck its own back, a JPEG of at most 400 kB, or with null the game's again.</summary>
    public static async Task SetBack(string deck, byte[]? jpeg)
    {
        var got = jpeg is null ? await Api.Delete($"/decks/{deck}/back") : await Api.Put($"/decks/{deck}/back", new Body { ["picture"] = Convert.ToBase64String(jpeg) });
        if (got["id"].None) _backs.Remove(deck); else _backs[deck] = got["id"].Str;
        Changed?.Invoke();
    }

    internal static string NewId() => Guid.NewGuid().ToString();
}
