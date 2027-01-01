using Godot;
using Omnigrave.Arenas;
using Omnigrave.Screens;
using Omnigrave.Tables;

namespace Omnigrave.Duel;

/// <summary>A duel at the table, the same for every game: the connection, the open question, the pace and the end. Parts[0] is the room; "watch" follows for a spectator.</summary>
public partial class DuelScreen : Screen
{
    public override Behind Stage => Behind.None;
    public override bool Full => Form is "tall" or "low";

    public string Room => Parts.ElementAtOrDefault(0) ?? "";
    public bool Watching => Parts.Contains("watch") || View["seat"].IntOr(0) < 0;
    public DuelGame Rules { get; private set; } = null!;
    public ArenaView? Arena { get; private set; }
    public TableView? Table { get; private set; }

    // ---- the duel ----
    /// <summary>The newest view on the table: turn, phase, seat, game.</summary>
    public J View { get; private set; }
    public object? Board { get; private set; }
    /// <summary>The seat at the bottom.</summary>
    public int Me => Math.Max(0, View["seat"].Int);
    public int TurnSeat => Over is null && !View.None ? Rules.TurnSeat : -1;
    public J RoomState => _state;
    J _state;
    /// <summary>The open question, unless the answer waits for something.</summary>
    public Prompt? Prompt => _undoAsked ? null : _prompt;
    Prompt? _prompt;
    public List<int> Picks { get; private set; } = [];
    public bool IsPicked(string key) => key != "" && _prompt is not null && _prompt.Options.Any(o => o.Target == key && Picks.Contains(o.Id));
    /// <summary>How the game ended: winner, reason, more, stats. Null while it goes on.</summary>
    public J? Over { get; private set; }
    public bool Offline { get; private set; }
    public bool Restoring { get; private set; }
    /// <summary>The card whose menu is open and the place of the pointer. `Options`: what it offers when that is not all it can do.</summary>
    public (string Key, Vector2 At, List<Option>? Options)? Focus { get; private set; }
    public OpenPile? Pile { get; private set; }
    /// <summary>A hand card lying where it was dropped, until the game follows.</summary>
    public (string Key, Spot Spot)? Laid { get; set; }
    /// <summary>What the preview shows.</summary>
    public object? Viewed { get; private set; }
    public List<J> Log { get; private set; } = [];
    readonly List<(string Name, string Text)> _chat = [];
    J? _undo;
    /// <summary>An undo is asked, by this player or the other.</summary>
    public bool Undoing => _undo is not null;
    bool _undoAsked, _undoRefused, _next;
    /// <summary>Before a sided game: this player's deck.</summary>
    public J FirstDeck { get; private set; }

    /// <summary>The own settings of the View panel.</summary>
    public static string PreviewText { get => Settings.More.GetValueOrDefault("duel.text", "M"); set { Settings.More["duel.text"] = value; Settings.Save(); } }

    public string SeatName(int seat) => _state["seats"].FirstOrDefault(s => s["seat"].Int == seat)["name"].Or($"Player {seat + 1}");
    bool Away(int seat) => _state["seats"].FirstOrDefault(s => s["seat"].Int == seat) is { None: false } s && s.Has("connected") && !s["connected"].Bool;

    // ---- coming and going ----
    bool _started, _dirty = true;
    string _form = "";
    /// <summary>"tall", "low" or "wide" on a phone or tablet, else empty.</summary>
    public string Form => TableView.Form(App.It.Size);

    public override void Build()
    {
        _form = Form;
        // The game may have its say in the frame: how wide the rail is, what lies over the table.
        if (Rules is null && DuelGames.For(Game) is { } rules) { Rules = rules; rules.Duel = this; }
        Frame();
        if (!_started) { _started = true; Start(); }
        else { Seat(); Change(); }
    }

