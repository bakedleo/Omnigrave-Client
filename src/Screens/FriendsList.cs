using Godot;

namespace Omnigrave.Screens;

/// <summary>Friends, requests and the open chat.</summary>
public partial class FriendsList : PanelContainer
{
    readonly Action? _close;
    VBoxContainer _list = null!, _lines = null!, _all = null!;
    Label _online = null!;
    Button _hidden = null!;
    Control _add = null!;
    LineEdit _name = null!, _text = null!;
    PanelContainer? _chat;
    ScrollContainer _roll = null!;
    string _with = "";

    public FriendsList() : this(null) { }
    public FriendsList(Action? close) { _close = close; SizeFlagsHorizontal = SizeFlags.ExpandFill; SizeFlagsVertical = SizeFlags.ExpandFill; }

    public override void _EnterTree() { FriendsLine.Changed += Fresh; FriendsInbox.Changed += Fresh; FriendsLine.Said += Said; Rooms.Changed += Room; }
    public override void _ExitTree() { FriendsLine.Changed -= Fresh; FriendsInbox.Changed -= Fresh; FriendsLine.Said -= Said; Rooms.Changed -= Room; }
    void Room(J r) => Fresh();

    public override void _Ready()
    {
        _online = Ui.Muted("");
        _hidden = Ui.Button("Hidden", () => { Friends.Close(); Route.Go("/account/privacy"); }, "hide", size: Step.Small).Do(b => b.TooltipText = "Friends See You as Offline");
        _name = Ui.Input("Username");
        _name.TextSubmitted += _ => Ask();
        _add = Ui.Pad(Ui.Row(8, _name, Ui.Button("Send", Ask, primary: true)), 12, 8);
        _add.Visible = false;
        _list = Ui.Col(0);
        var bar = new PanelContainer { CustomMinimumSize = new(0, 46) };
        bar.AddThemeStyleboxOverride("panel", LookTheme.Pad(new RuleBox(), 16));
        AddChild(_all = Ui.Col(0, bar.With(Ui.Row(8, Ui.Title("Friends"), Ui.Space(), _hidden, _online,
            Ui.Button("Add Friend", () => { _add.Visible = !_add.Visible; if (_add.Visible) _name.GrabFocus(); }, "plus", size: Step.Small), _close is null ? null : Ui.IconButton("x", "Close", _close, Step.Small))),
            _add, Ui.Scroll(_list)));
        Fresh();
        FriendsLine.LookAgain();
    }

    void Ask()
    {
        var name = _name.Text.Trim();
        if (name != "") App.Try(async () => { await FriendsLine.Friendship("ask", name); App.Say("Request Sent to " + name); if (!IsInstanceValid(this)) return; _name.Text = ""; _add.Visible = false; });
    }

    static void Act(string what, string name) => App.Try(() => FriendsLine.Friendship(what, name));

    bool _due;
    /// <summary>Builds the list again before the next frame, however much changed.</summary>
    void Fresh() { if (_due) return; _due = true; Callable.From(() => { _due = false; if (IsInstanceValid(this) && IsInsideTree()) Build(); }).CallDeferred(); }

