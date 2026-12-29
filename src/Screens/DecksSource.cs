using Godot;

namespace Omnigrave.Screens;

/// <summary>Another program on this computer that keeps decks of a game. A game gives its own with <see cref="CardGame.Source"/>.</summary>
public interface IDeckSource
{
    string Name { get; }
    /// <summary>What tells whether its decks changed since: the times and sizes of its files. Null when the program is not here. Not on the main thread.</summary>
    string? Stamp();
    /// <summary>Its decks, named as they are there. Null when they can't be read now.</summary>
    Task<List<Deck>?> Read();
}

/// <summary>
/// Automatic Import: the decks of another program become the player's own while its switch on Decks is on. It is looked at every five
/// seconds. A deck that was changed here is kept, and the program's newer one comes beside it. One that was deleted here stays away.
/// </summary>
public partial class DeckSources : Node
{
    static DeckSources? _it;
    /// <summary>Begins to look, once for the whole run of the app.</summary>
    public static void Start() { if (OS.HasFeature("mobile") || _it is not null) return; _it = new(); App.It.AddChild(_it); }

    /// <summary>Whether the game's other program was found on this computer.</summary>
    public static bool Found(string game) => Here.Contains(game);
    static readonly HashSet<string> Here = [];

    public static bool On(string game) => Settings.More.GetValueOrDefault(game + ".source") == "1";
    public static void Set(string game, bool on)
    {
        Settings.More[game + ".source"] = on ? "1" : "0";
        Settings.Save();
        if (on && _it is { } it) it._since = 5;
    }

    double _since = 4;
    bool _busy;
    public override void _Process(double delta)
    {
        if ((_since += delta) < 5 || _busy || !Session.In) return;
        _since = 0;
        Look_();
    }

    async void Look_()
    {
        _busy = true;
        try
        {
            foreach (var game in Session.Games.Select(g => g["id"].Str).ToList())
            {
                if (Games.For(game).Source is not { } source) continue;
                var stamp = await Task.Run(source.Stamp);
                _ = stamp is null ? Here.Remove(game) : Here.Add(game);
                if (stamp is not null && On(game) && Session.In) await Take(game, source, stamp);
            }
        }
        catch (ApiError) { /* no connection: again in five seconds */ }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        finally { _busy = false; }
    }

    // ---- what came from there before, for each account: the name there, our deck, and the cards it came with ----
    static string FileOf(string game) => $"user://source-{game}-{Session.Me["id"].Str}.json";

    static string Print(Zones z) => string.Join('|', z.Where(p => p.Value.Count > 0).OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + ":" + string.Join(',', p.Value.Order(StringComparer.Ordinal))));

    static async Task Take(string game, IDeckSource source, string stamp)
    {
        var (file, who) = (FileOf(game), Session.Me["id"].Str);
        J had;
        try { had = J.File(file); } catch (System.Text.Json.JsonException) { had = default; }
        if (had["stamp"].Str == stamp) return;
        if (await source.Read() is not { } theirs) return;
        await DeckBook.Load();
        if (Session.Me["id"].Str != who) return;
        var links = had["decks"].Pairs.ToDictionary(p => p.Name, p => (Id: p.Value["id"].Str, Print: p.Value["cards"].Str));
        var all = true;
        void Keep(bool done)
        {
            using var f = Godot.FileAccess.Open(file, Godot.FileAccess.ModeFlags.Write);
            f?.StoreString(J.Text(new Body { ["stamp"] = done ? stamp : "", ["decks"] = links.ToDictionary(l => l.Key, l => (object)new Body { ["id"] = l.Value.Id, ["cards"] = l.Value.Print }) }));
        }
        var came = 0;
        try
        {
            foreach (var d in theirs.Where(d => d.Name.Trim() != "").DistinctBy(d => d.Name))
            {
                var print = Print(d.Zones);
                var known = links.TryGetValue(d.Name, out var link);
                if (known && link.Print == print) continue;
                J mine = known ? DeckBook.Get(link.Id) : DeckBook.Of(game).FirstOrDefault(m => m["syncedFrom"].None && string.Equals(m["name"].Str, DeckBook.Cut(d.Name.Trim(), 60), StringComparison.OrdinalIgnoreCase) && Print(Zones.From(m["zones"])) == print);
                if (known && mine.None) { links[d.Name] = (link.Id, print); continue; }
                if (!known && !mine.None) { links[d.Name] = (mine["id"].Str, print); continue; }
                var now = known ? Print(Zones.From(mine["zones"])) : "";
                if (known && now == print) { links[d.Name] = (link.Id, print); continue; }
                if (known && now == link.Print)
                {
                    // The open deck changes under nobody's hands.
                    if (DeckBuilder.Resting(game) == link.Id || Route.Path.StartsWith($"/{game}/deck/{link.Id}", StringComparison.Ordinal)) { all = false; continue; }
                    var next = Deck.From(mine);
                    (next.Zones, next.Line, next.Cover) = (d.Zones, d.Line, d.Cover);
                    await DeckBook.Save(next, mine["rev"].Long);
                    links[d.Name] = (link.Id, print);
                    came++;
                    continue;
                }
                var fresh = d.Copy();
                fresh.Name = DeckBook.FreeName(game, d.Name);
                links[d.Name] = ((await DeckBook.Create(fresh))["id"].Str, print);
                came++;
            }
        }
        catch { Keep(false); throw; }
        Keep(all);
        if (came > 0) App.Say(came == 1 ? $"1 Deck From {source.Name}" : $"{came} Decks From {source.Name}");
    }
}
