using Godot;

namespace Omnigrave.Screens;

/// <summary>One lobby before its duel. Parts[0] is the room.</summary>
public partial class Lobby : Screen
{
    /// <summary>Wide: players, decks and cards side by side. Middle: the decks above the cards. Tall: one page that scrolls. Low: a phone held sideways.</summary>
    enum Shape { Wide, Middle, Tall, Low }

    J _room;
    string Id => Parts.Length > 0 ? Parts[0] : "";
    LobbyDecks? _decks;
    PanelContainer _top = null!, _foot = null!;
    VBoxContainer _people = null!;
    Shape _shape;
    bool _busy, _settings, _built, _seated;
    string _error = "", _botDeck = "", _friend = "";

    public override void _EnterTree() { CoinFlip.Landed += Foot; Rooms.Changed += Saw; Rooms.Stale += Look_; Play.Online += Line_; FriendsLine.Changed += People; }
    public override void _ExitTree() { CoinFlip.Landed -= Foot; Rooms.Changed -= Saw; Rooms.Stale -= Look_; Play.Online -= Line_; FriendsLine.Changed -= People; }
    public override void _Ready() => Resized += () => { if (_built && Now_ != _shape) Callable.From(() => { this.Clear(); Build(); }).CallDeferred(); };

    Shape Now_ => Size.Y < 440 && Size.X >= 600 ? Shape.Low : Size.X <= 850 ? Shape.Tall : Size.X <= 1100 ? Shape.Middle : Shape.Wide;

    J Seat => _room["seats"].FirstOrDefault(s => s["playerId"].Str == Rooms.Me);
    bool Host => _room["hostId"].Str == Rooms.Me;
    J Bot => _room["seats"].FirstOrDefault(s => s["bot"].Bool);
    bool Busy => _busy;

    public override void Build()
    {
        _built = false;
        _room = Rooms.Get(Id);
        if (_room.None) { Look_(); return; }
        if (_room["phase"].Str != "waiting") { Callable.From(() => Route.Go(Rooms.DuelAt(_room))).CallDeferred(); return; }
        _shape = Now_;
        _seated = !Seat.None;
        _top = new PanelContainer(); _foot = new PanelContainer();
        _people = Ui.Col(0);
        var players = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _decks = null;
        Control middle;
        if (_seated)
        {
            if (Carry is { } brought) { _chosen = brought; Carry = null; }
            var kept = _chosen;
            _decks = new(Game, _room["formatId"].Str, Busy || Seat["ready"].Bool, _shape switch { Shape.Middle => LobbyDecks.Shape.Stacked, Shape.Tall => LobbyDecks.Shape.Page, _ => LobbyDecks.Shape.Beside });
            if (kept is not null && MyDecks.Get(kept) is { } had) _decks.Choose(had);
            _decks.Picked += () => { _chosen = _decks.Selected?.Id; People(); Foot(); };
            middle = _decks;
        }
        else middle = Watching();
        if (_shape == Shape.Tall)
        {
            players.AddChild(_people);
            AddChild(Ui.Pad(Ui.Col(8, Ui.Scroll(Ui.Col(8, _top, players, middle)), _foot), 8, 2, 8, 8).Fill());
        }
        else
        {
            players.AddChild(Ui.Scroll(_people));
            var gap = _shape == Shape.Low ? 6 : 10;
            var edge = _shape == Shape.Low ? 8 : 16;
            players.Wide(_shape == Shape.Low ? 250 : Mathf.Clamp(Size.X * .23f, 270, 315));
            AddChild(Ui.Pad(Ui.Col(gap, _shape == Shape.Low ? null : _top, Ui.Row(gap, players, middle.Grow(true)).GrowDown(), _foot), edge, _shape == Shape.Low ? 0 : 6, edge, edge).Fill());
        }
        _built = true;
        Top(); People(); Foot();
    }

    string? _chosen;

