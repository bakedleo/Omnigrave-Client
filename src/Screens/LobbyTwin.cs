namespace Omnigrave.Screens;

/// <summary>
/// A lobby that anyone may join is open twice on a PC that can run duels: on the server, and here for the home network. The first guest decides
/// which one goes on, and the other closes. The host sees one lobby: the server's, until someone came over the network or the server is away.
/// </summary>
public static class LobbyTwin
{
    // Not tried again every few seconds.
    static readonly HashSet<string> Refused = [];
    static bool _busy;
    static double _next;

    /// <summary>Something changed: looks at once.</summary>
    public static void Soon() => _next = 0;

    /// <summary>Once a frame.</summary>
    public static void Pump(double delta)
    {
        if ((_next -= delta) > 0) return;
        _next = 3;
        if (_busy || !LocalDuels.Installed || !Session.In) return;
        if (HomeNetwork.Lobbies.Count > 0 || Rooms.All.Any(Hosts)) Look();
    }

    static bool Hosts(J r) => r["phase"].Str == "waiting" && r["open"].Bool && r["hostId"].Str == Rooms.Me && Rooms.Seated(r) && Play.Of(r["roomId"].Str) != Play.Host;
    /// <summary>A guest or a bot has a seat.</summary>
    static bool Taken(J r) => r["seats"].Any(s => (s["name"].Str != "" || s["bot"].Bool) && s["playerId"].Str != Rooms.Me);
    static bool Same(J a, J b) => a["formatId"].Str == b["formatId"].Str && Rooms.Games(a) == Rooms.Games(b) && a["delay"].Int == b["delay"].Int && a["turnTime"].Int == b["turnTime"].Int;
    static string Id(J r) => r["roomId"].Str;
    static bool Copies(J r) => !Refused.Contains(Id(r)) && (!r["locked"].Bool || Rooms.Password(Id(r)) is not null);

    /// <summary>The same lobby once more, on the other side.</summary>
    static async Task<J> Copy(J r, PlayLine to)
    {
        var password = r["locked"].Bool ? Rooms.Password(Id(r)) : null;
        var made = await to.Ask("room.create", new Body
        {
            ["keepLobby"] = true, ["gameId"] = r["gameId"].Str, ["formatId"] = r["formatId"].Str, ["open"] = true, ["password"] = password, ["name"] = r["name"].Str is { Length: > 0 } name ? name : null, ["games"] = Rooms.Games(r),
            ["watchers"] = r["watchers"].Str is "friends" or "" ? "none" : r["watchers"].Str, ["delay"] = r["delay"].None ? null : r["delay"].Int, ["turnTime"] = r["turnTime"].None ? null : r["turnTime"].Int
        });
        Play.Put(Id(made), to);
        Rooms.Made(made, password ?? "");
        return made;
    }

    static async Task Close(string room, string? to)
    {
        var line = Play.Of(room);
        Rooms.Lose(room);
        try { await line.Ask("room.exit", new Body { ["roomId"] = room, ["close"] = to }); } catch (ApiError) { }
    }

    /// <summary>The host stands in this lobby and is to stand in the other.</summary>
    static void Move(J from, J to)
    {
        if (Route.Now is not Lobby { Parts: [var at, ..] } shown || at != Id(from)) return;
        Lobby.Carry = shown.Chosen;
        Route.Go($"/{to["gameId"].Str}/lobby/{Id(to)}");
    }

    /// <summary>The host leaves a lobby: its twin goes too.</summary>
    public static async Task Left(string room)
    {
        Refused.Add(room);
        foreach (var (here, online) in HomeNetwork.Lobbies) if (online == room) { Refused.Add(here); await Close(here, null); }
    }

    static async void Look()
    {
        _busy = true;
        try
        {
            if (!await LocalDuels.Want() || !Play.Pc.Open) return;
            await HomeNetwork.Look();
            var server = Play.Open && !Outage.On;
            var here = Rooms.All.Where(r => Play.Of(Id(r)) == Play.Pc && Hosts(r)).ToList();
            foreach (var r in here)
            {
                var open = HomeNetwork.Lobbies.TryGetValue(Id(r), out var online);
                // Made while the server was away: open to the network alone.
                if (!open && !Refused.Contains(Id(r))) { Refused.Add(Id(r)); await HomeNetwork.Open(Id(r), null); Refused.Remove(Id(r)); Rooms.Say(r); continue; }
                if (!open) continue;
                var twin = online is { Length: > 0 } ? Rooms.Get(online) : default;
                if (!server) { if (!twin.None) { Move(twin, r); } continue; }
                // The server is back, or the guest from the network left again: open on both once more.
                if (!twin.None || Taken(r) || !Copies(r)) continue;
                Refused.Add(Id(r));
                var made = await Copy(r, Play.Server);
                await HomeNetwork.Open(Id(r), Id(made));
                Refused.Remove(Id(r));
                Move(r, made);
                return;
            }
            if (!server) return;
            foreach (var r in Rooms.All.Where(r => Play.Of(Id(r)) == Play.Server).ToList())
            {
                var twin = here.FirstOrDefault(x => HomeNetwork.Lobbies.GetValueOrDefault(Id(x)) == Id(r));
                if (!Hosts(r) || Taken(r)) { if (!twin.None) await Close(Id(twin), "server"); }
                else if (!twin.None && Taken(twin))
                {
                    // Refused when someone sat down on the server just now: the next look sees them.
                    await Play.Server.Ask("room.exit", new Body { ["roomId"] = Id(r), ["close"] = "lan" });
                    Move(r, twin);
                    Rooms.Lose(Id(r));
                }
                else if (!twin.None) { if (!Same(twin, r)) await Play.Pc.Ask("room.configure", new Body { ["roomId"] = Id(twin), ["formatId"] = r["formatId"].Str, ["games"] = Rooms.Games(r), ["delay"] = r["delay"].Int, ["turnTime"] = r["turnTime"].Int }); }
                else if (LocalDuels.Fits(r["gameId"].Str) && Copies(r))
                {
                    Refused.Add(Id(r));
                    var made = await Copy(r, Play.Pc);
                    try { await HomeNetwork.Open(Id(made), Id(r)); } catch (ApiError) { await Close(Id(made), null); throw; }
                    Refused.Remove(Id(r));
                    Rooms.Say(r);
                }
            }
        }
        // The lobby on the server goes on without the network.
        catch (ApiError e) { Godot.GD.Print("home network lobby: ", e.Message); }
        finally { _busy = false; }
    }
}
