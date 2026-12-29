using Godot;

namespace Omnigrave;

/// <summary>Speed and memory in a corner. Settings.Meter or F3 shows it.</summary>
public partial class Meter : PanelContainer
{
    Label _text = null!;
    double _since, _worst;
    int _frames;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Bg0.A(.8f), Look.Line2, 8, 5));
        AddChild(_text = Ui.Text("", Look.Text, 11, 600));
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
    }

    public override void _Process(double delta)
    {
        Visible = Settings.Meter;
        _frames++; _since += delta; _worst = Math.Max(_worst, delta);
        if (_since < .5) return;
        if (Visible)
        {
            static long Mb(ulong b) => (long)(b >> 20);
            var s = RenderingServer.Singleton;
            var used = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed) + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed);
            var held = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed);
            var draws = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
            var size = DisplayServer.WindowGetSize();
            _text.Text = $"{_frames / _since:0} fps  ·  slowest {_worst * 1000:0} ms\nMemory {Device.Memory() >> 20} MB\nGraphics {Mb(used)} MB used, {Mb(held)} MB held\n{draws} draws  ·  {size.X} × {size.Y}";
            Position = new((App.It.Size.X - Size.X) / 2, 60 + App.Safe.T);
        }
        _frames = 0; _since = _worst = 0;
    }
}