    /// <summary>The list of the server says whether this player is still here.</summary>
    void Line_(bool on) { if (_built && Play.Its(Id)) Foot(); }
    /// <summary>The lobby is not on the server but on a PC: this one, or a host's on the home network.</summary>
    bool Near => Play.Of(Id) != Play.Server;
    /// <summary>On this PC alone: nobody can find or watch it.</summary>
    bool Alone => Near && !_room["open"].Bool;
    /// <summary>The deck that is chosen, and the one to choose in the next lobby: it went on in another place.</summary>
    internal string? Chosen => _chosen;
    internal static string? Carry;

    async void Look_()
    {
        try
        {
            var list = await Rooms.List(Game);
            if (!IsInstanceValid(this) || Route.Now != this) return;
            var room = list.FirstOrDefault(r => r["roomId"].Str == Id && Rooms.Mine(r));
            if (room.None) { if (_error != "") App.Say(_error, true); Route.Go($"/{Game}/play"); return; }
            Saw(room);
        }
        catch (ApiError e) { if (!_built && IsInstanceValid(this)) { _error = e.Message; AddChild(new CenterContainer().Fill().With(Ui.Panel("Lobby", Ui.Pad(Ui.Col(12, Ui.Lines(e.Message), Ui.Button("Try Again", () => { this.Clear(); Look_(); }, primary: true)), 16, 16)).Wide(320))); } }
    }

    void Saw(J room)
    {
        if (room["roomId"].Str != Id || room["phase"].Str != "waiting") return;
        var same = _room.Raw == room.Raw;
        _room = room;
        if (!_built || _seated == Seat.None) { this.Clear(); Build(); return; }
        if (same) { Top(); return; }
        _decks?.Set(_room["formatId"].Str, Seat["ready"].Bool);
        Top(); People(); Foot();
    }

    async void Act(Func<Task> work)
    {
        if (_busy) return;
        _busy = true; _error = "";
        try { await work(); } catch (ApiError e) { _error = e.Message; }
        _busy = false;
        if (!IsInstanceValid(this) || !_built) return;
        _decks?.Set(_room["formatId"].Str, Seat["ready"].Bool);
        Foot();
        if (_error != "") Look_();
    }

    // ---- the line on top ----
    // A phone on its side has no room for it: the name heads the players, and the way out stands beside Ready Up.
    void Top()
    {
        _top.Clear();
        if (_shape == Shape.Low) return;
        var access = !_room["open"].Bool ? "Invite Only" : _room["locked"].Bool ? "Private" : "Public";
        var kind = Alone ? "Offline Lobby" : !Bot.None && !_room["open"].Bool ? "Bot Lobby" : (Near ? "LAN" : "Online") + " Lobby · " + access;
        var words = Ui.Col(3, Ui.Caps(kind, Look.Gold), Ui.Text(Rooms.Title(_room), null, 20, 650, true));
        var row = Ui.Row(10, words.Grow());
        if (_shape != Shape.Tall)
        {
            row.AddChild(Ui.Chip(Rooms.Format(Game, _room["formatId"].Str)));
            row.AddChild(Ui.Chip("Best of " + Rooms.Games(_room)));
            if (_room["turnTime"].Int > 0) row.AddChild(Ui.Chip($"{_room["turnTime"].Int / 60} min a turn"));
        }
        if (HomeNetwork.Shows(Id) && HomeNetwork.Addresses is [var address, ..] && _shape != Shape.Tall) row.AddChild(Ui.Chip("LAN " + address).Do(c => { c.TooltipText = string.Join("\n", HomeNetwork.Addresses); c.MouseFilter = MouseFilterEnum.Stop; }));
        row.AddChild(Exit());
        _top.AddChild(Ui.Pad(row.Finger(), 16, _shape == Shape.Tall ? 14 : 16));
    }
    Button Exit() => Ui.Button("Leave Lobby", () => Act(async () => { await Rooms.Leave(Id); Route.Go($"/{Game}/play"); }));

    // ---- players, invitations, settings ----
    PanelContainer Head(string title, params Node?[] more)
    {
        var bar = new PanelContainer { CustomMinimumSize = new(0, _shape == Shape.Low ? 40 : 46) };
        bar.AddThemeStyleboxOverride("panel", LookTheme.Pad(new RuleBox { Inset = 14 }, 14));
        return bar.With(Ui.Row(6, Ui.Title(title, 16).Do(l => { l.ClipText = true; l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; l.Grow(); })).With(more));
    }

