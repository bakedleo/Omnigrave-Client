using Godot;

namespace Omnigrave.Screens;

/// <summary>Lobbies this player is invited to.</summary>
public static partial class FriendsInbox
{
    public sealed record Invite(string Room, string Game, string Format, string From, int Games, bool Watch, bool Full);
    public static List<Invite> Rooms_ { get; private set; } = [];
    /// <summary>Put away by hand or after a while; they stay in the drawer.</summary>
    public static readonly HashSet<string> Hidden = [];
    public static event Action? Changed;
    public static int Pending => Rooms_.Count + FriendsLine.Incoming.Count;
    static int _ticket;
    static bool _busy;

    public static void Start()
    {
        Rooms.Invited += i =>
        {
            _ticket++;
            var room = i["roomId"].Str;
            Rooms_ = [new(room, i["gameId"].Str, i["formatId"].Str, i["from"].Str, 0, false, false), .. Rooms_.Where(r => r.Room != room)];
            Hidden.Remove(room);
            Changed?.Invoke();
            Sync();
        };
        Rooms.Stale += Sync;
        Rooms.Changed += r => { if (Rooms_.Any(i => i.Room == r["roomId"].Str) && !Rooms.AsksMe(r)) Drop(r["roomId"].Str); };
    }

    public static void Forget() { _ticket++; Rooms_ = []; Hidden.Clear(); Changed?.Invoke(); }
    static void Drop(string room) { _ticket++; Rooms_ = [.. Rooms_.Where(i => i.Room != room)]; Changed?.Invoke(); }

    /// <summary>Asks the server which invitations still stand.</summary>
    public static async void Sync()
    {
        var mine = ++_ticket;
        List<J> list;
        try { list = await Rooms.List(); } catch (ApiError) { return; }
        if (mine != _ticket) return;
        Rooms_ = [.. list.Where(r => !Rooms.Watching.Contains(r["roomId"].Str) && Rooms.AsksMe(r)).Select(r => new Invite(r["roomId"].Str, r["gameId"].Str, r["formatId"].Str,
            Rooms_.Find(i => i.Room == r["roomId"].Str)?.From ?? Rooms.Host(r), Rooms.Games(r), Rooms.Watchable(r), Rooms.Full(r)))];
        Changed?.Invoke();
    }

    public static async void Answer(Invite i, bool join, bool watch = false)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            if (join)
            {
                if (Session.Game(i.Game).None) throw new ApiError("no_game", "This game is not available.", 400);
                if (Route.Now is Duel.DuelScreen) throw new ApiError("in_duel", "Finish your current duel before joining.", 400);
                var rooms = await Rooms.List();
                if (rooms.Any(r => r["roomId"].Str != i.Room && r["phase"].Str != "over" && Rooms.Mine(r))) throw new ApiError("in_lobby", "Leave your current lobby or match before joining another.", 400);
                if (!rooms.Any(r => r["roomId"].Str == i.Room && Rooms.AsksMe(r))) throw new ApiError("gone", "This invitation is no longer available.", 400);
                var room = await Rooms.Join(i.Room, watch);
                Friends.Close();
                Route.Go(Rooms.At(room));
            }
            else await Play.Ask("room.decline", new Body { ["roomId"] = i.Room });
            Drop(i.Room);
        }
        catch (ApiError e) { App.Say(e.Message, true); if (e.Code == "gone") Sync(); }
        finally { _busy = false; }
    }

    /// <summary>An invitation as a card. `hide` gives it a cross.</summary>
    public static Control Card(Invite i, Action? hide)
    {
        var name = Session.Game(i.Game)["name"].Or(i.Game);
        var row = Ui.Row(6, Ui.Space(), Ui.Button("Decline", () => Answer(i, false), size: Step.Small), i.Watch ? Ui.Button("Watch", () => Answer(i, true, true), size: Step.Small) : null,
            Ui.Button(i.Full ? "Full" : "Join Lobby", () => Answer(i, true), primary: true, size: Step.Small).Do(b => b.Disabled = i.Full));
        return Frame("mail", "Lobby Invite", $"{i.From} invited you to play", $"{name} · {Rooms.Format(i.Game, i.Format)}{(i.Games > 0 ? " · Best of " + i.Games : "")}", row, hide);
    }

    public static Control Ask(string name, Action hide)
    {
        void Say(string what) => App.Try(async () => { await FriendsLine.Friendship(what, name); hide(); });
        return Frame("friends", "Friend Request", $"{name} wants to be friends", "", Ui.Row(6, Ui.Space(), Ui.Button("Decline", () => Say("decline"), size: Step.Small), Ui.Button("Accept", () => Say("accept"), primary: true, size: Step.Small)), hide);
    }

    static Control Frame(string icon, string title, string what, string more, Control actions, Action? hide)
    {
        var p = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        p.AddThemeStyleboxOverride("panel", new InviteBox());
        return p.With(Ui.Pad(Ui.Col(6, Ui.Row(7, Ui.Icon(icon, 16, Look.Gold), Ui.Text(title, Look.Gold, 13, 700, true), hide is null ? null : Ui.IconButton("x", "Dismiss", hide, Step.Small, "Ghost")).High(28),
            Ui.Lines(what, null, 13, 700), more == "" ? null : Ui.Lines(more, Look.Muted, 12), actions), 15, 8, 12, 12));
    }

    /// <summary>A plate with a gold line on its left.</summary>
    sealed partial class InviteBox : StyleBox
    {
        readonly PlateBox _plate = new();
        public override void _Draw(Rid on, Rect2 r) { _plate.Draw(on, r); Brush.Frame(on, r, Look.Edge); Brush.Fill(on, new(r.Position, new(3, r.Size.Y)), Look.Gold); }
    }
}
