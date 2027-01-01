using Godot;

namespace Omnigrave.Screens;

/// <summary>
/// The rooms this player sits in or watches, whatever screen is open: their last state, joining, leaving, invitations and the way into the duel.
/// Lobbies, the friends list and Home read from here.
/// </summary>
public static class Rooms
{
    static readonly Dictionary<string, J> Known = [];
    static readonly Dictionary<string, string> Passwords = [];
    /// <summary>Rooms joined as a spectator.</summary>
    public static readonly HashSet<string> Watching = [];
    /// <summary>What each line said on opening: playerId and the games with their bots.</summary>
    static readonly Dictionary<PlayLine, J> Welcomes = [];
    /// <summary>The server's, or while it is away this PC's.</summary>
    public static J Welcome => Welcomes.GetValueOrDefault(Outage.On ? Play.Pc : Play.Server) is { None: false } first ? first : Welcomes.GetValueOrDefault(Outage.On ? Play.Server : Play.Pc);
    public static string Me => Welcome["playerId"].Or(Session.Me["id"].Str);

    /// <summary>A room changed.</summary>
    public static event Action<J>? Changed;
    /// <summary>The list should be read again: the line came back, or a room went away.</summary>
    public static event Action? Stale;
    public static event Action<J>? Invited;

    static bool _started;
    public static void Start()
    {
        if (_started) return;
        _started = true;
        Play.Got += Take;
    }

    /// <summary>Someone else signs in, or nobody.</summary>
    public static void Forget() { Known.Clear(); Passwords.Clear(); Watching.Clear(); Welcomes.Clear(); }

    static void Take(string type, J body)
    {
        switch (type)
        {
            case "welcome":
                Welcomes[Play.From] = body;
                // A room that is shown is joined again after a break. The duel does that for its own.
                if (Route.Now is Lobby { Parts: [var shown, ..] } && Known.ContainsKey(shown) && Play.Its(shown)) _ = Again(shown);
                else if (Known.Values.FirstOrDefault(r => r["phase"].Str == "waiting" && Seated(r) && Play.Its(r["roomId"].Str)) is { None: false } own) _ = Again(own["roomId"].Str);
                LobbyTwin.Soon();
                Stale?.Invoke();
                break;
            case "room.state": Put(body); break;
            case "room.invited": Invited?.Invoke(body); break;
            case "room.closed":
                if (body["to"].Str is "lan" or "server") App.Say(body["to"].Str == "lan" ? "The lobby moved to the host's home network." : "The lobby moved to the server.");
                Drop(body["roomId"].Str);
                Stale?.Invoke();
                break;
        }
    }

    static async Task Again(string id)
    {
        try { Put(await Play.Ask("room.join", new Body { ["roomId"] = id, ["watch"] = Watching.Contains(id), ["password"] = Passwords.GetValueOrDefault(id) })); }
        catch (ApiError e) when (e.Code == "room_busy")
        {
            // Its duel works on something long: the place is still there.
            await Task.Delay(3000);
            if (Play.OpenFor(id) && !Get(id).None && Route.Now is not Duel.DuelScreen) await Again(id);
        }
        // The one here for the home network is opened on the server again (LobbyTwin).
        catch (ApiError e) when (e.Code != "offline" && HomeNetwork.Lobbies.ContainsValue(id)) { Drop(id); LobbyTwin.Soon(); }
        catch (ApiError e) when (e.Code != "offline" && Get(id) is { None: false } had && Alone(had)) { await Anew(id, had); }
        catch (ApiError e) when (e.Code != "offline") { Drop(id); App.Say(e.Message, true); Stale?.Invoke(); }
        catch (ApiError) { }
    }

    /// <summary>Nobody but this player, and perhaps a bot, waits in this lobby.</summary>
    static bool Alone(J room) => room["phase"].Str == "waiting" && room["hostId"].Str == Me && Seated(room) && room["seats"].All(s => s["name"].Str == "" || s["bot"].Bool || s["playerId"].Str == Me) && room["spectators"].Count == 0;