    void People()
    {
        if (!_built) return;
        var typing = GetViewport().GuiGetFocusOwner() is LineEdit { Name: var n } e && n == "Friend" && IsAncestorOf(e) ? e.CaretColumn : -1;
        _people.Clear();
        var seats = _room["seats"].ToList();
        var full = Rooms.Full(_room);
        var bots = Rooms.Bots(Game);
        var ready = seats.Count(s => s["ready"].Bool || s["bot"].Bool && BotReady);
        _people.AddChild(Head(_shape == Shape.Low ? Rooms.Title(_room) : "Players", _shape == Shape.Tall ? Ui.Button("Settings", () => { _settings = !_settings; People(); }, size: Step.Small).Do(b => { b.ToggleMode = true; b.ButtonPressed = _settings; }) : null, Ui.Text($"{ready} / {seats.Count} ready", null, 13, 600)));
        foreach (var s in seats)
        {
            var name = s["name"].Str;
            var mine = !Seat.None && s["seat"].Int == Seat["seat"].Int;
            var who = Ui.Col(2, Ui.Text((name == "" ? "Open Seat" : name) + (mine ? " (you)" : ""), null, 13, 700, true),
                Ui.Text(s["bot"].Bool ? "Opponent" : s["playerId"].Str is { Length: > 0 } p && p == _room["hostId"].Str ? "Host" : "Player " + (s["seat"].Int + 1), Look.Muted, 12, 500, true)).Grow().Middle();
            Control? end = s["bot"].Bool && Host ? Ui.Button("Remove Bot", () => SetBot(null), size: Step.Small)
                : name == "" && Host && bots.Count > 0 ? Ui.Button("Add Bot", () => Act(async () => { var bot = await Rooms.LastBot(Game); await Play.Ask("room.bot", BotBody(bot)); }), size: Step.Small)
                : name != "" && !s["bot"].Bool ? Ui.Chip(!s["connected"].Bool ? "Away" : s["ready"].Bool ? "Ready" : "Choosing", s["ready"].Bool && s["connected"].Bool ? Ui.Tone.Good : Ui.Tone.Plain) : null;
            _people.AddChild(Ui.Pad(Ui.Row(10, Rooms.Face(name, 35, open: name == ""), who, end).High(_shape == Shape.Low ? 44 : 57).Finger(_shape == Shape.Low ? 36 : 40), 14, 0));
            _people.AddChild(Ui.Line());
        }
        if (!Bot.None && Host) _people.AddChild(BotFields(bots));
        if (!full) Inviting(full);
        if (_shape == Shape.Tall && !_settings) { Refocus(typing); return; }
        _people.AddChild(Head("Match Settings"));
        _people.AddChild(MatchFields());
        if (full) Inviting(full);
        if (Alone) { Refocus(typing); return; }
        _people.AddChild(Head("Spectators", Ui.Icon("eye", 14, Look.Gold), Ui.Text(_room["watching"].Int.ToString(), null, 13, 700)));
        _people.AddChild(Spectators());
        Refocus(typing);
    }

    void Refocus(int caret) { if (caret >= 0 && _people.FindChild("Friend", true, false) is LineEdit e) { e.GrabFocus(); e.CaretColumn = caret; } }

    /// <summary>Labels on the left, controls on the right, both in line.</summary>
    static GridContainer Fields(params (string Name, Control Field)[] rows)
    {
        var g = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        g.AddThemeConstantOverride("h_separation", 12);
        foreach (var (name, field) in rows) g.With(Ui.Caps(name), field.Grow());
        return g;
    }

    Body BotBody(string? bot) => new() { ["roomId"] = Id, ["lobbyRevision"] = _room["lobbyRevision"].Int, ["botId"] = bot };
    void SetBot(string? bot) => Act(() => Play.Ask("room.bot", BotBody(bot)));

