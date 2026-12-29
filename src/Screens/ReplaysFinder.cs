using Godot;

namespace Omnigrave.Screens;

/// <summary>A searched list that grows page by page: the match history and the replays.</summary>
partial class Finder : PanelContainer
{
    readonly string _path = "", _list = "", _none = "";
    readonly Func<J, Control> _line = null!;
    readonly VBoxContainer _hold = Ui.Col(0), _lines = Ui.Col(0);
    string _words = "", _game = "", _result = "", _against = "";
    bool _kept, _any;
    int _turn;
    J _last;

    public Finder() { }
    /// <summary>`path` answers with a list named `list` and the size of a full page; `line` draws one. `kinds` offers players or bots; `inside`: only the lines scroll.</summary>
    public Finder(string path, string list, string label, string none, Func<J, Control> line, bool kinds = false, bool favorites = false, bool inside = false)
    {
        (_path, _list, _none, _line) = (path, list, none, line);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var asks = Ui.Flow(8, Ui.Search(label, w => { _words = w.Trim(); Later(); }).Do(e => { e.MaxLength = 100; e.CustomMinimumSize = new(PageParts.Room.X < 600 ? PageParts.Room.X - 2 * PageParts.Side - 24 : 200, e.CustomMinimumSize.Y); }));
        // Beside each other on a phone, else as wide as their names.
        OptionButton Fit(OptionButton o, float wide) { if (PageParts.Room.X >= 600) { o.SizeFlagsHorizontal = SizeFlags.Fill; } o.CustomMinimumSize = new(wide * Math.Max(1, Look.Type), o.CustomMinimumSize.Y); return o; }
        if (Session.Games.Count > 1) asks.AddChild(Fit(Ui.Select(Session.Games.Select(g => (g["id"].Str, g["name"].Str)).Prepend(("", "All Games")), "", g => { _game = g; Load(false); }), 138));
        asks.AddChild(Fit(Ui.Select([("", "All Results"), ("win", "Wins"), ("loss", "Losses"), ("draw", "Draws")], "", r => { _result = r; Load(false); }), 118));
        if (kinds) asks.AddChild(Fit(Ui.Select([("", "Players and Bots"), ("players", "Players"), ("bots", "Bots")], "", a => { _against = a; Load(false); }), 156));
        if (favorites) asks.AddChild(Ui.Choice([(false, "All"), (true, "Favorites")], false, k => { _kept = k; Load(false); }));
        AddChild(Ui.Col(0, Ui.Pad(asks, 12, 12), Ui.Line(), inside ? PageParts.Page(_hold) : _hold));
        if (inside) SizeFlagsVertical = SizeFlags.ExpandFill;
        _hold.AddChild(PageParts.Loading());
        Load(false);
    }

    /// <summary>While someone types, the last word counts.</summary>
    async void Later()
    {
        var mine = ++_turn;
        await App.It.ToSignal(App.It.GetTree().CreateTimer(.25), SceneTreeTimer.SignalName.Timeout);
        if (IsInstanceValid(this) && mine == _turn) Load(false);
    }

    async void Load(bool next)
    {
        var mine = ++_turn;
        var ask = new Body();
        if (_words != "") ask["words"] = _words;
        if (_game != "") ask["game"] = _game;
        if (_result != "") ask["result"] = _result;
        if (_against != "") ask["bots"] = _against == "bots";
        if (_kept) ask["favorites"] = true;
        _any = ask.Count > 0;
        if (next) { ask["before"] = _last["at"].Str; ask["beforeId"] = _last["id"].Str; }
        try
        {
            var got = await Api.Post(_path, ask);
            if (!IsInstanceValid(this) || mine != _turn) return;
            var lines = got[_list];
            if (_lines.GetParent() is null) _hold.Clear().AddChild(_lines);
            foreach (var c in _hold.GetChildren()) if (c != _lines) { _hold.RemoveChild(c); c.QueueFree(); }
            if (!next) _lines.Clear();
            foreach (var l in lines) { _lines.AddChild(_line(l)); _last = l; }
            if (_lines.GetChildCount() == 0) _hold.AddChild(PageParts.Nothing(_any ? "Nothing Found" : _none));
            else if (lines.Count == got["page"].Int) _hold.AddChild(Ui.Pad(Ui.Row(Ui.Button("Show More", () => Load(true))), 16, 14));
        }
        catch (ApiError e)
        {
            if (!IsInstanceValid(this) || mine != _turn) return;
            if (_lines.GetParent() is null || next) { foreach (var c in _hold.GetChildren()) if (c != _lines) { _hold.RemoveChild(c); c.QueueFree(); } }
            else { _hold.RemoveChild(_lines); _hold.Clear(); }
            _hold.AddChild(PageParts.Failed(e.Message, () => Load(next)));
        }
    }

    public override void _Notification(int what) { if (what == NotificationPredelete && IsInstanceValid(_lines) && _lines.GetParent() is null) _lines.Free(); }
}