    /// <summary>The server closes a lobby when the only player's line breaks, as when a phone shows another app for a while: the same one is opened again.</summary>
    static async Task Anew(string id, J had)
    {
        var password = Passwords.GetValueOrDefault(id, "");
        var shown = Route.Now is Lobby { Parts: [var at, ..] } && at == id;
        var line = Play.Of(id);
        try
        {
            var bot = had["seats"].FirstOrDefault(s => s["bot"].Bool)["name"].Str;
            var made = await line.Ask("room.create", new Body
            {
                ["keepLobby"] = true, ["gameId"] = had["gameId"].Str, ["formatId"] = had["formatId"].Str, ["open"] = had["open"].Bool, ["botId"] = bot == "" ? null : Bots(had["gameId"].Str).FirstOrDefault(b => b.Name == bot).Id,
                ["password"] = password == "" ? null : password, ["name"] = had["name"].Str is { Length: > 0 } name ? name : null, ["watchers"] = had["watchers"].Or("anyone")
            });
            var now = made["roomId"].Str;
            Play.Put(now, line);
            var rules = new Body { ["roomId"] = now, ["formatId"] = had["formatId"].Str, ["games"] = Games(had) };
            if (!had["turnTime"].None) rules["turnTime"] = had["turnTime"].Int;
            if (!had["delay"].None) rules["delay"] = had["delay"].Int;
            try { made = await Play.Ask("room.configure", rules); } catch (ApiError) { }
            Drop(id);
            Made(made["roomId"].Str == now ? made : Get(now) is { None: false } known ? known : made, password);
            if (shown && Route.Now is Lobby { Parts: [var still, ..] } && still == id) Route.Go($"/{had["gameId"].Str}/lobby/{now}");
            foreach (var n in had["invited"]) try { await Invite(now, n.Str); } catch (ApiError) { }
        }
        catch (ApiError e) { Drop(id); if (e.Code != "offline") App.Say(e.Message, true); }
        Stale?.Invoke();
    }

    static void Put(J room)
    {
        var id = room["roomId"].Str;
        if (id == "") return;
        var before = Known.GetValueOrDefault(id)["phase"].Str;
        Known[id] = room;
        if (room["open"].Bool && room["phase"].Str == "waiting") LobbyTwin.Soon();
        if (!Mine(room)) { Changed?.Invoke(room); return; }
        Changed?.Invoke(room);
        // Everyone is ready: the table opens, wherever this player is meanwhile.
        if (before is "" or "waiting" && room["phase"].Str is "playing" or "siding" && (before == "waiting" || Route.Now is Lobby) && Route.Now is not Duel.DuelScreen) Route.Go(DuelAt(room));
    }

    static void Drop(string id)
    {
        Known.Remove(id); Watching.Remove(id); Passwords.Remove(id);
        Tidy();
    }
    static bool _joining;
    /// <summary>Nothing holds this player at a host of the home network any more: the line to it closes.</summary>
    static void Tidy() { if (Play.Host.On && !_joining && Route.Now is not Duel.DuelScreen && Known.Keys.All(k => Play.Of(k) != Play.Host)) HomeNetwork.Leave(); }
    /// <summary>A room goes away without anybody hearing of it: the other half of a lobby that is open twice.</summary>
    internal static void Lose(string id) => Drop(id);
    /// <summary>Something beside the room's own state changed, such as its place on the home network.</summary>
    internal static void Say(J room) => Changed?.Invoke(room);
    /// <summary>Every room this player is in, wherever it is.</summary>
    public static IEnumerable<J> All => Known.Values;

    public static J Get(string id) => Known.GetValueOrDefault(id);
    public static bool Seated(J room) => room["seats"].Any(s => s["playerId"].Str == Me && Me != "");
    /// <summary>This player has a seat or a place among the spectators.</summary>
    public static bool Mine(J room) => Seated(room) || Watching.Contains(room["roomId"].Str);
    /// <summary>The lobby this player sits in, to invite friends to. Empty when there is none.</summary>
    public static J Sitting => Known.Values.Where(r => r["phase"].Str == "waiting" && Seated(r)).OrderBy(r => Play.Of(r["roomId"].Str) == Play.Server ? 0 : 1).FirstOrDefault();
    public static bool AsksMe(J room) => room["phase"].Str == "waiting" && !Seated(room) && room["invited"].Any(n => n.Str.Equals(Session.Name, StringComparison.OrdinalIgnoreCase));
    /// <summary>Who may watch is the room's rule: anyone, friends of a seated player, or nobody. The server checks it again.</summary>
    public static bool Watchable(J room) => !Seated(room) && room["watchers"].Str != "none" && (room["watchers"].Str != "friends" || room["seats"].Any(s => FriendsLine.Find(s["name"].Str) is not null));
    public static bool Full(J room) => room["seats"].All(s => s["name"].Str != "");
    public static string Host(J room) => room["seats"].FirstOrDefault(s => s["playerId"].Str == room["hostId"].Str && !s["playerId"].None)["name"].Or(room["seats"].FirstOrDefault(s => s["name"].Str != "")["name"].Str);
    public static string Title(J room) => room["name"].Str is { Length: > 0 } name ? name : $"{(Host(room) is { Length: > 0 } host ? host : "Player")}'s table";
    public static string DuelAt(J room) => $"/{room["gameId"].Str}/duel/{room["roomId"].Str}{(Seated(room) ? "" : "/watch")}";
    /// <summary>Where a room is shown now: its lobby, or its duel.</summary>
    public static string At(J room) => room["phase"].Str == "waiting" ? $"/{room["gameId"].Str}/lobby/{room["roomId"].Str}" : DuelAt(room);