    Control BotFields(List<(string Id, string Name)> bots)
    {
        List<(string, Control)> rows = [];
        if (bots.Count > 1) rows.Add(("Bot", Ui.Select(bots.Select(b => (b.Id, b.Name)), bots.FirstOrDefault(b => b.Name == Bot["name"].Str).Id ?? "", b => { Rooms.KeepBot(Game, b); SetBot(b); })));
        List<(string, string)> decks = [("", _decks is { Playable.Count: > 0 } ? "Random Deck" : "No playable decks")];
        if (_decks is not null) decks.AddRange(_decks.All.OrderBy(d => !_decks.Fits(d)).Select(d => (d.Id, d.Name + (d.Source == "" ? "" : " · " + d.Source) + (_decks.Why(d) == "" ? "" : " · " + _decks.Why(d)))));
        if (_decks is null || !_decks.Playable.Any(d => d.Id == _botDeck)) _botDeck = "";
        var pick = Ui.Select(decks, _botDeck, d => { _botDeck = d; Foot(); });
        if (_decks is not null) for (var i = 1; i < decks.Count; i++) pick.SetItemDisabled(i, !_decks.Fits(MyDecks.Get(decks[i].Item1) ?? new()));
        rows.Add(("Bot Deck", pick));
        return Ui.Pad(Fields([.. rows]), 14, 11).Finger();
    }

    void Inviting(bool full)
    {
        if (Seat.None || Near) return;
        _people.AddChild(Head(full ? "Invite Spectators" : "Invite Players", Ui.Button("Friends", Friends.Toggle, "friends", size: Step.Small)));
        Button send = null!;
        void Send() { if (_friend.Trim() is { Length: > 0 } name) Act(async () => { await Rooms.Invite(Id, name); _friend = ""; App.Say("Invited " + name); if (IsInstanceValid(this)) People(); }); }
        var box = Ui.Input("Username", _friend, s => { _friend = s; send.Disabled = s.Trim() == ""; }).Named("Friend");
        box.TextSubmitted += _ => Send();
        send = Ui.Button("Invite", Send).Do(b => b.Disabled = _friend.Trim() == "");
        var col = Ui.Col(9, Ui.Row(8, box, send));
        var asked = _room["invited"].Strings;
        var friends = FriendsLine.Friends.Where(f => f.State != "offline" && _room["seats"].All(s => !FriendsLine.Same(s["name"].Str, f.Name))).OrderBy(f => f.Rank).ToList();
        foreach (var f in friends)
        {
            var sent = asked.Any(a => FriendsLine.Same(a, f.Name));
            col.AddChild(Ui.Row(8, Ui.Text(f.Name, cut: true), Ui.Button(sent ? "Invited" : "Invite", () => Act(() => InviteFriend(f.Name)), size: Step.Small).Do(b => b.Disabled = sent)));
        }
        var others = asked.Where(a => friends.All(f => !FriendsLine.Same(f.Name, a))).ToList();
        if (others.Count > 0) col.AddChild(Ui.Lines("Invited · " + string.Join(", ", others), Look.Muted, 12));
        _people.AddChild(Ui.Pad(col, 14, 11).Finger());
    }

    Task InviteFriend(string name) => Rooms.Invite(Id, name);

    void Configure(string? format = null, int? games = null, int? delay = null, int? turn = null)
    {
        var body = new Body { ["roomId"] = Id, ["formatId"] = format ?? _room["formatId"].Str, ["games"] = games ?? Rooms.Games(_room) };
        if (delay is not null) body["delay"] = delay;
        if (turn is not null) body["turnTime"] = turn;
        Act(() => Play.Ask("room.configure", body));
    }