    async void Start()
    {
        Stages.Begin("duel");
        if (Rules is not { } rules) { App.Say("This game has no table yet."); return; }
        DisplayServer.ScreenSetKeepOn(true);
        Settings.Changed += Changed;
        if (Kept) _opened = true;
        else
        {
            Omnigrave.Play.Got += Got;
            Omnigrave.Play.Online += Online;
            Rooms.Changed += RoomChanged;
        }
        if (!Kept) Report.About = new(Game, Room, () => _state["seats"].Any(s => s["bot"].Str != "" || s["isBot"].Bool), () => Task.FromResult<(string?, Image?)>((_lookName, GetViewport().GetTexture().GetImage())));
        if (Rooms.Get(Room) is { None: false } known) _state = known;
        try
        {
            await Task.WhenAll(rules.Load(), OpenArena());
            Stages.Tell("duel", "arena and rules here");
            // The backs are what is seen first.
            if (rules.Back != "") await Art.Get(rules.Back);
            if (!IsInstanceValid(this)) return;
            _ready = true;
            Stages.Tell("duel", "backs here");
            if (Kept) await Opened();
            else if (Omnigrave.Play.OpenFor(Room)) await Back();
        }
        catch (ApiError e) { if (IsInstanceValid(this)) App.Say(e.Message, true); }
    }
    bool _ready;
    /// <summary>A duel that is over and only looked at: nothing goes to the server.</summary>
    private protected virtual bool Kept => false;
    public bool Live => !Kept;
    private protected virtual Task Opened() => Task.CompletedTask;
    /// <summary>How much sooner than the table needs the next board may come.</summary>
    private protected virtual float Hurry => 1;
    string? _lookName;

    async Task Join()
    {
        var state = await Omnigrave.Play.Ask("room.join", new Body { ["roomId"] = Room, ["watch"] = Parts.Contains("watch"), ["password"] = Rooms.Password(Room) });
        if (!IsInstanceValid(this)) return;
        if (state["roomId"].Str != "") { _state = state; Gone(state); }
        Change();
    }

    async void Online(bool on)
    {
        if (!Omnigrave.Play.Its(Room)) return;
        if (!on) { ClaimAt = SideUntil = null; (_begins, _phase) = (false, ""); _queue.Clear(); _held = 0; _coming.Clear(); _arrived.Clear(); _latest = default; Rules.Lost(); Offline = true; Forget(); Pile = null; Change(); return; }
        if (_ready) await Back();
    }

    int _back;
    /// <summary>Into the room, or back into it. A duel that works on something long keeps the seat and is asked again; one that is gone leads to the Play page.</summary>
    async Task Back()
    {
        var mine = ++_back;
        while (true)
        {
            try { await Join(); return; }
            catch (ApiError e)
            {
                if (!IsInstanceValid(this) || mine != _back || !Omnigrave.Play.OpenFor(Room)) return;
                if (e.Code is not ("offline" or "room_busy"))
                {
                    _goes = true;
                    if (View.None) App.Say(e.Message, true); else App.Say("The Duel Has Ended");
                    Route.Go($"/{Game}/play");
                    return;
                }
            }
            await ToSignal(GetTree().CreateTimer(3), SceneTreeTimer.SignalName.Timeout);
            if (!IsInstanceValid(this) || mine != _back || !Omnigrave.Play.OpenFor(Room)) return;
        }
    }

    bool _goes;
    /// <summary>Leaving a running duel gives it up, so that is asked.</summary>
    public override bool Leave()
    {
        if (_goes || Kept || Watching || Offline || Over is { } o && !o["more"].Bool || _state["phase"].Str is not ("playing" or "siding")) return true;
        var to = Route.Wanted;
        App.Ask("Leave the Duel? It Counts as a Loss.", "Leave", () => { _goes = true; _ = Quietly("room.leave", Here); Route.Go(to); });
        return false;
    }