    /// <summary>The rooms of a game (or of all) that are open to everyone, this player's own and the ones they are invited to.</summary>
    public static async Task<List<J>> List(string game = "")
    {
        List<J> all = [];
        ApiError? no = null;
        var any = false;
        foreach (var line in Play.Lines)
        {
            if (line == Play.Server ? Outage.On && Play.Pc.On : !line.Open) continue;
            J got;
            try { got = await line.Ask("room.list", game == "" ? new Body() : new Body { ["gameId"] = game }); } catch (ApiError e) { no ??= e; continue; }
            any = true;
            var list = got["rooms"].ToList();
            foreach (var gone in Known.Where(k => Play.Of(k.Key) == line && (game == "" || k.Value["gameId"].Str == game) && list.All(r => r["roomId"].Str != k.Key)).Select(k => k.Key).ToList()) Known.Remove(gone);
            foreach (var r in list)
            {
                if (line != Play.Server) { if (!Mine(r)) continue; Play.Put(r["roomId"].Str, line); }
                if (Mine(r)) Known[r["roomId"].Str] = r;
                all.Add(r);
            }
        }
        Tidy();
        if (!any) throw no ?? new ApiError("offline", "Not connected", 0);
        // A lobby that is open twice shows once: the server's.
        all.RemoveAll(r => HomeNetwork.Lobbies.GetValueOrDefault(r["roomId"].Str) is { Length: > 0 } on && all.Any(o => o["roomId"].Str == on));
        return all;
    }

    /// <summary>The lobby or duel this player is still in.</summary>
    public static async Task<J> Own(string game) => (await List(game)).FirstOrDefault(r => r["phase"].Str != "over" && Mine(r));

    public static async Task<J> Join(string id, bool watch = false, string password = "")
    {
        var room = await Play.Ask("room.join", new Body { ["roomId"] = id, ["watch"] = watch, ["password"] = password == "" ? null : password });
        if (watch && !Seated(room)) Watching.Add(id); else Watching.Remove(id);
        if (password != "") Passwords[id] = password;
        Known[id] = room;
        return room;
    }

    /// <summary>Opens a lobby on the server. While that is away it opens on this PC, and for the home network when anyone may join.</summary>
    public static async Task<J> Create(string game, Body body, string password)
    {
        var here = Outage.On && LocalDuels.Has(game);
        if (here && !await LocalDuels.Want()) throw new ApiError("offline", "Not connected", 0);
        var line = here ? Play.Pc : Play.Server;
        var made = await line.Ask("room.create", body);
        Play.Put(made["roomId"].Str, line);
        Made(made, password);
        LobbyTwin.Soon();
        return made;
    }

    /// <summary>A lobby on another PC of the home network, from <see cref="HomeNetwork.Rows"/>.</summary>
    public static async Task<J> JoinHost(J row, bool watch, string password)
    {
        var id = row["roomId"].Str;
        _joining = true;
        HomeNetwork.Go(row["lan"].Str);
        Play.Put(id, Play.Host);
        try { var room = await Join(id, watch, password); _joining = false; return room; }
        catch (ApiError e)
        {
            _joining = false;
            if (Get(id).None) Play.Put(id, Play.Server);
            Tidy();
            throw e.Code == "offline" ? new ApiError("no_lan_host", "The host does not answer", 0) : e;
        }
    }

    /// <summary>The answer to room.create.</summary>
    public static void Made(J room, string password) { Known[room["roomId"].Str] = room; if (password != "") Passwords[room["roomId"].Str] = password; }

    public static string? Password(string id) => Passwords.GetValueOrDefault(id);

    public static async Task Leave(string id)
    {
        try { await Play.Ask("room.exit", new Body { ["roomId"] = id }); }
        // A host that is gone can't be told.
        catch (ApiError e) when (e.Code == "offline" && Play.Of(id) != Play.Server) { }
        Drop(id);
        await LobbyTwin.Left(id);
    }

