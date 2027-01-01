using Godot;

namespace Omnigrave.Screens;

/// <summary>Lobbies, live duels and invitations.</summary>
public partial class PlayRooms : Screen
{
    enum Shape { Tall, Narrow, Wide }

    List<J>? _rooms;
    List<J> _near = [];
    string _failed = "", _only = "";
    bool _open, _building;
    float _wide;
    readonly Dictionary<string, string> _typed = [];
    VBoxContainer _lobbies = null!, _live = null!, _invites = null!;
    Label _liveCount = null!, _inviteCount = null!;
    SplitContainer? _row, _side;
    string _shown = "";
    Shape _shape;

    public override void _EnterTree() { Rooms.Changed += Saw; Rooms.Stale += Load; FriendsInbox.Changed += Fill; FriendsLine.Changed += Fill; LocalDuels.Changed += Again; _ = LocalDuels.Want(); }
    public override void _ExitTree() { Rooms.Changed -= Saw; Rooms.Stale -= Load; FriendsInbox.Changed -= Fill; FriendsLine.Changed -= Fill; LocalDuels.Changed -= Again; }
    bool _lan;
    /// <summary>Duels on this PC came or went.</summary>
    void Again() { if (_lan != LocalDuels.Installed) { _ = LocalDuels.Want(); this.Clear(); Build(); } else Load(); }
    public override void _Ready() => Resized += () => { if (Mathf.Abs(Size.X - _wide) > 2) { _wide = Size.X; _shown = ""; if (_lobbies is not null) Fill(); } if (Now_ != _shape && !_building) { _building = true; Callable.From(() => { _building = false; this.Clear(); Build(); }).CallDeferred(); } };

    Shape Now_ => Size.X < 600 ? Shape.Tall : Size.X < 800 ? Shape.Narrow : Shape.Wide;

    public override void Build()
    {
        _shape = Now_;
        _shown = "";
        _lan = LocalDuels.Installed;
        var timer = new Timer { WaitTime = 3, Autostart = true };
        timer.Timeout += Load;
        AddChild(timer);
        (_lobbies, _live, _invites) = (Ui.Col(0), Ui.Col(0), Ui.Col(0));
        (_liveCount, _inviteCount) = (Ui.Text("", null, 14, 700), Ui.Text("", null, 14, 700));
        var formats = Ui.Select([("", "Any Format"), .. Session.Game(Game)["formats"].Select(f => (f["id"].Str, f["name"].Str))], _only, f => { _only = f; _shown = ""; Fill(); }).Do(o => { o.SizeFlagsHorizontal = SizeFlags.Fill; o.CustomMinimumSize = new(_shape == Shape.Tall ? Math.Max(116, Look.Px(116)) : 150, App.Touch ? 40 : 32); o.SizeFlagsVertical = SizeFlags.ShrinkCenter; });
        var which = Ui.Choice([(false, "All"), (true, "Open")], _open, o => { _open = o; _shown = ""; Fill(); });
        var phone = _shape != Shape.Wide;
        // A phone held sideways: the panels beside each other, and the page scrolls.
        var low = !phone && App.It.Size.Y < 500;
        var lobbies = Ui.Panel("Lobbies", phone ? _lobbies : Ui.Scroll(_lobbies), _lan ? Ui.Button("Join LAN Lobby", AskAddress, size: Step.Small) : null, _shape == Shape.Wide ? Ui.IconButton("grid", "Reset Layout", Reset) : null, which, formats);
        var live = Ui.Panel("Live Duels", phone ? _live : Ui.Scroll(_live), _liveCount);
        var invites = Ui.Panel("Invites", phone ? _invites : Ui.Scroll(_invites), _inviteCount);
        var create = new CreateLobby(Game, false);
        var edge = _shape == Shape.Tall ? 12 : 20;
        if (phone)
        {
            // The page scrolls, and each list is as long as it needs. An invitation comes first.
            foreach (var p in new[] { lobbies, live, invites }) p.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            _first = invites;
            AddChild(Ui.Scroll(Ui.Pad(Ui.Col(16, Ui.Title("Play", 34), create, lobbies, live, invites), edge, 4, edge, edge)).Fill());
        }
        else
        {
            _first = null;
            _side = Split(true, live, invites, "side", .6f);
            _row = Split(false, lobbies, _side, "row", .6f);
            foreach (var p in new Control[] { lobbies, _side }) p.CustomMinimumSize = new(340, 0);
            foreach (var p in new Control[] { live, invites }) p.CustomMinimumSize = new(0, 130);
            var page = Ui.Pad(Ui.Col(16, Ui.Title("Play", 34), create, _row), edge, 4, edge, edge);
            if (low) _row.CustomMinimumSize = new(0, 320);
            AddChild((low ? Ui.Scroll(page) : (Control)page).Fill());
        }
        Fill();
        Load();
    }