    public override void _ExitTree()
    {
        if (!IsQueuedForDeletion()) return;
        DisplayServer.ScreenSetKeepOn(false);
        Sound.Leave();
        Omnigrave.Play.Got -= Got;
        Omnigrave.Play.Online -= Online;
        Settings.Changed -= Changed;
        Rooms.Changed -= RoomChanged;
        Report.About = null;
        // Whoever watches and goes is no longer among the spectators. After the last game they stay in the lobby.
        if (Parts.Contains("watch") && _state["phase"].Str != "waiting") _ = Rooms.StopWatching(Room);
        Arena?.QueueFree();
        if (_big is not null && IsInstanceValid(_big)) _big.QueueFree();
    }

    // ---- the arena ----
    string _shown = "";
    async Task OpenArena()
    {
        var want = $"{Settings.Arena} {Settings.Mini}";
        if (_shown == want) return;
        _shown = want;
        var next = await ArenaView.Open(Settings.Arena, Settings.Mini, Settings.Quality);
        if (!IsInstanceValid(this) || _shown != want) { next.QueueFree(); return; }
        var (old, laid) = (Arena, Table);
        Arena = next;
        App.It.AddChild(next);
        Table = new TableView(next);
        next.World.AddChild(Table);
        Table.Labels = Settings.ZoneLabels;
        Table.Picked += (k, at) => { if (!Omnigrave.App.Covered) { if (Laid is not null) CloseFocus(); Focus = null; Rules.Pick(k, at); Change(); } };
        Table.Placed += s => { Rules.Place(s); Change(); };
        Table.Looked += k => { if (Rules.LookAt(k) is { } c) Show(c); };
        Table.Held += Hold;
        Table.Missed += () => { if (Focus is not null) CloseFocus(); };
        Table.Dropped = (k, s, at) => { var taken = Rules.Drop(k, s, at); if (taken) Laid = (k, s); Change(); return taken; };
        Sound.Enter(Settings.Arena);
        Table.Turned += () => _turned?.Invoke();
        _tableFor = "";
        Seat();
        // An ended duel stays ended: nobody is about to attack.
        Table.Over = laid?.Over ?? false;
        old?.QueueFree();
        if (Board is not null) Put(true);
    }

    async void Changed()
    {
        if (Table is not null) { Table.Labels = Settings.ZoneLabels; if (Settings.Arena + " " + Settings.Mini == _shown) await Arena!.SetQuality(Settings.Quality); }
        try { await OpenArena(); } catch (ApiError e) { App.Say(e.Message, true); }
        Change();
    }

    // ---- what the server sends ----
    // Boards and news play one after another: each waits until the one before has finished.
    readonly Queue<(Action Do, Func<float>? Hold)> _queue = new();
    double _held;
    J _latest;
    object? _latestBoard;
    readonly List<J> _arrived = [], _coming = [];

    void Got(string type, J b)
    {
        if (b["roomId"].Str is { Length: > 0 } id && id != Room) return;
        switch (type)
        {
            case "duel.view": Arrive(b); break;
            case "duel.events":
                var mine = Rules.Events([.. b["events"]]);
                if (b["past"].Bool) _queue.Enqueue((() => Note(mine), null)); else _arrived.AddRange(mine);
                break;
            case "duel.prompt": _queue.Enqueue((() => Ask(new Prompt(b)), null)); break;
            case "duel.over":
                var rest = _arrived.ToList(); _arrived.Clear();
                _queue.Enqueue((() => End(b, rest), null));
                break;
            case "room.deck": FirstDeck = b["deck"]; Change(); break;
            case "duel.undo.asked": _undo = b; _undoAsked = b["seat"].Int == Me && !Watching; Change(); break;
            case "duel.undo.done":
                _undo = null; _undoAsked = false;
                if (b["reason"].Str == "declined" && b["seat"].Int == Me) _undoRefused = true;
                if (Said(b) is { } text) App.Say(text);
                Change();
                break;
            case "duel.restoring": Restoring = b["on"].Bool; Change(); break;
            case "room.chat.line": _chat.Add((b["name"].Str, b["text"].Str)); if (_chat.Count > 50) _chat.RemoveAt(0); Change(); break;
            case "duel.clock": Clock(b); break;
        }
    }

