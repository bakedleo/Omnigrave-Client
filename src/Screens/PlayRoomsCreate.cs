using Godot;

namespace Omnigrave.Screens;

/// <summary>
/// Opening a lobby: its name, who may come in, or a bot. On Play and on a game's Home; there it leads back to the lobby or duel the player is still in.
/// `more` stands in the last row.
/// </summary>
public partial class CreateLobby : PanelContainer
{
    readonly string _game;
    readonly bool _home;
    readonly Control[] _more;
    string _name = "", _kind = "anyone";
    bool _busy;
    J _mine;

    public CreateLobby() : this("", false) { }
    public CreateLobby(string game, bool home, params Control[] more)
    {
        (_game, _home, _more) = (game, home, more);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (home) ThemeTypeVariation = "Bare";
    }

    public override void _EnterTree() { Rooms.Changed += Saw; Rooms.Stale += Look_; Outage.Changed += Build; }
    public override void _ExitTree() { Rooms.Changed -= Saw; Rooms.Stale -= Look_; Outage.Changed -= Build; }
    void Saw(J room) { if (_home && room["gameId"].Str == _game) Look_(); }

    public override void _Ready() { Build(); Look_(); Resized += () => { if (Wide_ != _was) Callable.From(Build).CallDeferred(); }; }

    async void Look_()
    {
        if (Rooms.Welcome.None) return;
        if (_home) try { var mine = await Rooms.Own(_game); if (!IsInstanceValid(this)) return; _mine = mine; } catch (ApiError) { return; }
        Build();
    }

    int _was = -1;
    /// <summary>All in a row, the button below, or each part on its own. On Home they stand under each other, whatever the width.</summary>
    int Wide_ => _home ? App.It.Size.X is > 600 and <= 900 && Size.X >= 480 ? 1 : 0 : Size.X >= 760 ? 2 : Size.X >= 480 ? 1 : 0;

    void Build()
    {
        if (!IsInsideTree()) return;
        var typed = FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().FirstOrDefault() is { } had && had.HasFocus() ? had.CaretColumn : -1;
        _was = Wide_;
        foreach (var m in _more) m.GetParent()?.RemoveChild(m);
        this.Clear();
        var mine = !_mine.None;
        var bots = Rooms.Bots(_game).Count > 0 || Rooms.Welcome.None;
        if (!bots && _kind == "bot") _kind = "anyone";
        var name = Ui.Input(Session.Name + "'s table", _name, s => _name = s);
        name.MaxLength = 40; name.Editable = !mine;
        name.TextSubmitted += _ => Create();
        List<(string, string)> kinds = [("anyone", "Public"), ("password", "Private"), ("invite", "Invite Only")];
        if (bots) kinds.Add(("bot", "Bot"));
        // Invitations go over the server.
        if (Outage.On && _kind == "invite") _kind = "anyone";
        var kind = Ui.Choice(kinds, _kind, k => _kind = k, true);
        foreach (var b in kind.FindChildren("*", "Button", true, false).OfType<Button>()) { b.Disabled = mine || Outage.On && b.Text == "Invite Only"; foreach (var s in new[] { "normal", "hover", "pressed", "disabled" }) b.AddThemeStyleboxOverride(s, Tight(b, mine && s == "disabled" && b.ButtonPressed ? "pressed" : s)); if (mine && b.ButtonPressed) b.AddThemeColorOverride("font_disabled_color", Look.Gold2); }
        var go = mine ? Ui.Button(_mine["phase"].Str == "waiting" ? "Return to Lobby" : "Return to Duel", () => Route.Go(Rooms.At(_mine)), primary: true) : Ui.Button("Create Lobby", Create, primary: true);
        go.CustomMinimumSize = new(145, go.CustomMinimumSize.Y);
        // Home has no room for the two labels unless the window is high. A phone held sideways keeps them.
        var bare = _home && App.It.Size.Y is > 500 and <= 1000;
        Control nameField = bare ? Ui.Col(name).Grow() : Ui.Field("Lobby Name", name).Grow(), kindField = bare ? Ui.Col(kind).Grow(false, 1.3f) : Ui.Field("Lobby Type", kind).Grow(false, 1.3f);
        if (mine) nameField.Modulate = kindField.Modulate = new(1, 1, 1, .5f);
        go.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        var last = Ui.Row(8).With(_more);
        Control all;
        if (_was == 2) all = Ui.Row(12, nameField, kindField, _more.Length > 0 ? last.Do(r => { r.SizeFlagsVertical = SizeFlags.ShrinkEnd; r.AddChild(go); r.MoveChild(go, 0); }) : go);
        else
        {
            go.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            last.AddChild(go);
            last.MoveChild(go, 0);
            all = _was == 1 ? Ui.Col(_home ? 10 : 16, Ui.Row(12, nameField, kindField), last) : Ui.Col(_home ? 10 : 16, nameField, kindField, last);
        }
        if (!_home) foreach (var c in all.FindChildren("*", "Control", true, false).OfType<Control>()) if (c is LineEdit || c is Button) c.CustomMinimumSize = new(c.CustomMinimumSize.X, c.ThemeTypeVariation == "Choice" ? 38 : 40);
        AddChild(Ui.Pad(all.Finger(), _home ? 12 : 16, _home ? 8 : 14));
        if (typed >= 0) { name.GrabFocus(); name.CaretColumn = typed; }
    }