    Control? _first;
    /// <summary>The place after the panel that opens a lobby.</summary>
    const int AfterCreate = 2;

    /// <summary>Two panels with a line between them to drag. What the player chose is kept as a part of the whole.</summary>
    SplitContainer Split(bool down, Control a, Control b, string name, float part)
    {
        SplitContainer s = down ? new VSplitContainer() : new HSplitContainer();
        s.SizeFlagsHorizontal = s.SizeFlagsVertical = SizeFlags.ExpandFill;
        s.AddThemeConstantOverride("separation", 16);
        s.AddThemeConstantOverride("autohide", 1);
        s.AddThemeIconOverride("grabber", new ImageTexture());
        s.With(a, b);
        var key = $"{Game}.play.{name}";
        void Put()
        {
            var k = Settings.More.TryGetValue(key, out var had) && float.TryParse(had, System.Globalization.CultureInfo.InvariantCulture, out var v) ? Mathf.Clamp(v, .1f, .9f) : part;
            a.SizeFlagsStretchRatio = k; b.SizeFlagsStretchRatio = 1 - k;
            s.SplitOffset = 0;
        }
        Put();
        s.DragEnded += () =>
        {
            var all = down ? s.Size.Y - 16 : s.Size.X - 16;
            if (all <= 0) return;
            Settings.More[key] = ((down ? a.Size.Y : a.Size.X) / all).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
            Settings.Save();
            Put();
            _shown = "";
            Fill();
        };
        return s;
    }

    void Reset()
    {
        foreach (var name in new[] { "row", "side" }) Settings.More.Remove($"{Game}.play.{name}");
        Settings.Save();
        this.Clear();
        Build();
    }

    // ---- what there is ----
    bool _loading;
    async void Load()
    {
        var open = Play.Open || Play.Pc.Open;
        if (_loading || !open) { if (!open && _rooms is null) { _failed = ""; Fill(); } return; }
        _loading = true;
        try
        {
            try { await Task.WhenAll(HomeNetwork.Look(), HomeNetwork.Listen()); } catch (ApiError) { }
            var list = await Rooms.List(Game);
            _near = HomeNetwork.Rows(Game, list);
            _failed = "";
            _rooms = list;
            if (!Here) return;
            // A lobby or duel of this player's own takes the page.
            if (list.FirstOrDefault(r => r["phase"].Str != "over" && Rooms.Mine(r)) is { None: false } mine) { Route.Go(Rooms.At(mine)); return; }
        }
        catch (ApiError e) { _failed = e.Message; }
        finally { _loading = false; }
        if (Here) Fill();
    }
    bool Here => IsInstanceValid(this) && IsInsideTree() && Route.Now == this;

    void Saw(J room)
    {
        if (room["gameId"].Str != Game || _rooms is null) return;
        var at = _rooms.FindIndex(r => r["roomId"].Str == room["roomId"].Str);
        if (at >= 0) { _rooms[at] = room; Fill(); }
    }

    bool _due;
    void Fill() { if (_due) return; _due = true; Callable.From(() => { _due = false; if (Here) Show_(); }).CallDeferred(); }

