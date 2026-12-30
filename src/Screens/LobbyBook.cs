namespace Omnigrave.Screens;

/// <summary>A deck of the <see cref="DeckBook"/> as the lobby shows it: its parts read once, and how they are sided.</summary>
public sealed class MyDeck
{
    public readonly J Data;
    public readonly string Id = "", Game = "", Name = "", Format = "";
    /// <summary>Whose deck it is, when it came with a friend's shared decks.</summary>
    public readonly string Source = "";
    public readonly long Rev;
    public readonly Zones Zones = [];
    /// <summary>The parts after siding, when cards changed places.</summary>
    public readonly Zones? Sided;
    public Zones Played => Sided ?? Zones;
    public MyDeck() { }
    public MyDeck(J d) { (Data, Id, Game, Name, Format, Source, Rev) = (d, d["id"].Str, d["game"].Str, d["name"].Str, d["format"].Str, d["syncedFrom"].Str, d["rev"].Long); Zones = Zones.From(d["zones"]); Sided = DeckBook.Sided(d); }
}

/// <summary>The player's decks for the lobby.</summary>
public static class MyDecks
{
    public static MyDeck? Get(string id) => DeckBook.Get(id) is { None: false } d ? new(d) : null;
    public static List<MyDeck> Of(string game) => [.. DeckBook.Of(game).Select(d => new MyDeck(d))];
    public static bool IsSide(string game, string zone) => DeckBook.IsSide(zone) || DeckBook.IsSide(Session.Game(game)["zones"].FirstOrDefault(z => z["id"].Str == zone)["name"].Str);
    /// <summary>A deck without side cards has nothing to swap.</summary>
    public static bool HasSide(MyDeck d) => d.Zones.Any(z => z.Value.Count > 0 && IsSide(d.Game, z.Key));
    /// <summary>Keeps how a deck is sided. The deck as saved again, or null, takes the siding away.</summary>
    public static Task KeepSide(MyDeck d, Zones? sided) => DeckBook.Side(d.Id, sided is null ? [] : DeckBook.SideMoves(d.Zones, sided));
}

/// <summary>Which decks a table takes. The game's own rules decide, so a legal deck saved in another format counts too.</summary>
public sealed class TableFit(string game, Action told)
{
    readonly Dictionary<string, string> _answers = [];
    readonly Once _asked = new();
    public string Format = "";
    string Key(MyDeck d) => $"{Format}|{d.Id}|{d.Rev}|{(d.Sided is null ? "" : string.Join(",", d.Sided.Select(z => z.Key + ":" + string.Join(",", z.Value))))}";

    public async void Ask(List<MyDeck> decks)
    {
        var (format, fresh) = (Format, decks.Where(d => _asked.Due(Key(d))).ToList());
        var keys = fresh.Select(Key).ToList();
        for (var i = 0; i < fresh.Count; i += 100)
        {
            var part = fresh.Skip(i).Take(100).ToList();
            try
            {
                var got = await Api.Post($"/games/{game}/table-decks", new Body { ["format"] = format, ["decks"] = part.Select(d => new Body { ["format"] = d.Format, ["zones"] = d.Played }).ToList() });
                for (var n = 0; n < part.Count; n++) _answers[keys[i + n]] = DeckBook.Missing(got[n].Str) ? "Cards Not Found" : got[n].Str;
            }
            // Without an answer decks of the table's format stay open: the table checks again at Ready.
            catch (ApiError) { foreach (var k in keys.Skip(i)) _asked.Failed(k); break; }
        }
        if (fresh.Count > 0) told();
    }

    public bool Playable(MyDeck d) => _answers.TryGetValue(Key(d), out var no) ? no == "" : d.Format == Format;
    /// <summary>Why the deck cannot be played here, or nothing.</summary>
    public string Why(MyDeck d) => _answers.GetValueOrDefault(Key(d), "");
}
