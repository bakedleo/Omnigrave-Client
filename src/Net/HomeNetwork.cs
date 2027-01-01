namespace Omnigrave;

/// <summary>Lobbies on the home network, over the duels on this PC (<see cref="LocalDuels"/>): what this PC has open to it, and the hosts it hears.</summary>
public static class HomeNetwork
{
    /// <summary>Rooms of this PC that are open to the network, each with the same lobby on the server, or nothing.</summary>
    public static Dictionary<string, string> Lobbies { get; private set; } = [];
    /// <summary>What a friend types to find this PC while a lobby is open to the network.</summary>
    public static List<string> Addresses { get; private set; } = [];
    /// <summary>Hosts heard lately: at, name, games (id, version), lobbies (roomId, gameId, name, formatId, bestOf, taken, seats, locked, host, online).</summary>
    public static List<J> Hosts { get; private set; } = [];
    /// <summary>The host whose lobby this player joined, "IP:PORT".</summary>
    public static string? At { get; private set; }

    static void Take(J said) { Lobbies = said["lobbies"].Pairs.ToDictionary(p => p.Name, p => p.Value.Str); Addresses = said["addresses"].Strings; }

    /// <summary>What this PC has open.</summary>
    public static async Task Look() { if (LocalDuels.Ready) Take(await LocalDuels.Raw("GET", "/api/v1/lan")); else (Lobbies, Addresses, Hosts) = ([], [], []); }
    /// <summary>The hosts around.</summary>
    public static async Task Listen() { if (LocalDuels.Ready) Hosts = (await LocalDuels.Raw("GET", "/api/v1/lan/hosts"))["hosts"].ToList(); }

    /// <summary>Opens a room of this PC to the network, for as long as this player is in it.</summary>
    public static async Task Open(string room, string? online) => Take(await LocalDuels.Raw("POST", "/api/v1/lan", new Body { ["roomId"] = room, ["online"] = online }));

    /// <summary>Looks for a host at an address the player typed. It stays among the hosts from then on.</summary>
    public static async Task<J> Find(string at)
    {
        var host = await LocalDuels.Raw("POST", "/api/v1/lan/hosts", new Body { ["at"] = at });
        Hosts = [.. Hosts.Where(h => h["at"].Str != host["at"].Str), host];
        return host;
    }

    /// <summary>The line to a host, for its rooms.</summary>
    public static void Go(string at)
    {
        if (At == at && Play.Host.On) return;
        Play.Host.Stop();
        At = at;
        Play.Host.Start();
    }

    public static void Leave() { Play.Host.Stop(); At = null; }

    /// <summary>Has this lobby, on the server or here, a place where the network can join it?</summary>
    public static bool Shows(string room) => Lobbies.Any(l => l.Key == room || l.Value == room);

    /// <summary>The hosts' lobbies of a game as rows like the server's. One that is on the server too is in its list and joined there.</summary>
    public static List<J> Rows(string game, List<J> rooms)
    {
        List<J> rows = [];
        var mine = Session.Game(game)["version"].Str;
        foreach (var h in Hosts)
            foreach (var l in h["lobbies"])
            {
                if (l["gameId"].Str != game || l["online"].Str is { Length: > 0 } on && rooms.Any(r => r["roomId"].Str == on)) continue;
                var host = l["host"].Or(h["name"].Str);
                var seats = Enumerable.Range(0, Math.Clamp(l["seats"].Int, 1, 8)).Select(i => new Body { ["seat"] = i, ["name"] = i >= l["taken"].Int ? null : i == 0 ? host : "Player", ["playerId"] = i == 0 ? "host" : null }).ToList();
                rows.Add(J.Of(new Body
                {
                    ["roomId"] = l["roomId"].Str, ["gameId"] = game, ["name"] = l["name"].Str, ["formatId"] = l["formatId"].Str, ["bestOf"] = l["bestOf"].IntOr(1), ["phase"] = "waiting", ["hostId"] = "host", ["seats"] = seats,
                    ["locked"] = l["locked"].Bool, ["open"] = true, ["watchers"] = "anyone", ["lan"] = h["at"].Str, ["pc"] = h["name"].Str, ["same"] = h["games"].Any(g => g["id"].Str == game && g["version"].Str == mine)
                }));
            }
        return rows;
    }
}