    static StyleBox Tight(Button b, string state) { var s = (StyleBox)Look.Sheet.GetStylebox(state, "Choice").Duplicate(); s.ContentMarginLeft = s.ContentMarginRight = 7; return s; }

    /// <summary>The format of the deck picked on Home, which the lobby starts with. Without one, the game's own.</summary>
    async Task<string> Format()
    {
        try { await DeckBook.Load(); } catch (ApiError) { }
        var formats = Session.Game(_game)["formats"].ToList();
        var wanted = MyDecks.Get(Settings.More.GetValueOrDefault(_game + ".home.deck", ""))?.Format;
        var f = formats.FirstOrDefault(f => f["id"].Str == wanted);
        if (f.None) f = formats.FirstOrDefault(f => f["isDefault"].Bool);
        return (f.None ? formats.FirstOrDefault() : f)["id"].Str;
    }

    void Create()
    {
        if (_busy || !_mine.None) return;
        if (_kind == "password") AskPassword(); else Open("");
    }

    void AskPassword()
    {
        Action close = () => { };
        var password = Ui.Input(secret: true);
        password.CustomMinimumSize = new(0, 36);
        void Go() { if (password.Text == "") { password.GrabFocus(); return; } var said = password.Text; close(); Open(said); }
        password.TextSubmitted += _ => Go();
        close = App.Dialog("Private Lobby", Ui.Pad(Ui.Col(16, Ui.Field("Lobby Password", Shown(password)), Ui.Row(Ui.Space(), Ui.Button("Cancel", () => close()), Ui.Button("Create Lobby", Go, primary: true))), 16, 16), 360);
        password.CallDeferred(Control.MethodName.GrabFocus);
    }

    /// <summary>A password box with an eye that shows what is typed.</summary>
    public static Control Shown(LineEdit box) => Ui.Row(0, box, Ui.IconButton("eye", "Show Password", () => box.Secret = !box.Secret).Do(b => b.FocusMode = FocusModeEnum.Click));

    async void Open(string password)
    {
        _busy = true;
        try
        {
            if (_home && await Rooms.Own(_game) is { None: false } mine) { Route.Go(Rooms.At(mine)); return; }
            var bot = _kind == "bot" ? await Rooms.LastBot(_game) : "";
            if (_kind == "bot" && bot == "") throw new ApiError("no_bots", "This game has no available bots.", 400);
            var made = await Rooms.Create(_game, new Body
            {
                ["keepLobby"] = true, ["gameId"] = _game, ["formatId"] = await Format(), ["open"] = _kind is "anyone" or "password", ["botId"] = bot == "" ? null : bot,
                ["password"] = password == "" ? null : password, ["name"] = _name.Trim() == "" ? null : _name.Trim(), ["watchers"] = "anyone"
            }, password);
            var id = made["roomId"].Str;
            Route.Go($"/{_game}/lobby/{id}");
        }
        catch (ApiError e) { App.Say("Lobby not opened: " + e.Message, true); }
        finally { _busy = false; }
    }
}