    Control MatchFields()
    {
        var games = Rooms.Games(_room);
        var turn = _room["turnTime"].Int;
        var col = Ui.Col(9);
        if (Host)
        {
            var timers = new[] { 0, 120, 180, 300, 600 }.Append(turn).Distinct().Order().Select(s => (s, s == 0 ? "Off" : $"{s / 60} minutes a turn"));
            col.AddChild(Fields(("Format", Ui.Select(Session.Game(Game)["formats"].Select(f => (f["id"].Str, f["name"].Str)), _room["formatId"].Str, f => Configure(format: f)))).Do(Even));
            col.AddChild(Ui.Choice([(1, "Best of 1"), (3, "Best of 3")], games, n => Configure(games: n), true));
            col.AddChild(Fields(("Turn Timer", Ui.Select(timers, turn, s => Configure(turn: s)))).Do(Even));
        }
        else col.AddChild(Ui.Lines($"{Rooms.Format(Game, _room["formatId"].Str)} · Best of {games}{(turn > 0 ? $" · {turn / 60} min a turn" : "")}"));
        if (_room["errata"].Str == "off") col.AddChild(Ui.Muted("Printed Wording"));
        return Ui.Pad(col, 14, 11).Finger();
    }

    /// <summary>Two rows with something between them keep their controls in line.</summary>
    static void Even(GridContainer g) => ((Control)g.GetChild(0)).CustomMinimumSize = new(82, 0);

    Control Spectators()
    {
        var who = _room["watchers"].Str switch { "none" => "Closed", "friends" => "Friends Only", _ => !_room["open"].Bool ? "Invited Only" : _room["locked"].Bool ? "With Password" : "Anyone" };
        var delay = _room["delay"].Int;
        var col = Ui.Col(9, Ui.Muted(who + (!Host && delay > 0 ? $" · {delay} s delay" : "")));
        if (Host && _room["watchers"].Str != "none") col.AddChild(Fields(("Spectator Delay", Ui.Select([(0, "Live"), (30, "30 seconds behind"), (120, "2 minutes behind")], delay, d => Configure(delay: d)))));
        foreach (var s in _room["spectators"]) col.AddChild(Ui.Text(s.Str, cut: true));
        return Ui.Pad(col, 14, 11).Finger();
    }

