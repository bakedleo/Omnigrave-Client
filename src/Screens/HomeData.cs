using Godot;

namespace Omnigrave.Screens;

/// <summary>A finished duel of the player who is signed in.</summary>
public sealed class DuelRecord(J j)
{
    public readonly string Id = j["id"].Str, Deck = j["deck"].Str, DeckId = j["deckId"].Str, Replay = j["replay"].Str, Result = j["result"].Str;
    public readonly bool Bot = j["vsBot"].Bool, First = j["first"].Bool;
    public readonly DateTime At = (j["at"].Time ?? default).LocalDateTime;
    public readonly int Seconds = j["seconds"].Int;
    /// <summary>"Bot · Hard" or a player's name.</summary>
    public readonly string Opponent = j["vsBot"].Bool && !j["opponent"].Str.StartsWith("Bot") ? "Bot · " + j["opponent"].Str : j["opponent"].Str;
    public bool Won => Result == "win";
    public bool Lost => Result == "loss";
}

/// <summary>Wins, losses and the share won. Draws count for neither.</summary>
public readonly record struct Tally(int Wins, int Losses)
{
    public Tally(IEnumerable<DuelRecord> list) : this(list.Count(r => r.Won), list.Count(r => r.Lost)) { }
    public int? Rate => Wins + Losses == 0 ? null : (int)Math.Round(100.0 * Wins / (Wins + Losses), MidpointRounding.AwayFromZero);
    public string Percent => Rate is { } r ? r + "%" : "–";
    public Color Ink => Rate is not { } r ? Look.Text : r >= 50 ? Look.Green : Look.Red2;
    public override string ToString() => $"{Wins}-{Losses}";
}

/// <summary>Today and the six days before it.</summary>
public sealed class DuelWeek
{
    public readonly List<DuelRecord> Duels;
    public readonly Tally All, Bots, Players, First, Second;
    public readonly string? Best;
    public readonly int? Minutes;
    /// <summary>Oldest day first.</summary>
    public readonly (string Day, int Wins, int Losses)[] Days = new (string, int, int)[7];

    public DuelWeek(IEnumerable<DuelRecord> all)
    {
        var from = DateTime.Today.AddDays(-6);
        Duels = all.Where(r => r.At >= from).ToList();
        All = new(Duels); Bots = new(Duels.Where(r => r.Bot)); Players = new(Duels.Where(r => !r.Bot)); First = new(Duels.Where(r => r.First)); Second = new(Duels.Where(r => !r.First));
        Best = Duels.GroupBy(r => r.Deck).Select(g => (g.Key, T: new Tally(g))).OrderByDescending(x => x.T.Wins).ThenBy(x => x.T.Losses).Select(x => x.Key).FirstOrDefault();
        if (Duels.Count > 0) Minutes = Math.Max(1, (int)Math.Round(Duels.Average(r => r.Seconds) / 60));
        for (var i = 0; i < 7; i++)
        {
            var day = from.AddDays(i);
            var t = new Tally(Duels.Where(r => r.At.Date == day));
            Days[i] = (day.DayOfWeek.ToString()[..1], t.Wins, t.Losses);
        }
    }
}

/// <summary>What the first pages show, kept between visits so that they open filled and only then look for news.</summary>
public static class HomeData
{
    static readonly Dictionary<string, List<DuelRecord>> Known = [];
    static readonly Dictionary<string, string> Raw = [];
    static string _of = "";

    /// <summary>The duels of a game, newest first. Null until they have been loaded once.</summary>
    public static List<DuelRecord>? Duels(string game) { Mine(); return Known.GetValueOrDefault(game); }

    /// <summary>Asks the server for the duels of a game. True when something is new.</summary>
    public static async Task<bool> Load(string game)
    {
        Mine();
        var who = _of;
        var got = (await Api.Get("/me/results?game=" + Api.Part(game)))["results"];
        Mine();
        if (who != _of || Raw.GetValueOrDefault(game) == got.Raw) return false;
        Raw[game] = got.Raw;
        Known[game] = got.Select(r => new DuelRecord(r)).OrderByDescending(r => r.At).ToList();
        return true;
    }

    /// <summary>Another player signed in: nothing of the last one stays.</summary>
    static void Mine()
    {
        if (_of == Session.Name) return;
        _of = Session.Name; Known.Clear(); Raw.Clear();
    }

    /// <summary>The record of one deck over all loaded duels. Null when it was never played.</summary>
    public static Tally? Of(string game, J deck)
    {
        string id = deck["id"].Str, name = deck["name"].Str;
        var list = Duels(game)?.Where(r => r.DeckId != "" ? r.DeckId == id : r.Deck == name).ToList();
        return list is { Count: > 0 } ? new Tally(list) : null;
    }

    public static string Format(string game, string id) => Session.Game(game)["formats"].FirstOrDefault(f => f["id"].Str == id) is { None: false } f ? f["name"].Str : id;

    /// <summary>"12 min ago", "1 h ago", "Yesterday", "3 d ago".</summary>
    public static string Ago(DateTime at)
    {
        var m = Math.Max(1, (int)Math.Round((DateTime.Now - at).TotalMinutes));
        if (m < 60) return $"{m} min ago";
        if (m < 24 * 60) return $"{(int)Math.Round(m / 60.0)} h ago";
        var d = (int)Math.Round(m / 1440.0);
        return d == 1 ? "Yesterday" : $"{d} d ago";
    }

    public static string Number(int n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The shape of a game's cards: width over height, and the round of the corners as a share of the width.</summary>
    public static async Task<(float Ratio, float Round)> Shape(string game)
    {
        try
        {
            var card = (await Content.Json(game, "client/skin.json"))["card"];
            return card["height"].F > 0 ? (card["width"].F / card["height"].F, card["radius"].F) : (.716f, 0);
        }
        catch (ApiError) { return (.716f, 0); }
    }
}

/// <summary>The player's decks, until the Decks screen's own store is there.</summary>
static class HomeBook
{
    static J _all;
    static string _of = "";
    public static bool Loaded => _of == Session.Name && !_all.None;
    public static async Task<bool> Load() { var got = await Api.Get("/decks"); var news = _of != Session.Name || got.Raw != _all.Raw; _of = Session.Name; _all = got; return news; }
    public static List<J> Of(string game)
    {
        if (!Loaded) return [];
        var order = _all["orders"].FirstOrDefault(o => o["game"].Str == game)["ids"].Strings;
        return _all["decks"].Where(d => d["game"].Str == game && !d["deleted"].Bool).OrderBy(d => d["syncedFrom"].None ? 0 : 1).ThenBy(d => order.IndexOf(d["id"].Str)).ThenByDescending(d => d["changedAt"].Str, StringComparer.Ordinal).ToList();
    }
    public static async Task Arrange(string game, List<string> ids) { await Api.Put("/decks/order/" + Api.Part(game), new Body { ["ids"] = ids }); await Load(); }
}