    void Show_()
    {
        if (!IsInstanceValid(_lobbies)) return;
        // Built again only when something changed, so that a password being typed stays.
        var state = string.Join("|", (_rooms ?? []).Concat(_near).Select(r => r.Raw)) + _failed + (_rooms is null) + string.Join(",", FriendsLine.Friends.Select(f => f.Name));
        if (state == _shown) return;
        _shown = state;
        var focus = GetViewport().GuiGetFocusOwner() is LineEdit e && _typed.ContainsKey(e.Name) && IsAncestorOf(e) ? (Name: (string)e.Name, Caret: e.CaretColumn) : default;

        var rooms = _rooms ?? [];
        bool Free(J r) => !r["locked"].Bool && !Rooms.Full(r);
        var lobbies = rooms.Concat(_near).Where(r => Rooms.Host(r) != "" && !Rooms.AsksMe(r) && r["phase"].Str == "waiting" && (_only == "" || r["formatId"].Str == _only) && (!_open || Free(r))).ToList();
        _lobbies.Clear();
        var wait = _rooms is null ? _failed != "" ? _failed : "Loading" : "No lobbies";
        if (_shape == Shape.Tall) foreach (var r in lobbies) _lobbies.AddChild(Slip(r, LobbyActions(r), Words(r)));
        else
        {
            var locked = lobbies.Any(r => r["locked"].Bool);
            float actions = App.Touch ? 150 : 128;
            if (locked) actions += 134;
            var cols = new List<(string, float)> { ("Host", 1.35f), ("Name", 1.5f) };
            var room = (_shape == Shape.Wide ? (Size.X - 56) * (_row is null ? .6f : _lobbyPart) : Size.X - 40) - actions;
            var (format, match, seats, watching) = (room > 330, room > 470, room > 390, room > 560);
            if (format) cols.Add(("Format", 1)); if (match) cols.Add(("Match", .95f)); if (seats) cols.Add(("Seats", .7f)); if (watching) cols.Add(("Watching", .9f));
            _lobbies.AddChild(Heads(cols, actions));
            foreach (var r in lobbies)
            {
                List<Control> cells = [Who(Rooms.Host(r), 34), Name(r)];
                if (format) cells.Add(Cell(Rooms.Format(Game, r["formatId"].Str))); if (match) cells.Add(Cell("Best of " + Rooms.Games(r))); if (seats) cells.Add(Cell(Seats(r))); if (watching) cells.Add(Eyes(r));
                _lobbies.AddChild(Line(cells, cols, LobbyActions(r), actions, 60));
            }
        }
        if (lobbies.Count == 0) _lobbies.AddChild(None(wait));

        var live = rooms.Where(r => r["phase"].Str is "playing" or "siding").ToList();
        _liveCount.Text = live.Count.ToString();
        _live.Clear();
        if (_shape == Shape.Tall) foreach (var r in live) _live.AddChild(Slip(r, LiveActions(r), $"{Rooms.Format(Game, r["formatId"].Str)} · {Match(r)}"));
        else
        {
            float actions = live.Any(r => r["locked"].Bool) ? 224 : 100;
            var room = (_shape == Shape.Wide ? (Size.X - 56) * (_row is null ? .4f : 1 - _lobbyPart) : Size.X - 40) - actions;
            var (format, watching) = (room > 400, room > 520 || room > 400 && live.Any(r => r["watching"].Int > 0));
            var cols = new List<(string, float)> { ("Players", 3.1f) };
            if (format) cols.Add(("Format", .9f)); cols.Add(("Match", 1.25f)); if (watching) cols.Add(("Watching", 1.15f));
            _live.AddChild(Heads(cols, actions));
            foreach (var r in live)
            {
                List<Control> cells = [Versus(r)];
                if (format) cells.Add(Cell(Rooms.Format(Game, r["formatId"].Str))); cells.Add(Cell(Match(r))); if (watching) cells.Add(Eyes(r));
                _live.AddChild(Line(cells, cols, LiveActions(r), actions, 56));
            }
        }
        if (live.Count == 0) _live.AddChild(None("No live duels"));

        var invites = rooms.Where(Rooms.AsksMe).ToList();
        _inviteCount.Text = invites.Count.ToString();
        _invites.Clear();
        foreach (var r in invites)
        {
            var words = Ui.Col(2, Ui.Text(Rooms.Host(r), null, 13, 700, true), Ui.Text($"{Rooms.Format(Game, r["formatId"].Str)} · Best of {Rooms.Games(r)}", Look.Muted, 12, 500, true)).Grow().Middle();
            var buttons = Ui.Row(6, Ui.Button("Decline", () => Do(() => Play.Ask("room.decline", new Body { ["roomId"] = r["roomId"].Str }), "Not declined")),
                Rooms.Watchable(r) ? Ui.Button("Watch", () => Enter(r, true)) : null, Ui.Button("Accept", () => Enter(r, false), primary: true).Do(b => b.Disabled = Rooms.Full(r)));
            if (_shape == Shape.Tall) _invites.AddChild(Ui.Pad(Ui.Col(8, Ui.Row(10, Rooms.Face(Rooms.Host(r), 34), words), buttons.Do(b => b.Alignment = BoxContainer.AlignmentMode.End)), 16, 10));
            else _invites.AddChild(Ui.Pad(Ui.Row(10, Rooms.Face(Rooms.Host(r), 34), words, buttons).High(60), 16, 0));
            _invites.Finger(); _invites.AddChild(Ui.Line());
        }
        if (invites.Count == 0) _invites.AddChild(None("No invites"));
        if (_first?.GetParent() is { } col) col.MoveChild(_first, invites.Count > 0 ? AfterCreate : col.GetChildCount() - 1);
        if (focus.Name is not null && FindChild(focus.Name, true, false) is LineEdit back) { back.GrabFocus(); back.CaretColumn = focus.Caret; }
    }