    /// <summary>A spectator goes away from a duel.</summary>
    public static async Task StopWatching(string id)
    {
        Known.Remove(id); Watching.Remove(id); Passwords.Remove(id);
        try { await Play.Ask("room.leave", new Body { ["roomId"] = id }); } catch (ApiError) { }
        Tidy();
    }

    /// <summary>Another place in the same room: a seat, or among the spectators.</summary>
    public static async Task Sit(J room, bool watch)
    {
        var id = room["roomId"].Str;
        await Play.Ask("room.role", new Body { ["roomId"] = id, ["watch"] = watch, ["lobbyRevision"] = room["lobbyRevision"].Int });
        if (watch) Watching.Add(id); else Watching.Remove(id);
    }

    public static Task Invite(string room, string name) => Play.Ask("room.invite", new Body { ["roomId"] = room, ["playerName"] = name });

    // ---- bots ----
    public static List<(string Id, string Name)> Bots(string game) => [.. (Welcome["games"].FirstOrDefault(g => g["id"].Str == game) is { None: false } g ? g : Welcomes.Values.SelectMany(w => w["games"]).FirstOrDefault(g => g["id"].Str == game))["bots"].Select(b => (b["id"].Str, b["name"].Str))];

    /// <summary>The bot chosen last, on this device or another, else the game's first.</summary>
    public static async Task<string> LastBot(string game)
    {
        var bots = Bots(game);
        var key = game + ".bot";
        try
        {
            var ask = Api.Get("/me/bots/" + game);
            if (await Task.WhenAny(ask, Task.Delay(1500)) == ask && (await ask)["bot"].Str is { Length: > 0 } kept) Settings.More[key] = kept;
        }
        catch (ApiError) { }
        var wanted = Settings.More.GetValueOrDefault(key, "");
        return bots.Any(b => b.Id == wanted) ? wanted : bots.FirstOrDefault().Id ?? "";
    }

    public static async void KeepBot(string game, string bot)
    {
        Settings.More[game + ".bot"] = bot;
        Settings.Save();
        try { await Api.Put("/me/bots/" + game, new Body { ["bot"] = bot, ["age"] = 0 }); } catch (ApiError) { }
    }

    // ---- words ----
    public static string Format(string game, string id) => Session.Game(game)["formats"].FirstOrDefault(f => f["id"].Str == id)["name"].Or(id);
    public static int Games(J room) => room["bestOf"].IntOr(1);

    /// <summary>A player's picture, or the first letter of the name in a gold frame.</summary>
    public static Control Face(string name, float size = 34, string picture = "", bool open = false)
    {
        var p = new PanelContainer { CustomMinimumSize = new(size, size), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", open ? new StyleBoxEmpty() : LookTheme.Flat(Look.PlateHi, Look.Edge));
        if (open) p.Draw += () =>
        {
            var r = new Rect2(.5f, .5f, p.Size.X - 1, p.Size.Y - 1);
            foreach (var (a, b) in new[] { (r.Position, new Vector2(r.End.X, r.Position.Y)), (new Vector2(r.End.X, r.Position.Y), r.End), (r.End, new Vector2(r.Position.X, r.End.Y)), (new Vector2(r.Position.X, r.End.Y), r.Position) }) p.DrawDashedLine(a, b, Look.Edge, 1, 3);
        };
        if (picture != "") return p.With(new CardArt("/api/v1/me/pictures/" + Api.Part(picture)));
        return p.With(Ui.Text(open ? "+" : name == "" ? "?" : name[..1].ToUpperInvariant(), open ? Look.Muted : Look.Gold2, (int)(size * .44f), 700).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center));
    }
}

/// <summary>Sizes for a finger.</summary>
public static class Touches
{
    /// <summary>Under a finger every button, choice and field in it is 40 high. The bars with a panel's title keep theirs.</summary>
    public static T Finger<T>(this T all, float high = 40) where T : Control
    {
        if (!App.Touch) return all;
        foreach (var c in all.FindChildren("*", "Control", true, false).OfType<Control>().Append(all))
        {
            var had = c.CustomMinimumSize;
            var now = c is Button { ThemeTypeVariation: var kind } && kind == "Choice" ? high - 2 : high;
            if (c is LineEdit or Button && had.Y is >= 26 && had.Y < now) c.CustomMinimumSize = new(had.X, now);
        }
        return all;
    }
}