    void Build()
    {
        _online.Text = FriendsLine.Online + " online";
        _hidden.Visible = FriendsLine.Hidden;
        _list.Clear();
        foreach (var i in FriendsInbox.Rooms_) _list.AddChild(Ui.Pad(FriendsInbox.Card(i, null), 8, 6, 8, 8));
        foreach (var name in FriendsLine.Incoming)
            Row(Rooms.Face(name, 36), name, Ui.Muted("Asks to be friends", 12), null, Ui.Button("Block", () => Block(name), size: Step.Small), Ui.Button("Decline", () => Act("decline", name), size: Step.Small), Ui.Button("Accept", () => Act("accept", name), primary: true, size: Step.Small));
        var lobby = Rooms.Sitting;
        foreach (var f in FriendsLine.Friends.OrderBy(f => f.Rank).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            var game = Session.Game(f.Game)["name"].Or(f.Game);
            var (words, dot) = f.State switch { "duel" => ("In Duel · " + game, Look.Gold), "lobby" => ("In Lobby · " + game, Look.Blue), "online" => ("Online", Look.Green), "away" => ("Away", Look.Dim), _ => ("Offline", Look.Dim) };
            var asked = !lobby.None && lobby["invited"].Any(n => FriendsLine.Same(n.Str, f.Name));
            var invite = !lobby.None && f.State is not ("offline" or "duel") && lobby["seats"].All(s => !FriendsLine.Same(s["name"].Str, f.Name))
                ? Ui.Button(asked ? "Invited" : "Invite", () => App.Try(async () => { await Rooms.Invite(lobby["roomId"].Str, f.Name); App.Say("Invited " + f.Name); }), size: Step.Small).Do(b => b.Disabled = asked) : null;
            var chat = f.Unread > 0 ? Ui.Button(f.Unread.ToString(), () => Talk(f.Name), primary: true, size: Step.Small) : Ui.IconButton("chat", "Chat with " + f.Name, () => Talk(f.Name), Step.Small);
            if (f.Unread > 0) chat.TooltipText = "Chat with " + f.Name;
            Row(Rooms.Face(f.Name, 36, f.Picture), f.Name, Ui.Row(6, new Dot { Color = dot }, Ui.Text(words, Look.Muted, 12, 500, true)), () => { Friends.Close(); Route.Go("/profile/" + Api.Part(f.Name)); }, invite, chat);
        }
        foreach (var name in FriendsLine.Outgoing) Row(Rooms.Face(name, 36), name, Ui.Muted("Request Sent", 12), null, Ui.Button("Cancel", () => Act("decline", name), size: Step.Small));
        foreach (var name in FriendsLine.Blocked) Row(Rooms.Face(name, 36), name, Ui.Muted("Blocked", 12), null, Ui.Button("Unblock", () => Act("unblock", name), size: Step.Small));
        if (_list.GetChildCount() == 0) _list.AddChild(Ui.Pad(Ui.Muted(FriendsLine.Connected ? "No friends yet" : "Connecting"), 16, 14));
        if (FriendsLine.Open != (_with == "" ? null : _with)) Chat();
    }

    void Row(Control face, string name, Control under, Action? open, params Button?[] actions)
    {
        var words = Ui.Col(2, Ui.Text(name, null, 13, 700, true), under).Grow().Middle();
        Control line;
        var on = FriendsLine.Open is { } with && FriendsLine.Same(with, name);
        var inside = Ui.Row(10, face, words);
        if (open is null) line = Ui.Pad(inside, 16, 0).High(54);
        else { line = Ui.Item(Ui.Pad(inside, 4, 0), open, on, 54); line.TooltipText = "View Profile and Decks"; }
        // The buttons stand in the row itself, so that the mark of the chosen friend goes over its full width.
        if (on && actions.LastOrDefault() is { } talk) { talk.AddThemeStyleboxOverride("normal", LookTheme.Flat(Look.Wash, Look.Gold, 7)); talk.AddThemeColorOverride("icon_normal_color", Look.Gold2); }
        if (actions.Any(a => a is not null)) inside.AddChild(Ui.Row(6, actions).Finger());
        _list.AddChild(line);
        _list.AddChild(Ui.Line());
    }

    // ---- chat ----
    void Talk(string name) => App.Try(async () => { await FriendsLine.OpenChat(name); if (IsInstanceValid(this) && !App.Touch && _chat is not null) _text.GrabFocus(); });