    float _lobbyPart => _row is { } r && r.Size.X > 0 && r.GetChild(0) is Control c && c.Size.X > 0 ? c.Size.X / r.Size.X : .6f;

    // ---- words and cells ----
    static string Match(J r) => $"Game {r["game"].IntOr(1)} of {Rooms.Games(r)}";
    static string Seats(J r) => $"{r["seats"].Count(s => s["name"].Str != "")}/{r["seats"].Count}";
    string Words(J r) => $"{Rooms.Title(r)} · {Rooms.Format(Game, r["formatId"].Str)} · Best of {Rooms.Games(r)} · {Seats(r)}";
    static Control None(string text) => Ui.Pad(Ui.Text(text, Look.Dim), 16, 13);
    static Label Cell(string text) => Ui.Text(text, null, 13, 500, true);
    static Control Eyes(J r) => r["watching"].Int > 0 ? Ui.Row(5, Ui.Icon("eye", 14, Look.Muted), Ui.Muted(r["watching"].Int.ToString())) : new Control();
    static Control Who(string name, float size) => Ui.Row(10, Rooms.Face(name, size), Ui.Text(name, null, 13, 700, true));
    static Control Name(J r) => Ui.Row(6, Ui.Text(Rooms.Title(r), cut: true), r["locked"].Bool ? Ui.Icon("lock", 13, Look.Muted) : null, r.Has("lan") ? Ui.Chip("LAN").Do(c => { c.TooltipText = r["lan"].Str; c.MouseFilter = MouseFilterEnum.Stop; }) : null);
    static Control Versus(J r)
    {
        var names = r["seats"].Select(s => s["name"].Str).ToList();
        return Ui.Row(9, Rooms.Face(names.FirstOrDefault() ?? "", 26), Shared(names.FirstOrDefault() ?? ""), Ui.Text("vs", Look.Dim), Shared(string.Join(", ", names.Skip(1))));
        // Each gets room by its length.
        static Label Shared(string name) => Ui.Text(name, null, 13, 700, true).Do(l => l.Grow(false, Math.Clamp(name.Length, 3, 18)));
    }

    static Control Heads(List<(string Name, float Part)> cols, float actions)
    {
        var row = Ui.Row(10);
        foreach (var (name, part) in cols) row.AddChild(Ui.Caps(name).Do(l => { l.ClipText = true; l.Grow(false, part); }));
        row.AddChild(new Control { CustomMinimumSize = new(actions, 0) });
        return Ui.Pad(row.High(34), 16, 0);
    }

    static Control Line(List<Control> cells, List<(string Name, float Part)> cols, Control actions, float wide, float high)
    {
        var row = Ui.Row(10);
        for (var i = 0; i < cells.Count; i++) row.AddChild(cells[i].Grow(false, cols[i].Part));
        actions.CustomMinimumSize = new(wide, 0);
        row.AddChild(actions);
        return Ui.Col(0, Ui.Pad(row.High(high), 16, 0).Finger(), Ui.Line());
    }

    /// <summary>A phone shows two lines, the buttons in the second. A password needs one of its own.</summary>
    static Control Slip(J r, HBoxContainer actions, string words)
    {
        var first = r["phase"].Str == "waiting" ? Ui.Row(10, Rooms.Face(Rooms.Host(r), 30), Ui.Text(Rooms.Host(r), null, 14, 700, true), r["locked"].Bool ? Ui.Icon("lock", 14, Look.Muted) : null) : (HBoxContainer)Versus(r);
        var more = Ui.Lines(words + (r["watching"].Int > 0 ? $" · {r["watching"].Int} watching" : ""), Look.Muted, 12);
        Control second = r["locked"].Bool ? Ui.Col(8, more, actions) : Ui.Row(10, more.Grow().Middle(), actions);
        return Ui.Col(0, Ui.Pad(Ui.Col(6, first, second), 16, 11).Finger(), Ui.Line());
    }

    HBoxContainer Actions(params Node?[] buttons) { var row = Ui.Row(6, buttons); row.Alignment = BoxContainer.AlignmentMode.End; return row; }

    /// <summary>The password of a locked lobby. Enter does what the row's button does.</summary>
    LineEdit Secret(J r, bool watch)
    {
        var id = r["roomId"].Str;
        _typed.TryAdd(id, "");
        var box = Ui.Input("Password", _typed[id], s => _typed[id] = s, true).Named(id);
        box.CustomMinimumSize = new(110, box.CustomMinimumSize.Y - 4);
        box.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        box.TextSubmitted += _ => Enter(r, watch);
        return box;
    }