    // ---- a spectator's middle ----
    Control Watching()
    {
        var versus = Ui.Row(App.Upright ? 14 : 44);
        versus.Alignment = BoxContainer.AlignmentMode.Center;
        var first = true;
        foreach (var s in _room["seats"])
        {
            if (!first) versus.AddChild(Ui.Muted("VS", 15));
            first = false;
            var name = s["name"].Str;
            versus.AddChild(Ui.Col(12, Rooms.Face(name, 76, open: name == ""), Ui.Text(name == "" ? "Open Seat" : name, null, 17, 700).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center),
                Ui.Chip(s["bot"].Bool ? "Bot" : s["ready"].Bool ? "Ready" : name == "" ? "Waiting" : "Choosing Deck", s["ready"].Bool ? Ui.Tone.Good : Ui.Tone.Plain).Do(c => c.SizeFlagsHorizontal = SizeFlags.ShrinkCenter)));
        }
        var col = Ui.Col(22, Ui.Row(8, Ui.Icon("eye", 17, Look.Gold), Ui.Text("Spectator Seat", Look.Gold, 16, 600)).Do(r => r.Alignment = BoxContainer.AlignmentMode.Center), versus,
            Ui.Text("Waiting for Both Players", null, 19, 650).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center));
        return new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill }.With(new CenterContainer().With(Ui.Pad(col, 12, 24)).Named("Versus"));
    }

    // ---- the line at the foot ----
    List<MyDeck> BotPool => _decks is null ? [] : _botDeck == "" ? _decks.Playable : [.. _decks.Playable.Where(d => d.Id == _botDeck)];
    bool BotReady => !Bot.None && (!Host || BotPool.Count > 0);

    void Foot()
    {
        if (!_built) return;
        // A spectator sees the seats change in the middle.
        if (!_seated && FindChild("Versus", true, false) is { } old && old.GetParent() is PanelContainer was) { was.Clear(); var next = Watching(); var inside = next.GetChild(0); next.RemoveChild(inside); was.AddChild(inside); next.Free(); }
        _foot.Clear();
        var (seat, chooser) = (Seat, _room["chooser"]);
        // Not before the coin has said it itself.
        var winner = chooser.None || CoinFlip.Hides(Id) ? default : _room["seats"].FirstOrDefault(s => s["seat"].Int == chooser.Int);
        var ready = _room["seats"].Count(s => s["ready"].Bool || s["bot"].Bool && BotReady);
        var deck = _decks?.Selected;
        var won = App.Upright ? " won the flip" : " won the coin flip";
        string first, second = "";
        if (seat.None) first = !winner.None ? winner["name"].Str + won : $"Watching · {ready} of {_room["seats"].Count} players ready";
        else if (seat["ready"].Bool)
        {
            first = !winner.None ? (winner["seat"].Int == seat["seat"].Int ? "You" : winner["name"].Str) + won : "Ready" + (deck is null ? "" : " · " + deck.Name);
            if (winner.None) second = "Waiting for your opponent";
        }
        else
        {
            first = deck?.Name ?? "Choose a Deck";
            if (!Bot.None && Host) second = !BotReady ? "No bot decks" : (App.Upright ? "" : "Bot Deck · ") + (_botDeck == "" ? "Random Deck" : BotPool[0].Name);
        }
        if (!Play.OpenFor(Id)) second = "Reconnecting";
        var words = Ui.Col(2, _error != "" ? Ui.Lines(_error, Look.Red2) : Ui.Text(first, null, 13, 700, true), _error == "" && second != "" ? Ui.Text(second, Look.Muted, 12, 500, true) : null).Grow().Middle();
        var row = Ui.Row(10, _shape == Shape.Low ? Exit() : null, words);
        var small = _shape is Shape.Tall or Shape.Low;
        if (!seat.None && _room["watchers"].Str != "none" && !Alone) row.AddChild(Ui.Button(App.Upright && App.It.Size.X < 400 ? "Spectate" : "Move to Spectators", () => Act(async () => { await Rooms.Sit(_room, true); _chosen = null; })));
        else if (seat.None) row.AddChild(Ui.Button(Rooms.Full(_room) ? "Seats Full" : "Take Open Seat", () => Act(() => Rooms.Sit(_room, false)), primary: true, size: small ? Step.Normal : Step.Large).Do(b => b.Disabled = Rooms.Full(_room)));
        if (!seat.None)
        {
            var on = seat["ready"].Bool;
            var go = Ui.Button(on ? "Unready" : "Ready Up", Confirm, "check", !on, small ? Step.Normal : Step.Large);
            go.CustomMinimumSize = new(small ? 112 : 165, go.CustomMinimumSize.Y);
            go.Disabled = !Play.OpenFor(Id) || !on && (deck is null || _decks is null || !_decks.Fits(deck) || !Bot.None && !BotReady);
            row.AddChild(go);
        }
        _foot.AddChild(Ui.Pad(row.Finger(_shape == Shape.Low ? 36 : 40), 16, _shape == Shape.Low ? 5 : 11));
    }

    void Confirm()
    {
        if (Seat["ready"].Bool) { Act(() => Play.Ask("room.unready", new Body { ["roomId"] = Id })); return; }
        if (_decks?.Selected is not { } deck || !_decks.Fits(deck) || !Bot.None && !BotReady) return;
        var body = new Body
        {
            ["roomId"] = Id, ["deckId"] = deck.Id, ["back"] = DeckBook.BackOf(deck.Id)?.Split('/')[^1], ["deckName"] = deck.Name, ["deck"] = deck.Played, ["picks"] = true, ["errata"] = Settings.More.GetValueOrDefault("errata", "on"),
            ["expectedFormat"] = _room["formatId"].Str, ["expectedGames"] = Rooms.Games(_room), ["lobbyRevision"] = _room["lobbyRevision"].Int
        };
        if (BotReady) { var bot = BotPool[Random.Shared.Next(BotPool.Count)]; body["botDeck"] = bot.Played; body["botDeckName"] = bot.Name; }
        // Home shows the deck that was played last.
        Settings.More[_room["gameId"].Str + ".home.deck"] = deck.Id; Settings.Save();
        Act(() => Play.Ask("room.ready", body));
    }
}