    void Chat()
    {
        if (_chat is not null) { _all.RemoveChild(_chat); _chat.QueueFree(); _chat = null; }
        _with = FriendsLine.Open ?? "";
        if (_with == "") return;
        var name = _with;
        _lines = Ui.Col(6);
        _roll = Ui.Scroll(Ui.Pad(_lines, 14, 8));
        _roll.GetVScrollBar().Changed += End;
        _text = Ui.Input("Message").Named("Message");
        _text.MaxLength = 500;
        _text.TextSubmitted += _ => Send();
        _text.KeepEditingOnTextSubmit = true;
        var bar = new PanelContainer { CustomMinimumSize = new(0, 46) };
        bar.AddThemeStyleboxOverride("panel", LookTheme.Pad(new RuleBox(), 16));
        _chat = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = .85f, ThemeTypeVariation = "Bare", CustomMinimumSize = new(0, 200) };
        _chat.AddChild(Ui.Col(0, Ui.Line(), bar.With(Ui.Row(6, Ui.Title("Chat · " + name, 17).Do(l => { l.ClipText = true; l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; l.Grow(); }), Ui.Button("Block", () => Block(name), size: Step.Small),
            Ui.Button("Remove", () => App.Ask($"Remove {name}?", "Remove", () => Act("remove", name)), size: Step.Small), Ui.IconButton("x", "Close Chat", () => { FriendsLine.Open = null; Fresh(); }, Step.Small))),
            _roll, Ui.Line(), Ui.Pad(Ui.Row(8, _text, Ui.IconButton("arrow", "Send", Send)), 12, 8)));
        _all.AddChild(_chat);
        Said(name);
    }

    static void Block(string name) => App.Ask($"Block {name}?", "Block", () => Act("block", name));
    void End() { if (IsInstanceValid(_roll)) _roll.ScrollVertical = (int)_roll.GetVScrollBar().MaxValue; }

    void Said(string name)
    {
        if (_chat is null || !FriendsLine.Same(name, _with)) return;
        _lines.Clear();
        var said = FriendsLine.Chats.GetValueOrDefault(name.ToLowerInvariant());
        foreach (var l in said ?? [])
        {
            var mine = l["from"].Str == Session.Name;
            var text = l["text"].Str;
            if (Shared(text) is { } path)
            {
                _lines.AddChild(Ui.Row(8, Ui.Text(mine ? "You" : l["from"].Str, mine ? Look.Gold2 : null, 13, 700), Ui.Button("View Shared Deck", () => { Friends.Close(); Route.Go(path); }, "deck", size: Step.Small)));
                continue;
            }
            var line = new RichTextLabel { FitContent = true, ScrollActive = false, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass, SelectionEnabled = !App.Touch };
            line.PushFont(Look.Sans(700)); line.PushColor(mine ? Look.Gold2 : Look.Text); line.AddText((mine ? "You" : l["from"].Str) + "  "); line.Pop(); line.Pop();
            line.AddText(text);
            _lines.AddChild(line);
        }
        if (said is { Count: 0 }) _lines.AddChild(Ui.Text("No messages yet", Look.Dim));
        if (said is null) _lines.AddChild(Ui.Text("Loading", Look.Dim));
    }

    void Send()
    {
        var (text, to) = (_text.Text.Trim(), _with);
        if (text == "") return;
        _text.Text = "";
        // What did not go out stands in the box again, unless something else is written there by now.
        App.Try(async () => { try { await FriendsLine.Send(to, text); } catch (ApiError) { if (IsInstanceValid(this) && _with == to && _text.Text == "") _text.Text = text; throw; } });
    }

    /// <summary>A link to a deck on this server, as today's app sends it. Nothing else a player writes is ever opened.</summary>
    static string? Shared(string text)
    {
        var home = Session.Info["address"].Or(Api.Server).TrimEnd('/') + "/#/profile?";
        if (!text.StartsWith(home, StringComparison.Ordinal)) return null;
        var q = text[home.Length..].Split('&').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).GroupBy(p => p[0]).ToDictionary(p => p.Key, p => Uri.UnescapeDataString(p.First()[1].Replace('+', ' ')));
        return q.TryGetValue("player", out var player) && q.TryGetValue("deck", out var deck) && Guid.TryParse(deck, out _) ? $"/profile/{Api.Part(player)}/{deck}" : null;
    }

    partial class Dot : Control
    {
        public Color Color;
        public Dot() { CustomMinimumSize = new(8, 8); SizeFlagsVertical = SizeFlags.ShrinkCenter; MouseFilter = MouseFilterEnum.Ignore; }
        public override void _Draw() => DrawCircle(Size / 2, 4, Color, true, -1, true);
    }
}

/// <summary>Lies over the screens: the drawer, the invitations that pop up, and the clock of the friends' line.</summary>
public partial class FriendsLayer : Control
{
    const float Wide = 380, AwayAfter = 300, PopupFor = 15;
    Control? _drawer, _popup;
    string _popped = "", _look = "";
    double _still, _shown;
    ulong _last = Time.GetTicksMsec();