    /// <summary>When the other player's absence may be claimed as a win, and when the next game starts by itself (<see cref="Seconds"/>).</summary>
    public double? ClaimAt { get; private set; }
    public double? SideUntil { get; private set; }
    void Gone(J room)
    {
        var runs = room["phase"].Str is "playing" or "siding";
        var gone = Watching || !runs ? default : room["seats"].FirstOrDefault(s => s["playerId"].Str != Rooms.Me && s["claimIn"].IsNumber);
        ClaimAt = gone.None ? null : Seconds + gone["claimIn"].Num;
        SideUntil = runs && room["sideTime"].IsNumber ? Seconds + room["sideTime"].Num : null;
    }

    string? Said(J b)
    {
        var mine = b["seat"].Int == Me;
        return b["reason"].Str switch { "declined" => mine ? "Undo declined" : null, "timeout" => mine ? "No answer to your undo" : null, "nothing" => "Nothing to undo", _ => null };
    }

    /// <summary>The duel is over and its lobby is open again.</summary>
    bool _lobby;
    void RoomChanged(J room)
    {
        if (room["roomId"].Str != Room) return;
        Gone(room);
        if (_phase == "siding" && room["phase"].Str == "playing") _begins = true;
        _phase = room["phase"].Str;
        // A lobby that waits for a rematch is not this duel any more: the finished table keeps its names and its score.
        if (room["phase"].Str == "waiting" && !View.None) { _lobby = true; Change(); return; }
        _lobby = false;
        if (room["phase"].Str == "siding") _queue.Enqueue((() => { _state = room; Change(); }, null)); else { _state = room; Change(); }
    }

    /// <summary>A new game of the match has begun, and its first board is still to come.</summary>
    bool _begins;
    string _phase = "";
    /// <summary>Is this the board of a later game? After an undo the server may send the end of a game again under the number of the next: then only its events tell, which start anew.</summary>
    static bool Later(J was, J v) => was["game"].Int != v["game"].Int || v["lastSeq"].Long < was["lastSeq"].Long && v["rewinds"].Int <= was["rewinds"].Int;

    void Arrive(J v)
    {
        var board = Rules.Read(v["board"]);
        if (_latest.None) Stages.Tell("duel", "first board");
        var next = !_latest.None && (_begins || Later(_latest, v));
        _begins = false;
        var fresh = _latest.None || next || _latest["rewinds"].Int != v["rewinds"].Int;
        if (fresh) while (_queue.Count > 0) _queue.Dequeue().Do();
        if (fresh) _held = 0;
        var (before, news) = (_latestBoard, _arrived.ToList());
        (_latest, _latestBoard) = (v, board);
        _arrived.Clear();
        foreach (var (step, own) in fresh || before is null ? [(board, news)] : Rules.Steps(before, news, board))
        {
            if (own.Count > 0) _queue.Enqueue((() => { Note(own); _coming.AddRange(own); Rules.News(own); }, null));
            var first = next;
            _queue.Enqueue((() => Take(v, step, first), () => _takes));
            next = false;
        }
    }
    /// <summary>For the tools: a board from a file, as if the server had sent it.</summary>
    internal void Try(J view) => Arrive(view);
    float _takes;
    /// <summary>The table stands and the first board is here.</summary>
    public bool Stands => _ready && Table is not null && _queue.Count > 0 || !View.None;
    /// <summary>What the duel waits for, for the tools.</summary>
    public string Waits => $"{_queue.Count} steps wait, {_held - Time.GetTicksMsec():0} ms held, table {(_ready ? Table is null ? "missing" : "there" : "not ready")}, coin {Screens.CoinFlip.Open}";

    /// <summary>The games of the match that had a winner when this one began; -1 when it was over already.</summary>
    int _counted = -1;
    int Counted => _state["wins"][0].Int + _state["wins"][1].Int;

