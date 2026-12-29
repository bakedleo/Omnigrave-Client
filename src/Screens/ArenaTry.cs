using Godot;
using Omnigrave.Arenas;
using Omnigrave.Tables;

namespace Omnigrave.Screens;

/// <summary>Only for work on the arenas: /arena/ID/home, seat, over, room or a turn of the head such as room.8, and then mini; -- --quality=0 to 3.</summary>
public partial class ArenaTry : Screen
{
    public override Behind Stage => Behind.None;
    public override bool Bar => false;
    ArenaView? _view;
    readonly Seat _seat = new();

    public override async void Build()
    {
        var id = Parts.ElementAtOrDefault(0) ?? Settings.Arena;
        var from = Parts.ElementAtOrDefault(1) ?? "home";
        var mini = Parts.Contains("mini");
        var q = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--quality=")) is { } said ? int.Parse(said[10..]) : Settings.Quality;
        var t = Godot.Time.GetTicksMsec();
        var v = await ArenaView.Open(id, mini, q);
        if (!IsInstanceValid(this)) { v.QueueFree(); return; }
        AddChild(_view = v);
        GD.Print($"{id} in {Godot.Time.GetTicksMsec() - t} ms");
        AddChild(_seat);
        _seat.FarSight = v.Data.Info["far"].FOr(120);
        _seat.WholeRoom = !v.Data.Mini;
        if (from == "seat") _seat.Tilt = 1;
        if (from == "over") _seat.Tilt = 0;
        if (from.StartsWith("room"))
        {
            _seat.Room = 1; _seat.Tilt = 1;
            _seat.Yaw = from.Length > 4 ? float.Parse(from[4..], System.Globalization.CultureInfo.InvariantCulture) : 0;
            var look = v.Data.Info["view"];
            if (look["eye"] is { None: false } e) _seat.RoomEye = new(e[0].F, e[1].F, e[2].F);
            _seat.Gaze = look["gaze"].FOr(-.13f);
        }
        _seat.MakeCurrent();
        for (var i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GD.Print(RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame), " draws, ", RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 3, " triangles, ",
            (RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed) + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed)) >> 20, " MB");
    }

    public override void _Process(double delta) { if (_view is not null) _seat.Look(Size.X / Size.Y); }
}