    public bool Drawer => _drawer is not null;
    public FriendsLayer() { this.Fill(); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Ready() { FriendsLine.Looking = () => (_drawer is not null || Friends.Beside) && !Away; Resized += Place; }

    static bool Away => DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Minimized;

    public void Show(bool on)
    {
        if (on == Drawer) return;
        if (on)
        {
            AddChild(_drawer = new PanelContainer { MouseFilter = MouseFilterEnum.Stop }.With(new FriendsList(Friends.Close)));
            _drawer.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
            Gone();
        }
        else { _drawer!.QueueFree(); _drawer = null; Next(); }
        Place();
    }

    /// <summary>Something about friends or invitations changed, or the title bar was built again.</summary>
    public void Fresh()
    {
        var look = $"{Look.Theme} {App.Phone} {App.Upright}";
        if (look != _look) { _look = look; if (Drawer) { Show(false); Show(true); } Gone(); }
        Next();
        Callable.From(Place).CallDeferred();
    }

    void Place()
    {
        if (!IsInsideTree()) return;
        var (l, t, r, b) = App.Safe;
        var under = App.Upright && Route.Now is { Game: not "" } and not Duel.DuelScreen ? 54 + b : 0;
        if (_drawer is not null)
        {
            var w = App.Upright ? Size.X : Math.Min(Wide, Size.X) + r;
            _drawer.Position = new(Size.X - w, Shell.Bar + t);
            _drawer.Size = new(w - (App.Upright ? 0 : r), Size.Y - Shell.Bar - t - under);
        }
        if (_popup is not null) { var w = Math.Min(330, Size.X - 24); _popup.Position = new(Size.X - w - 14 - r, Shell.Bar + t + 8); _popup.Size = new(w, 0); }
        // The panel stands beside the page where there is room for both. A duel's table keeps its size.
        if (Route.Now is { } s && IsInstanceValid(s) && s.IsInsideTree()) { var room = _drawer is not null && Size.X >= 1100 && s is not Duel.DuelScreen ? -Wide : 0; if (s.OffsetRight != room) s.OffsetRight = room; }
    }

    // ---- invitations that pop up, one at a time ----
    void Gone() { _popup?.QueueFree(); _popup = null; _popped = ""; }

    void Next()
    {
        // On Play its own list shows them, and in a duel nothing gets in the way.
        var here = Session.In && _drawer is null && !Friends.Beside && Route.Now is not Duel.DuelScreen;
        var room = here ? FriendsInbox.Rooms_.Find(i => !FriendsInbox.Hidden.Contains(i.Room) && !(Route.Now is PlayRooms p && p.Game == i.Game)) : null;
        var ask = here && room is null ? FriendsLine.Incoming.Find(n => !FriendsInbox.Hidden.Contains("friend:" + n)) : null;
        var id = room?.ToString() ?? (ask is null ? "" : "friend:" + ask);
        if (id == _popped) return;
        Gone();
        _popped = id;
        if (id == "") return;
        _shown = 0;
        void Hide() { FriendsInbox.Hidden.Add(room?.Room ?? "friend:" + ask); Callable.From(Next).CallDeferred(); }
        _hide = Hide;
        AddChild(_popup = room is not null ? FriendsInbox.Card(room, Hide) : FriendsInbox.Ask(ask!, Hide));
        Place();
    }
    Action _hide = () => { };

    public override void _Input(InputEvent e) => _still = 0;

    double _look2;
    public override void _Process(double delta)
    {
        FriendsLine.Pump();
        // The device slept: the line may be dead without saying so.
        var now = Time.GetTicksMsec();
        if (now - _last > 30_000) FriendsLine.Again();
        _last = now;
        _still += delta;
        if (_popup is not null && (_shown += delta) > PopupFor) _hide();
        if ((_look2 += delta) < 1) return;
        _look2 = 0;
        FriendsLine.Away(_still > AwayAfter || Away);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationPaused) FriendsLine.Away(true);
        else if (what is (int)NotificationApplicationResumed) { _still = 0; FriendsLine.LookAgain(); }
    }

    public override void _UnhandledKeyInput(InputEvent e) { if (e is InputEventKey { Pressed: true, Keycode: Key.Escape } && Drawer && !App.Covered) { Friends.Close(); GetViewport().SetInputAsHandled(); } }
}