    /// <summary>This board is on the table now. Its question follows.</summary>
    void Take(J v, object board, bool next)
    {
        next |= !View.None && Later(View, v);
        var again = View.None || next || View["rewinds"].Int != v["rewinds"].Int;
        if (next) { Log = []; Over = null; _next = false; if (Table is not null) Table.Over = false; }
        else if (!View.None && View["rewinds"].Int != v["rewinds"].Int) Log = [.. Log.Where(l => l["seq"].Long <= v["lastSeq"].Long)];
        if (again) { Rules.Lost(); _counted = _state["phase"].Str == "playing" ? Counted : -1; }
        Forget();
        Offline = Restoring = _undoRefused = false;
        var before = again ? null : Board;
        (View, Board) = (v, board);
        var news = _coming.ToList();
        _coming.Clear();
        _takes = 0;
        if (Table is not null)
        {
            Ready_(board);
            var laid = Rules.Lay(board, before, news);
            laid.Fresh = before is null;
            if (before is not null && Settings.Motion) _takes = Rules.Takes(news, laid) / (float)Settings.Speed;
            Table.Drops = Rules.Drops();
            Dress(laid);
            DuelSounds.Heard(Game, news, Me, k => Table.Across(k), laid.Blows.Count > 0);
            Table.Lay(laid);
            First();
            _marked = true;
        }
        // The board comes before its question, which the drop may answer: what was dropped where stays known until then.
        if (again) Laid = null;
        if (before is not null) for (var s = 0; s < 2; s++) if (_lives[s] is { } had && Rules.Life(s) - had is var n and not 0) Float(s, n);
        for (var s = 0; s < 2; s++) _lives[s] = Rules.Life(s);
        Rules.Shown(board, before, news);
        if (!_opened && !Watching) { _opened = true; _ = Quietly("duel.open", new Body { ["roomId"] = Room }); }
        Change();
    }
    readonly int?[] _lives = new int?[2];
    bool _opened, _marked;

    void Note(List<J> news) { var last = Log.Count > 0 ? Log[^1]["seq"].Long : -1; Log.AddRange(news.Where(e => e["seq"].Long > last)); if (Log.Count > 500) Log.RemoveRange(0, Log.Count - 500); _dirty = true; }

    void Ask(Prompt p)
    {
        if (Offline || View.None || Watching || Over is not null) return;
        _prompt = p; Picks = []; Focus = null;
        _marked = false;
        if (!Rules.Asked(p) && _prompt == p) { Laid = null; Table?.PutBack(); }
        Change();
    }

    void End(J b, List<J> rest)
    {
        if (rest.Count > 0) { Note(rest); Rules.News(rest); }
        if (!b["more"].Bool) ClaimAt = SideUntil = null;
        Over = b; _prompt = null; Focus = null; _left[0] = _left[1] = null; _runs[0] = _runs[1] = false;
        if (Table is not null) { Table.Over = true; var won = !b["winner"].IsNumber ? 0 : b["winner"].Int == Me ? 1 : -1; if (won != 0) Sound.Play(won > 0 || Watching ? "win" : "lose", after: .4); if (won != 0) Table.Effects.Play(new Fx(won > 0 ? "win" : "lose", Side: won), null, null); }
        Change();
    }

    void Forget() { _prompt = null; Picks = []; Focus = null; }

    // ---- answers ----
    /// <summary>Takes an answer: one of several cards is marked, a single one goes out at once.</summary>
    public void Choose(Option o)
    {
        if (_prompt is not { } p || !p.Options.Contains(o)) return;
        Focus = null;
        Rules?.Chosen(o);
        if (p.Many && o.Target != "")
        {
            if (!Picks.Remove(o.Id) && Picks.Count < p.Max) Picks.Add(o.Id);
            Change();
            return;
        }
        Picks = [o.Id];
        Send();
    }

