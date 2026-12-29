using Godot;

namespace Omnigrave;

/// <summary>
/// For trying the app without a hand on it: `-- --go=/ygo/decks --shot=out.png --wait=3` opens a path, waits, saves a picture and quits.
/// `--script=file` plays lines: go PATH, wait SECONDS, tap X Y, hover X Y, drag X Y X2 Y2 [HELD], swipe X Y X2 Y2 [HELD], key NAME, type TEXT (or @FILE), shot FILE, size W H, say, quit.
/// </summary>
static class Devtools
{
    public static async void Start(App app)
    {
        var args = OS.GetCmdlineUserArgs();
        string? Arg(string name) => args.FirstOrDefault(a => a.StartsWith($"--{name}="))?[(name.Length + 3)..];
        if (Arg("token") is { } file) Api.Keep(J.File(file)["token"].Str);
        List<string> lines = [];
        if (Arg("go") is { } to) { Route.Start = to; }
        if (Arg("script") is { } script) lines.AddRange(File.ReadAllLines(script));
        if (Arg("shot") is { } shot) lines.AddRange([$"wait {Arg("wait") ?? "3"}", "shot " + shot, "quit"]);
        // Nothing is drawn while a script waits, only what a picture needs: drawing is slow without a graphics card.
        var still = lines.Count > 0;
        async Task Wait(double s)
        {
            if (still) RenderingServer.RenderLoopEnabled = false;
            await app.ToSignal(app.GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
        }
        async Task Draw(int frames)
        {
            RenderingServer.RenderLoopEnabled = true;
            for (var i = 0; i < frames; i++) await app.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        foreach (var line in lines)
        {
            var w = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 0 || w[0].StartsWith('#')) continue;
            float N(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture);
            switch (w[0])
            {
                case "go": Route.Go(w[1]); break;
                case "wait": await Wait(N(1)); break;
                case "size": DisplayServer.WindowSetSize(new((int)N(1), (int)N(2))); await Wait(.3); break;
                case "type": foreach (var c in line[5..].StartsWith("@") ? File.ReadAllText(line[6..]).Trim() : line[5..]) Input.ParseInputEvent(new InputEventKey { Pressed = true, Unicode = c }); break;
                case "key": Input.ParseInputEvent(new InputEventKey { Pressed = true, Keycode = OS.FindKeycodeFromString(w[1]) }); Input.ParseInputEvent(new InputEventKey { Pressed = false, Keycode = OS.FindKeycodeFromString(w[1]) }); break;
                case "tap":
                    var at = new Vector2(N(1), N(2)) * App.Scale;
                    Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
                    await Wait(.05);
                    Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left });
                    await Wait(.08);
                    Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = false });
                    await Wait(.1);
                    break;
                case "double":
                    var twice = new Vector2(N(1), N(2)) * App.Scale;
                    for (var i = 0; i < 4; i++) { Input.ParseInputEvent(new InputEventMouseButton { Position = twice, GlobalPosition = twice, ButtonIndex = MouseButton.Left, Pressed = i % 2 == 0, DoubleClick = i == 2, ButtonMask = i % 2 == 0 ? MouseButtonMask.Left : 0 }); await Wait(.05); }
                    break;
                case "hover":
                    var over = new Vector2(N(1), N(2)) * App.Scale;
                    Input.ParseInputEvent(new InputEventMouseMotion { Position = over, GlobalPosition = over });
                    await Wait(.3);
                    break;
                case "drag": // drag X Y X2 Y2 [seconds held first]
                    Vector2 a = new Vector2(N(1), N(2)) * App.Scale, z = new Vector2(N(3), N(4)) * App.Scale;
                    void Mouse(Vector2 at, bool down) { Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = down, ButtonMask = down ? MouseButtonMask.Left : 0 }); }
                    Input.WarpMouse(a);
                    Mouse(a, true);
                    await Wait(w.Length > 5 ? N(5) : .05);
                    for (var i = 1; i <= 12; i++) { var p = a.Lerp(z, i / 12f); Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p, Relative = (z - a) / 12, ButtonMask = MouseButtonMask.Left }); await Wait(.03); }
                    Mouse(z, false);
                    await Wait(.2);
                    break;
                case "swipe": // the same with a finger
                    Vector2 f = new Vector2(N(1), N(2)) * App.Scale, t2 = new Vector2(N(3), N(4)) * App.Scale;
                    Input.ParseInputEvent(new InputEventScreenTouch { Position = f, Pressed = true });
                    await Wait(w.Length > 5 ? N(5) : .03);
                    for (var i = 1; i <= 12; i++) { Input.ParseInputEvent(new InputEventScreenDrag { Position = f.Lerp(t2, i / 12f), Relative = (t2 - f) / 12, Velocity = (t2 - f) * 2 }); await Wait(.03); }
                    Input.ParseInputEvent(new InputEventScreenTouch { Position = t2, Pressed = false });
                    await Wait(.6);
                    break;
                case "press": // the first visible button with this text
                    var text = line[6..];
                    var b = app.FindChildren("*", "BaseButton", true, false).OfType<BaseButton>().LastOrDefault(x => x.IsVisibleInTree() && !x.Disabled && (x is Button t && t.Text == text || x.TooltipText == text || x.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == text)));
                    if (b is null) GD.PrintErr("no button ", text); else { if (b.ToggleMode) b.ButtonPressed = true; b.EmitSignal(BaseButton.SignalName.Pressed); }
                    await Wait(.1);
                    break;
                case "shot":
                    await Draw(4);
                    app.GetViewport().GetTexture().GetImage().SavePng(w[1]);
                    GD.Print("shot ", w[1]);
                    break;
                case "say": GD.Print(line[4..]); break;
                case "quit": app.GetTree().Quit(); return;
            }
        }
    }
}
