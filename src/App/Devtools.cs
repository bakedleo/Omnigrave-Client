using Godot;

namespace Omnigrave;

/// <summary>
/// For trying the app without a hand on it: `-- --go=/ygo/decks --shot=out.png --wait=3` opens a path, waits, saves a picture and quits.
/// `--script=file` plays lines: go PATH, wait SECONDS, watch SECONDS (drawn), stat, tap X Y, hover X Y, drag X Y X2 Y2 [HELD], swipe X Y X2 Y2 [HELD], key NAME, type TEXT (or @FILE), shot FILE, size W H, say, quit.
/// </summary>
static class Devtools
{
    /// <summary>A run that plays a script or takes a picture.</summary>
    public static readonly bool On = OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--script=") || a.StartsWith("--shot="));
    /// <summary>The same on the machine that pictures are made on: it has no graphics card, but they should show what a player sees.</summary>
    public static bool Pictures => On && OS.GetName() == "Linux";

    static CanvasLayer? _keys;
    /// <summary>A grey keyboard, and with --safe the notch and the home bar, over everything.</summary>
    static void Keys(float high)
    {
        App.KeyboardTry = high;
        _keys?.QueueFree();
        App.It.AddChild(_keys = new() { Layer = 120 });
        var on = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Size = App.It.Size };
        _keys.AddChild(on);
        on.Draw += () =>
        {
            var (l, t, _, b) = App.Safe;
            if (high > 0) on.DrawRect(new(0, on.Size.Y - high, on.Size.X, high), new(.45f, .47f, .5f, .92f));
            if (l > 0) on.DrawRect(new(12, on.Size.Y / 2 - 62, 36, 124), Colors.Black); else if (t > 30) on.DrawRect(new(on.Size.X / 2 - 62, 12, 124, 36), Colors.Black);
            if (b > 0) on.DrawRect(new(on.Size.X / 2 - 70, on.Size.Y - 13, 140, 5), Colors.Red);
        };
    }

    static bool _gaps;
    static async Task Gaps(App app, float seconds, float least)
    {
        _gaps = true; RenderingServer.RenderLoopEnabled = true; app.GetViewport().Disable3D = false;
        ulong began = Time.GetTicksUsec(), last = began, sum = 0; int late = 0, all = 0;
        // Drawing programs made: for the menus, with a mesh, with its surface, while drawing, and the finer ones afterwards.
        static ulong[] Made() => [.. new[] { RenderingServer.RenderingInfo.PipelineCompilationsCanvas, RenderingServer.RenderingInfo.PipelineCompilationsMesh, RenderingServer.RenderingInfo.PipelineCompilationsSurface, RenderingServer.RenderingInfo.PipelineCompilationsDraw, RenderingServer.RenderingInfo.PipelineCompilationsSpecialization }.Select(k => RenderingServer.GetRenderingInfo(k))];
        var had = Made();
        while (Time.GetTicksUsec() - began < seconds * 1e6)
        {
            await app.ToSignal(app.GetTree(), SceneTree.SignalName.ProcessFrame);
            var now = Time.GetTicksUsec(); all++;
            if (now - last > least * 1000) { late++; sum += now - last; GD.Print($"gap {(now - last) / 1000} ms at {(last - began) / 1e6:0.00} s, {Route.Path.Split('/').ElementAtOrDefault(2)}{(Screens.CoinFlip.Open ? Screens.CoinFlip.Turning ? ", COIN TURNS" : ", coin" : "")}, made {string.Join(' ', Made().Zip(had, (a, b) => a - b))}, stopped {GC.GetTotalPauseDuration().TotalMilliseconds:0}"); }
            had = Made();
            last = now;
        }
        GD.Print($"gaps: {late} of {all} frames, {sum / 1000} ms");
        _gaps = false;
    }

    static string Words(Control c) => (c is Label l ? l.Text : c is Button t ? t.Text : "").Replace('\n', ' ');

    /// <summary>What can be read or tapped and reaches beyond this room.</summary>
    static List<(Control What, Rect2 Part)> Beyond(App app, Rect2 room)
    {
        var all = new List<(Control, Rect2)>();
        foreach (var c in app.FindChildren("*", "", true, false).OfType<Control>())
        {
            if (!c.IsVisibleInTree() || !(c is BaseButton or LineEdit or TextEdit || c is Label { Text.Length: > 0 })) continue;
            var part = c.GetGlobalRect();
            for (var p = c.GetParent(); p is not null; p = p.GetParent()) if (p is Control { ClipContents: true } or ScrollContainer) part = part.Intersection(((Control)p).GetGlobalRect());
            if (part.Area >= 4 && !room.Encloses(part) && !c.GetPath().ToString().Contains("Keys")) all.Add((c, part));
        }
        return all;
    }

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
        var still = lines.Count > 0 && Arg("film") is null;
        async Task Wait(double s)
        {
            if (still && !_gaps) { RenderingServer.RenderLoopEnabled = false; app.GetViewport().Disable3D = true; }
            await app.ToSignal(app.GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
        }
        async Task Draw(int frames)
        {
            RenderingServer.RenderLoopEnabled = true; app.GetViewport().Disable3D = false;
            for (var i = 0; i < frames; i++) await app.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        for (var row = 0; row < lines.Count; row++)
        {
            var line = lines[row];
            var w = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 0 || w[0].StartsWith('#')) continue;
            float N(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture);
            switch (w[0])
            {
                case "go": Route.Go(w[1]); break;
                case "more": // more FILE: waits until the file is there, plays its lines, and waits for the next one: a duel by hand
                    while (!File.Exists(w[1])) await Wait(.1);
                    lines.InsertRange(row + 1, [.. File.ReadAllLines(w[1]), line]);
                    File.Delete(w[1]);
                    break;
                case "wait": await Wait(N(1)); break;
                case "size": DisplayServer.WindowSetMinSize(default); app.GetTree().Root.MinSize = default; app.GetTree().Root.Mode = Window.ModeEnum.Windowed; app.GetTree().Root.Size = new((int)N(1), (int)N(2)); await Wait(.5); break;
                case "type": foreach (var c in line[5..].StartsWith("@") ? File.ReadAllText(line[6..]).Trim() : line[5..]) Input.ParseInputEvent(c == '\n' ? new InputEventKey { Pressed = true, Keycode = Key.Enter } : new InputEventKey { Pressed = true, Unicode = c }); break;
                case "key": /* also ctrl+z */ if (w[1].StartsWith("ctrl+")) { foreach (var down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { Pressed = down, CtrlPressed = true, Keycode = OS.FindKeycodeFromString(w[1][5..]) }); break; } Input.ParseInputEvent(new InputEventKey { Pressed = true, Keycode = OS.FindKeycodeFromString(w[1]) }); Input.ParseInputEvent(new InputEventKey { Pressed = false, Keycode = OS.FindKeycodeFromString(w[1]) }); break;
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
                case "turn": // the same with the right button
                    Vector2 a = new Vector2(N(1), N(2)) * App.Scale, z = new Vector2(N(3), N(4)) * App.Scale;
                    var right = w[0] == "turn";
                    void Mouse(Vector2 at, bool down) { Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = right ? MouseButton.Right : MouseButton.Left, Pressed = down, ButtonMask = !down ? 0 : right ? MouseButtonMask.Right : MouseButtonMask.Left }); }
                    Input.WarpMouse(a);
                    Mouse(a, true);
                    await Wait(w.Length > 5 ? N(5) : .05);
                    for (var i = 1; i <= 12; i++) { var p = a.Lerp(z, i / 12f); Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p, Relative = (z - a) / 12, ButtonMask = right ? MouseButtonMask.Right : MouseButtonMask.Left }); await Wait(.03); }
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
                case "hold": // hold X Y FILE: a press that stays, pictured before it ends
                    var on = new Vector2(N(1), N(2)) * App.Scale;
                    foreach (var held in new[] { true, false })
                    {
                        Input.ParseInputEvent(new InputEventMouseButton { Position = on, GlobalPosition = on, ButtonIndex = MouseButton.Left, Pressed = held, ButtonMask = held ? MouseButtonMask.Left : 0 });
                        await Wait(1);
                        if (!held) break;
                        await Draw(4);
                        app.GetViewport().GetTexture().GetImage().SavePng(w[3]);
                        GD.Print("shot ", w[3]);
                    }
                    break;
                case "press": // the first visible button with this text; waits for it up to 12 seconds. "A|B" takes either.
                case "try": // the same, once and without complaint
                    var texts = line[(w[0].Length + 1)..].Split('|');
                    BaseButton? Button() => app.FindChildren("*", "BaseButton", true, false).OfType<BaseButton>().LastOrDefault(x => x.IsVisibleInTree() && !x.Disabled && texts.Any(text => x is Button t && t.Text == text || x.TooltipText == text || x.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == text)));
                    var b = Button();
                    for (var i = 0; i < 48 && b is null && w[0] == "press"; i++) { await Wait(.25); b = Button(); }
                    if (b is null) { if (w[0] == "press") GD.PrintErr("no button ", string.Join(" or ", texts)); } else { if (b.ToggleMode) b.ButtonPressed = true; b.EmitSignal(BaseButton.SignalName.Pressed); }
                    await Wait(.1);
                    break;
                case "choose": // the first visible dropdown that offers this text takes it
                    var entry = line[7..];
                    if (app.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().Where(x => x.IsVisibleInTree()).Select(x => (Box: x, At: Enumerable.Range(0, x.ItemCount).FirstOrDefault(i => x.GetItemText(i) == entry, -1))).FirstOrDefault(x => x.At >= 0) is { Box: { } box, At: var chosen }) { box.Select(chosen); box.EmitSignal(OptionButton.SignalName.ItemSelected, chosen); }
                    else GD.PrintErr("no choice ", entry);
                    await Wait(.3);
                    break;
                case "shot":
                    await Draw(4);
                    app.GetViewport().GetTexture().GetImage().SavePng(w[1]);
                    GD.Print("shot ", w[1]);
                    break;
                case "auto": // auto SECONDS PREFIX EVERY: plays a duel by chance and takes a picture at every EVERY-th question, at each window and at the end
                    var until = Time.GetTicksMsec() + N(1) * 1000;
                    var pick = new Random(w.Length > 4 ? int.Parse(w[4]) : 7);
                    int asked = 0, taken = 0;
                    var windows = new HashSet<string>();
                    async Task Shot(string name) { await Draw(3); app.GetViewport().GetTexture().GetImage().SavePng($"{w[2]}{++taken:00}.png"); GD.Print("shot ", taken, " ", name); }
                    ulong quiet = Time.GetTicksMsec(); var (last_, same) = ("", 0); var ended = false;
                    while (Time.GetTicksMsec() < until && Route.Now is Duel.DuelScreen duel)
                    {
                        await Wait(.12);
                        if (duel.Prompt is not null || duel.Over is not null) quiet = Time.GetTicksMsec();
                        if (Time.GetTicksMsec() - quiet > (Arg("patience") is { } calm ? ulong.Parse(calm) * 1000 : 40000)) { GD.Print("hang: no question for long after ", asked, ": ", duel.Waits, ", frames ", Engine.GetProcessFrames()); await Shot("hang"); break; }
                        // Between two games of a match: on to the next one with the same deck, and a wait until the other side is there too.
                        if (duel.Over is { } half && half["more"].Bool)
                        {
                            BaseButton? Says(params string[] texts) => duel.FindChildren("*", "BaseButton", true, false).OfType<Button>().LastOrDefault(x => x.IsVisibleInTree() && !x.Disabled && (texts.Contains(x.Text) || x.Text.StartsWith("Ready for")));
                            GD.Print($"game over: winner {half["winner"].Int}, {half["reason"].Str}, {asked} questions so far");
                            await Wait(1.5); await Shot("over");
                            Says("Next Game")?.EmitSignal(BaseButton.SignalName.Pressed);
                            await Wait(1.5); await Shot("side");
                            if (Says("Ready") is { } set) set.EmitSignal(BaseButton.SignalName.Pressed); else GD.Print("no way on");
                            for (var i = 0; i < 600 && duel.Over is not null && GodotObject.IsInstanceValid(duel); i++) await Wait(.1);
                            quiet = Time.GetTicksMsec();
                            if (!GodotObject.IsInstanceValid(duel) || duel.Over is not null) { GD.Print("hang: the next game did not start"); await Shot("hang"); break; }
                            continue;
                        }
                        if (duel.Over is not null) { ended = true; await Wait(1.5); await Shot("over"); break; }
                        if (duel.Prompt is not { } p) continue;
                        await Wait(.25);
                        if (duel.Prompt != p) continue;
                        if (w.Length > 5 && w[5] == "drops" && duel.Table is { } mat2 && mat2.HandKeys.Any(k => mat2.Drops?.GetValueOrDefault(k) is { Count: > 0 })) break; // … SEED drops: as soon as a hand card can be dragged
                        asked++;
                        // The same question again and again is one the app can't answer, or shows wrongly.
                        var what = p.Kind + " " + string.Join(",", p.Options.Select(o => o.Kind + o.Label));
                        same = what == last_ ? same + 1 : 0; last_ = what;
                        if (same == 12) { GD.Print("stuck: ", what[..Math.Min(300, what.Length)]); await Shot("stuck"); }
                        if (w.Length > 5 && asked > 12 && p.Kind == w[5]) break; // auto … SEED KIND: stops at a later question of this kind
                        // Words or buttons that run out of the window.
                        if (Beyond(app, new Rect2(Vector2.Zero, App.It.Size).Grow(2)) is { Count: > 0 } out_ && windows.Add("cut " + p.Kind)) { foreach (var (c, part) in out_.Take(4)) GD.Print($"cut: {p.Kind} \"{Words(c)}\" {part.Position.X:0},{part.Position.Y:0} to {part.End.X:0},{part.End.Y:0}"); await Shot("cut"); }
                        if (windows.Add(p.Kind) || asked % (int)N(3) == 0) { await Shot(p.Kind); quiet = Time.GetTicksMsec(); } // a picture can take a minute without a graphics card
                        var can = p.Options.Where(o => o.Kind is not ("shuffle" or "surrender")).ToList();
                        if (can.Count == 0 || p.Many && p.Min == 0 && pick.Next(3) == 0) { duel.Send(); continue; }
                        if (can.Count > 1 && pick.Next(5) > 0) can.RemoveAll(o => o.Kind is "end" or "pass" or "cancel" or "main2" or "back" or "resolve" || o.Label.Contains(" Set", StringComparison.Ordinal));
                        if (can.Count == 0) can = p.Options;
                        // --prefer=fight,reap: these kinds of answers before all others.
                        if (Arg("prefer")?.Split(',') is { } first && can.Any(o => first.Contains(o.Kind))) can.RemoveAll(o => !first.Contains(o.Kind));
                        // --avoid=takeback,activate: these only now and then while there are others.
                        if (Arg("avoid")?.Split(',') is { } rare && pick.Next(12) > 0 && can.Any(o => !rare.Contains(o.Kind))) can.RemoveAll(o => rare.Contains(o.Kind));
                        if (!p.Many) duel.Choose(can[pick.Next(can.Count)]);
                        else { foreach (var o in can.OrderBy(_ => pick.Next()).Take(Math.Max(1, p.Min))) duel.Choose(o); await Wait(.1); duel.Send(); }
                    }
                    GD.Print($"auto: {asked} questions, {(ended ? "over" : "not over")}, kinds {string.Join(",", windows)}");
                    break;
                case "ready": // ready N [hold]: taps the Nth card of the table that can be used now; "hold" keeps the finger on it
                case "drop": // drop N [hold]: drags the Nth hand card that can go somewhere to its first place; "hold" keeps it there
                    if ((Route.Now as Duel.DuelScreen)?.Table is not { } felt) break;
                    var nth = w.Length > 1 ? (int)N(1) : 0;
                    Vector2 to2 = default;
                    var keys = w[0] == "ready" ? felt.ReadyKeys.ToList() : felt.HandKeys.Where(k => felt.Drops?.GetValueOrDefault(k) is { Count: > 0 }).ToList();
                    if (keys.Count == 0 || felt.Anchor(keys[Math.Min(nth, keys.Count - 1)]) is not { } from2) { GD.Print("no card for ", line); break; }
                    void Point(Vector2 at, bool? down) { at *= App.Scale; Input.ParseInputEvent(down is { } d ? new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = d, ButtonMask = d ? MouseButtonMask.Left : 0 } : new InputEventMouseMotion { Position = at, GlobalPosition = at, ButtonMask = MouseButtonMask.Left }); }
                    var start = from2.GetCenter();
                    Point(start, null); await Wait(.1); Point(start, true); await Wait(.08);
                    if (w[0] == "ready" && w.Length > 2) { await Wait(1); break; }
                    if (w[0] == "drop")
                    {
                        to2 = felt.WhereOnScreen(felt.Drops![keys[Math.Min(nth, keys.Count - 1)]][0]) ?? start;
                        for (var i = 1; i <= 8; i++) { Point(start.Lerp(to2, i / 8f), null); await Wait(.03); }
                        await Wait(.2);
                        if (w.Length > 2) break;
                    }
                    Point(w[0] == "drop" ? to2 : start, false); await Wait(.15);
                    break;
                case "card": // card KEY: taps the card or pile with this key; "me-" at its start stands for the own seat
                    if ((Route.Now as Duel.DuelScreen) is not { Table: { } mat } here) break;
                    if (mat.Anchor(line[5..].Replace("me-", here.Me + "-")) is not { } spot2) { GD.Print("no ", line); break; }
                    foreach (var down in new bool?[] { null, true, false }) { var p2 = spot2.GetCenter() * App.Scale; Input.ParseInputEvent(down is { } d2 ? new InputEventMouseButton { Position = p2, GlobalPosition = p2, ButtonIndex = MouseButton.Left, Pressed = d2, ButtonMask = d2 ? MouseButtonMask.Left : 0 } : new InputEventMouseMotion { Position = p2, GlobalPosition = p2 }); await Wait(.08); }
                    break;
                case "arena": // arena ID QUALITY [mini]: another arena or quality, as in the settings
                    (Settings.Arena, Settings.Quality, Settings.Mini) = (w[1], (int)N(2), w.Length > 3);
                    Settings.Save();
                    await Wait(6);
                    break;
                case "frames": // frames COUNT PREFIX: a picture of each of the first frames that are drawn
                    for (var i = 1; i <= N(1); i++) { await Draw(1); app.GetViewport().GetTexture().GetImage().SavePng($"{w[2]}{i:00}.png"); }
                    break;
                case "keep": // keep KEY SECONDS [FILE]: a key that stays down, pictured before it comes up; alt+left too
                    var alt = w[1].StartsWith("alt+"); var stays = OS.FindKeycodeFromString(alt ? w[1][4..] : w[1]);
                    Input.ParseInputEvent(new InputEventKey { Keycode = stays, PhysicalKeycode = stays, AltPressed = alt, Pressed = true });
                    await Wait(N(2));
                    if (w.Length > 3) { await Draw(2); app.GetViewport().GetTexture().GetImage().SavePng(w[3]); }
                    Input.ParseInputEvent(new InputEventKey { Keycode = stays, PhysicalKeycode = stays, AltPressed = alt });
                    break;
                case "wheel": // wheel X Y STEPS: up, or down with a minus
                    for (var i = 0; i < Math.Abs(N(3)); i++) foreach (var down in new[] { true, false }) Input.ParseInputEvent(new InputEventMouseButton { Position = new Vector2(N(1), N(2)) * App.Scale, GlobalPosition = new Vector2(N(1), N(2)) * App.Scale, ButtonIndex = N(3) > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, Pressed = down });
                    await Wait(.2);
                    break;
                case "tell": App.Say(line[5..], line.EndsWith("!")); break; // tell TEXT: a message, a bad one with ! at its end
                case "say": GD.Print(line[4..].Replace("PATH", Route.Path)); break;
                case "keyboard": Keys(N(1)); await Wait(.6); break; // keyboard POINTS: as if one came up; 0 takes it away
                case "fields": // fields POINTS NAME: writes in every text field that shows, one after another, with a keyboard this high, and tells which it covers
                    var lots = app.FindChildren("*", "", true, false).OfType<Control>().Where(c => c is LineEdit { Editable: true } or TextEdit { Editable: true } && c.IsVisibleInTree()).ToList();
                    Keys(N(1));
                    foreach (var c in lots)
                    {
                        if (!GodotObject.IsInstanceValid(c) || !c.IsVisibleInTree()) continue;
                        c.GrabFocus();
                        await Wait(.7);
                        if (!GodotObject.IsInstanceValid(c)) { GD.Print("fields ", line[7..], ": a field went away when it was used"); continue; }
                        var spot = c.GetGlobalRect();
                        var shows = spot.Position.Y >= App.Safe.T - 1 && Math.Min(spot.End.Y, spot.Position.Y + 40) <= app.Size.Y - N(1) + 1;
                        var kind = c is LineEdit le ? le.VirtualKeyboardType.ToString() : ((TextEdit)c).VirtualKeyboardEnabled ? "Multiline" : "none";
                        GD.Print($"fields {(w.Length > 2 ? w[2] : "")} {(c is LineEdit p ? p.PlaceholderText : "area")}: {spot.Position.Y:0} to {spot.End.Y:0} of {app.Size.Y - N(1):0}, up {App.Lift:0}, {kind}{(c.HasFocus() ? "" : ", NOT IN USE")}{(shows ? "" : ", COVERED")}");
                    }
                    break;
                case "clear": // clear NAME: what can be read or tapped but lies under the notch, the island, the home bar or outside the window
                    var room = App.Clear.Grow(1);
                    if (App.Phone && !App.Upright) room.Size += new Vector2(0, 8);
                    var under = Beyond(app, room);
                    foreach (var (c, part) in under.Take(12)) GD.Print($"clear {w[1]}: {c.GetClass()} \"{Words(c)}{(c.TooltipText)}\" {part.Position.X:0},{part.Position.Y:0} to {part.End.X:0},{part.End.Y:0} in {c.GetParent()?.GetParent()?.GetType().Name}");
                    GD.Print($"clear {w[1]}: {under.Count} under an edge");
                    break;
                case "away": // away SECONDS: as if another app was in front so long
                    var framesBefore = Engine.GetFramesDrawn();
                    app.GetTree().Root.PropagateNotification((int)Node.NotificationApplicationPaused);
                    await app.ToSignal(app.GetTree().CreateTimer(N(1)), SceneTreeTimer.SignalName.Timeout);
                    var (frames, was) = (Engine.GetFramesDrawn() - framesBefore, Time.GetTicksMsec());
                    app.GetTree().Root.PropagateNotification((int)Node.NotificationApplicationResumed);
                    await Wait(.05);
                    while (!Play.Open && Time.GetTicksMsec() - was < 10_000) await Wait(.02);
                    GD.Print($"away {w[1]}: {frames} pictures drawn meanwhile, {(Play.Open ? "connected" : "NOT connected")} after {Time.GetTicksMsec() - was} ms");
                    break;
                case "watch": await Draw(1); await app.ToSignal(app.GetTree().CreateTimer(N(1)), SceneTreeTimer.SignalName.Timeout); break;
                case "board": // board save FILE: the duel's newest view; board FILE: that view on the table, perhaps changed meanwhile
                    if (Route.Now is not Duel.DuelScreen table) break;
                    if (w[1] == "save") File.WriteAllText(w[2], table.View.Raw); else table.Try(J.Parse(File.ReadAllBytes(w[1])));
                    break;
                case "duel": // duel WORD: what the duel shows now, to compare two players, or the same one before and after a break
                    GD.Print($"duel {(w.Length > 1 ? w[1] : "")}: {Route.Path} {(Route.Now is Duel.DuelScreen desk ? $"{desk.Waits} | offline {desk.Offline} watching {desk.Watching} over {desk.Over is not null} asks {desk.Prompt?.Kind ?? "nothing"} turn {desk.TurnSeat} | {desk.Table?.Told() ?? "no table"}" : Route.Now?.GetType().Name)}");
                    break;
                case "stat": // memory: of the app, of the engine, of .NET (taken from the system / in use), of textures and of all else for drawing
                    if (DisplayServer.GetName() != "headless") { var flat = app.GetViewport().Disable3D; await Draw(1); app.GetViewport().Disable3D = flat; await Draw(1); }
                    static long Mb(double b) => (long)(b / (1 << 20));
                    static double Of(RenderingServer.RenderingInfo k) => RenderingServer.GetRenderingInfo(k);
                    var pauses = $"made {Mb(GC.GetTotalAllocatedBytes())}, {GC.CollectionCount(0)} rounds, {GC.CollectionCount(2)} full, {GC.GetTotalPauseDuration().TotalMilliseconds:0} ms stopped, last {GC.GetGCMemoryInfo().PauseDurations[0].TotalMilliseconds:0.0}"; var whole = Device.Memory(); var net = GC.GetGCMemoryInfo().TotalCommittedBytes;
                    GD.Print($"stat {string.Join(' ', w.Skip(1))}: {Mb(whole)} MB, engine {Mb(OS.GetStaticMemoryUsage())}, .NET {Mb(net)} / {Mb(GC.GetTotalMemory(true))} ({pauses}), textures {Mb(Of(RenderingServer.RenderingInfo.TextureMemUsed))}, buffers {Mb(Of(RenderingServer.RenderingInfo.BufferMemUsed))}, held {Mb(Of(RenderingServer.RenderingInfo.VideoMemUsed))}, nodes {(int)Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)}, orphans {(int)Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount)}, objects {(int)Performance.GetMonitor(Performance.Monitor.ObjectCount)}");
                    break;
                case "set": if (!Settings.Put(w[1], w[2])) GD.PrintErr($"no setting {w[1]}"); else if (w[1] is "theme" or "textSize") app.Rebuild(); else if (w[1] == "tilt") foreach (var t in app.FindChildren("*", "", true, false).OfType<Tables.TableView>()) t.Tilt = N(2); break; // set quality 0
                case "fps": // fps SECONDS: draws and tells the speed and the memory
                    await Draw(1);
                    Engine.MaxFps = 0;
                    ulong began = Time.GetTicksUsec(), last = began, slowest = 0; var drawn = 0;
                    var took = GC.GetTotalAllocatedBytes(); var cleared = GC.CollectionCount(0); var stood = GC.GetTotalPauseDuration();
                    while (Time.GetTicksUsec() - began < N(1) * 1e6) { await app.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); drawn++; var now = Time.GetTicksUsec(); slowest = Math.Max(slowest, now - last); last = now; }
                    GD.Print($"fps {drawn * 1e6 / (last - began):0.0}, slowest {slowest / 1000} ms, memory {Device.Memory() >> 20} MB, quality {Settings.Quality}, arena {Settings.Arena}, {DisplayServer.WindowGetSize()}, made {(GC.GetTotalAllocatedBytes() - took) / 1024.0 / drawn:0.0} KB a frame, {GC.CollectionCount(0) - cleared} rounds, {(GC.GetTotalPauseDuration() - stood).TotalMilliseconds:0} ms stopped");
                    break;
                case "looks": // looks DIR: every shader any arena or table asks for, saved for an export
                    foreach (var (id, _) in Arenas.ArenaData.All)
                        foreach (var mini in new[] { false, true })
                            for (var q = 0; q < 4 && (!mini || Arenas.ArenaData.HasMini(id)); q++) (await Arenas.ArenaView.Open(id, mini, q)).Free();
                    foreach (var t in Arenas.Backstage.Table())
                    {
                        // An export looks for words in scenes.
                        if (t is Label3D) { using var scene = new PackedScene(); scene.Pack(t); DirAccess.MakeDirRecursiveAbsolute(w[1]); ResourceSaver.Save(scene, w[1] + "/words.tscn"); }
                        t.Free();
                    }
                    Shaders.Save(w[1]);
                    break;
                case "dips": // dips: from now on, how deep a flying card goes into the table or a card on it; told when said again
                    foreach (var t in app.FindChildren("*", "", true, false).OfType<Tables.TableView>()) { if (t.Deepest is { } d) GD.Print($"dips {t.Measured} steps, deepest {d.Depth:0.000}: {d.What}"); t.Deepest = (-9, "nothing"); t.Measured = 0; }
                    break;
                case "coin": // coin WINNER SECONDS: the coin flip, stopped after so much of its flight
                    Screens.CoinFlip.Try((int)N(1), N(2)); break;
                case "gaps": // gaps SECONDS MS: tells of every frame that took longer, while the next lines play
                    _ = Gaps(app, N(1), N(2)); break;
                case "kids": // kids: what stands in the app now, to see what an earlier screen left
                    foreach (var t in new Node[] { app, app.GetTree().Root }) GD.Print($"kids {t.Name}: {string.Join(" ", t.GetChildren().Select(k => $"{k.GetType().Name}{(k is CanvasItem { Visible: false } ? "(hidden)" : "")}:{k.FindChildren("*", "", true, false).Count}"))}");
                    break;
                case "aims": foreach (var t in app.FindChildren("*", "", true, false).OfType<Tables.TableView>()) GD.Print("aims ", t.Aims()); break; // does the pointer mean the place it shows on
                case "mem": // what the app itself holds: the engine's memory, C#'s memory, pictures and buffers
                    GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                    GD.Print($"mem {line[3..]}: engine {OS.GetStaticMemoryUsage() >> 20} MB, C# {GC.GetTotalMemory(true) >> 20} MB, pictures {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed) >> 20} MB, buffers {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed) >> 20} MB, nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)}, orphans {Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount)}");
                    break;
                case "under": // under: what takes the pointer, on a grid over the whole window. Only full stretches of one control are told.
                    var seen = new Dictionary<Control, (Vector2 A, Vector2 B)>();
                    for (var gy = 6f; gy < app.Size.Y; gy += 24) for (var gx = 6f; gx < app.Size.X; gx += 24)
                    {
                        Vector2 g = new(gx, gy);
                        app.GetViewport().PushInput(new InputEventMouseMotion { Position = g * App.Scale, GlobalPosition = g * App.Scale });
                        if (app.GetViewport().GuiGetHoveredControl() is { } c) seen[c] = seen.TryGetValue(c, out var r) ? (r.A.Min(g), r.B.Max(g)) : (g, g);
                    }
                    foreach (var (c, r) in seen) if (c is not BaseButton && (r.B - r.A) is { X: > 60, Y: > 30 }) GD.Print($"under {r.A} to {r.B}: {c.GetType().Name} {c.GetPath().ToString()[^Math.Min(90, c.GetPath().ToString().Length)..]}");
                    break;
                case "quit": app.GetTree().Quit(); return;
            }
        }
    }
}