    /// <summary>Sends the marked answers. `auto`: nobody chose, the screen passes by itself.</summary>
    public async void Send(bool auto = false)
    {
        if (_prompt is not { } p) return;
        Rules.Sent();
        var body = new Body { ["roomId"] = Room, ["promptId"] = p.Id, ["picks"] = Picks.ToList(), ["auto"] = auto ? true : null, ["revision"] = p.Body.Has("revision") ? p.Body["revision"].Int : null };
        _prompt = null; Focus = null; Pile = null;
        Change();
        var seen = View.Raw;
        try { await Omnigrave.Play.Ask("duel.answer", body); }
        catch (ApiError e)
        {
            if (!IsInstanceValid(this)) return;
            Laid = null; Table?.PutBack();
            // A code for a text: the question had changed. No seat: another device of the player has it, and it is taken back.
            if (e.Code != "not_seated" && e.Message.Contains(' ')) App.Say(e.Message, true);
            // Taken over by another device of the player, say: the seat is taken back, and the question comes again.
            await ToSignal(GetTree().CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
            if (!IsInstanceValid(this) || _prompt is not null || Offline || Over is not null || View.Raw != seen) return;
            await Back();
        }
    }

    /// <summary>Asks first when the player wants that, then answers, unless the question has changed meanwhile.</summary>
    public void Confirmed(bool ask, string text, string yes, Option o, Action<Option>? choose = null)
    {
        var p = _prompt;
        void Go() { if (_prompt == p) (choose ?? Choose)(o); }
        if (ask) App.Ask(text, yes, Go); else Go();
    }

    async Task Quietly(string type, Body body) { try { await Omnigrave.Play.Ask(type, body); } catch (ApiError e) { if (e.Code != "offline" && type != "duel.open") App.Say(e.Message, true); } }
    Body Here => new() { ["roomId"] = Room };
    public bool CanUndo => !Watching && Over is null && _undo is null && !_undoRefused && View["undosLeft"].IntOr(1) != 0;
    public void Undo() { if (CanUndo) _ = Quietly("duel.undo", Here); }
    public void Surrender() => App.Ask("Surrender This Duel?", "Surrender", () => _ = Quietly("duel.surrender", Here));

    /// <summary>Opens the menu of a card at the pointer. Its lines come from the game's Menu.</summary>
    public void OpenMenu(string key, Vector2 at, List<Option>? options = null) { Focus = (key, at, options); Change(); }
    public void CloseFocus() { Focus = null; if (Laid is not null) { Laid = null; Table?.PutBack(); } Change(); }
    /// <summary>Opens a pile, or closes it when it is the open one.</summary>
    public void OpenPile(int seat, string pile) { Pile = Pile is { } p && p.Seat == seat && p.Pile == pile ? null : new(seat, pile); Change(); }
    /// <summary>Shows a card in the preview.</summary>
    public void Show(object? card, string? name = null) { if (Equals(Viewed, card)) return; Viewed = card; _lookName = name; Preview(); }

    // ---- each frame ----
    /// <summary>Something that shows has changed: marks on the table and the panels follow before the next frame.</summary>
    public void Change() => _dirty = true;

    /// <summary>Only marks on the table have changed; the panels stay as they are.</summary>
    public void Mark() => _marks = true;
    bool _marks;

    string _tableFor = "";
    void Ready_(object board)
    {
        var kind = Rules.Kind(board) + "|" + _form;
        if (_tableFor == kind) return;
        _tableFor = kind;
        Table!.Back = Rules.Back;
        Table.Use(Rules.Layout(board, _form));
    }

    void Put(bool fresh)
    {
        if (Table is null || Board is null) return;
        var was = _tableFor;
        Ready_(Board);
        var laid = Rules.Lay(Board, null, []);
        laid.Fresh = fresh || was != _tableFor;
        Table.Drops = Rules.Drops();
        Dress(laid);
        Table.Lay(laid);
        First();
    }
    bool _seen;
    // The first board of all: the camera comes down to it.
    void First() { if (_seen) return; _seen = true; if (!Kept) Table!.Opening(); }

    // A deck may have a card back of its own.
    void Dress(Laid laid)
    {
        if (!_state["seats"].Any(s => s["back"].IsText)) return;
        for (var i = 0; i < laid.Pieces.Count; i++)
        {
            var p = laid.Pieces[i];
            var seat = p.Side > 0 ? Me : 1 - Me;
            if (p.Back == "" && _state["seats"].FirstOrDefault(s => s["seat"].Int == seat)["back"] is { IsText: true } back) laid.Pieces[i] = p with { Back = "/content/backs/" + Api.Part(back.Str) };
        }
    }

    public override void _Process(double delta)
    {
        if (Form != _form && _started) { _form = Form; Omnigrave.App.It.Shell.Refresh(); this.Clear(); Frame(); Seat(); _dirty = true; }
        WatchRail();
        if (_ready && Table is not null)
        {
            var now = Time.GetTicksMsec();
            while (_queue.Count > 0 && now >= _held && !Screens.CoinFlip.Open)
            {
                var (act, hold) = _queue.Dequeue();
                act();
                if (hold is not null && hold() is var ms and > 0) _held = now + ms / Hurry;
            }
        }
        Tick();
        if (_marks && !_dirty && Rules is not null) Put(false);
        _marks = false;
        if (!_dirty) return;
        // While a button is held down nothing is painted anew, or the press would be lost with it.
        if (Input.IsMouseButtonPressed(MouseButton.Left) && GetViewport().GuiGetHoveredControl() is BaseButton { ToggleMode: false, ButtonPressed: true } held && IsAncestorOf(held)) return;
        _dirty = false;
        if (Rules is null) return;
        Rules.Changed();
        if (!_marked) Put(false);
        _marked = false;
        Paint();
    }

    Vector2 _rightAt = new(-99, -99);
    // The right button turns the camera; a click with it takes a payment back, wherever the pointer is.
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Right } b) return;
        if (b.Pressed) { _rightAt = b.GlobalPosition; return; }
        if ((b.GlobalPosition - _rightAt).Length() < 5 && !Omnigrave.App.Covered && Rules is not null && !Kept && _undo is null && Rules.TakeBack()) Change();
        _rightAt = new(-99, -99);
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } k || k.CtrlPressed || k.AltPressed || k.MetaPressed || App.Covered || Rules is null) return;
        if (GetViewport().GuiGetFocusOwner() is LineEdit) return;
        switch (k.Keycode)
        {
            case Key.Escape:
                var open = Focus is not null || Pile is not null || Picks.Count > 0 || _logOpen || _viewOpen;
                var closed = Rules.Close() || open;
                if (Focus is not null) CloseFocus();
                Pile = null; Picks = []; _logOpen = _viewOpen = false;
                if (!closed && _undo is null && Prompt?.Of("cancel") is { } cancel) Choose(cancel);
                Change();
                break;
            case Key.U: Undo(); break;
            case Key.Space when Prompt is { } p && _undo is null: if (Rules.KeyDown(Key.Space)) break; if (p.Of("pass") is { } pass) Choose(pass); break;
            case Key.Enter or Key.KpEnter when Prompt is { Many: true } p && Picks.Count >= p.Min: Send(); break;
            case >= Key.Key1 and <= Key.Key9 when !Watching && Pile is null && Table is not null:
                var keys = Table.HandKeys.ToList();
                var i = (int)(k.Keycode - Key.Key1);
                if (i < keys.Count && Table.Anchor(keys[i]) is { } r) { Focus = null; Rules.Pick(keys[i], new(r.GetCenter().X, r.Position.Y)); Change(); }
                break;
            default: if (!Rules.KeyDown(k.Keycode)) return; Change(); break;
        }
        AcceptEvent();
    }
}