    HBoxContainer LobbyActions(J r)
    {
        if (r.Has("lan") && !r["same"].Bool) return Actions(Ui.Chip("Other Version"));
        var (full, watch) = (Rooms.Full(r), Rooms.Watchable(r));
        return Actions(r["locked"].Bool ? Secret(r, full && watch) : null, watch ? Ui.Button("Watch", () => Enter(r, true), size: Step.Small) : null, Ui.Button("Join", () => Enter(r, false), primary: true, size: Step.Small).Do(b => b.Disabled = full));
    }

    HBoxContainer LiveActions(J r) => Rooms.Watchable(r) ? Actions(r["locked"].Bool ? Secret(r, true) : null, Ui.Button("Watch", () => Enter(r, true), "eye", size: Step.Small)) : Actions();

    /// <summary>A lobby of the home network that is not in the list: the address of its host. A single open one is joined at once.</summary>
    void AskAddress()
    {
        Action close = () => { };
        Button go = null!;
        var bad = Ui.Lines("", Look.Red2).Do(l => l.Visible = false);
        var at = Ui.Input("192.168.1.17", "", s => go.Disabled = s.Trim() == "");
        at.MaxLength = 21; at.CustomMinimumSize = new(0, 36);
        async void Find()
        {
            if (go.Disabled) return;
            go.Disabled = true; bad.Visible = false;
            try
            {
                if (!await LocalDuels.Want()) throw new ApiError("offline", "Not connected", 0);
                var host = await HomeNetwork.Find(at.Text.Trim());
                if (!IsInstanceValid(at)) return;
                _near = HomeNetwork.Rows(Game, _rooms ?? []);
                var open = host["lobbies"].Where(l => l["gameId"].Str == Game).ToList();
                if (open.Count == 0) throw new ApiError("no_lobby", host["name"].Str + ": no open lobby", 404);
                close();
                Fill();
                if (open is not [var one] || one["locked"].Bool || one["taken"].Int >= one["seats"].Int) return;
                // One that is on the server too is joined there.
                var row = _near.Concat(_rooms ?? []).FirstOrDefault(r => r["roomId"].Str == one["roomId"].Str || r["roomId"].Str == one["online"].Str && one["online"].Str != "");
                if (!row.None && (!row.Has("lan") || row["same"].Bool)) Enter(row, false);
            }
            catch (ApiError e) { if (IsInstanceValid(bad)) { bad.Text = e.Message; bad.Visible = true; go.Disabled = false; } }
        }
        at.TextSubmitted += _ => Find();
        go = Ui.Button("Join", Find, primary: true).Do(b => b.Disabled = true);
        close = App.Dialog("Join LAN Lobby", Ui.Pad(Ui.Col(16, Ui.Field("Host's IP Address", at), bad, Ui.Row(Ui.Space(), Ui.Button("Cancel", () => close()), go)), 16, 16), 360);
        at.CallDeferred(Control.MethodName.GrabFocus);
    }

    /// <summary>The host's own PC runs a duel of the home network, unlike one on the server. Asked once for each host.</summary>
    void EnterNear(J r, bool watch)
    {
        var known = Settings.More.GetValueOrDefault("lan.hosts", "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
        var pc = $"{r["lan"].Str.Split(':')[0]} {r["pc"].Str}";
        void Go() => Do(async () =>
        {
            var room = await Rooms.JoinHost(r, watch, _typed.GetValueOrDefault(r["roomId"].Str, ""));
            _typed.Remove(r["roomId"].Str);
            if (Here) Route.Go(Rooms.At(room));
        }, "Not joined");
        if (watch || known.Contains(pc)) { Go(); return; }
        App.Ask($"This duel runs on the PC of {r["pc"].Str}. A changed app there could show your hidden cards. Join?", "Join", () =>
        {
            Settings.More["lan.hosts"] = string.Join('\n', known.Append(pc).TakeLast(50));
            Settings.Save();
            Go();
        });
    }

    void Enter(J r, bool watch) { if (r.Has("lan")) EnterNear(r, watch); else EnterRoom(r, watch); }
    void EnterRoom(J r, bool watch) => Do(async () =>
    {
        var id = r["roomId"].Str;
        var room = await Rooms.Join(id, watch, _typed.GetValueOrDefault(id, ""));
        _typed.Remove(id);
        if (Here) Route.Go(Rooms.At(room));
    }, "Not joined");

    async void Do(Func<Task> work, string failed)
    {
        try { await work(); FriendsInbox.Sync(); } catch (ApiError e) { App.Say($"{failed}: {e.Message}", true); }
        if (Here) Load();
    }
}
