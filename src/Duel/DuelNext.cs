using Godot;

namespace Omnigrave.Duel;

/// <summary>Between two games of a match in a game without a side deck: the same deck again, and who goes first when this player picks.</summary>
public partial class DuelNext : CenterContainer
{
    /// <summary>Ready, with whether this player goes first when the choice is theirs.</summary>
    public Func<bool?, Task> Go = _ => Task.CompletedTask;
    public Func<Task> Unready = () => Task.CompletedTask;
    public Action? Surrender;
    /// <summary>How much of the right side the rail takes: this stands in the middle of the table.</summary>
    public Func<float> Over = () => 0;
    J _room;
    int _me;
    bool _sent, _first = true;

    public DuelNext() => MouseFilter = MouseFilterEnum.Stop;

    /// <summary>The state of the match: whose choice the first turn is, who is ready, the score.</summary>
    public void Room(J room, int me) { (_room, _me, _sent) = (room, me, false); Fill(); }

    public override void _EnterTree() => Omnigrave.Play.Online += Line;
    public override void _ExitTree() => Omnigrave.Play.Online -= Line;
    void Line(bool open) => Fill();
    public override void _Process(double delta) { if (-Over() is var right && OffsetRight != right) OffsetRight = right; }

    void Fill()
    {
        this.Clear();
        var lost = !Omnigrave.Play.OpenFor(_room["roomId"].Str);
        var ready = _sent || _room["seats"].FirstOrDefault(s => s["seat"].Int == _me)["ready"].Bool;
        var other = _room["seats"].FirstOrDefault(s => s["seat"].Int != _me);
        var wins = _room["wins"];
        var col = Ui.Col(10);
        if (!_room["chooser"].None && _room["chooser"].Int == _me)
            col.AddChild(Ui.Choice([(true, "Go First"), (false, "Go Second")], _first, f => _first = f, true).Do(c => { if (ready) { c.Modulate = Colors.White.A(.5f); foreach (var b in c.FindChildren("*", "Button", true, false).OfType<Button>()) b.Disabled = true; } }));
        if (lost) col.AddChild(Ui.Muted("Reconnecting"));
        else if (!other.None && (ready || other["ready"].Bool)) col.AddChild(Ui.Muted(ready ? "Waiting for " + other["name"].Str : "Opponent Ready"));
        col.AddChild(Ui.Row(8, Ui.Button("Surrender", () => Surrender?.Invoke()).Do(b => b.Disabled = lost).Grow(), (ready ? Ui.Button("Unready", Back) : Ui.Button("Ready", Send, primary: true)).Do(b => b.Disabled = lost).Grow()));
        var box = Ui.Panel($"Game {_room["game"].IntOr(1)} of {_room["bestOf"].IntOr(3)} · {wins[_me].Int}-{wins[1 - _me].Int}", Ui.Pad(col, 14, 14));
        box.CustomMinimumSize = new(Math.Min(340, App.Clear.Size.X - 24), 0);
        box.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        AddChild(box);
    }

    async void Send()
    {
        if (_sent) return;
        _sent = true;
        Fill();
        try { await Go(!_room["chooser"].None && _room["chooser"].Int == _me ? _first : null); }
        catch (ApiError e) { App.Say(e.Message, true); if (IsInstanceValid(this)) { _sent = false; Fill(); } }
    }

    async void Back()
    {
        try { await Unready(); } catch (ApiError e) { App.Say(e.Message, true); }
    }
}
