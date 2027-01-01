using Godot;

namespace Omnigrave;

/// <summary>The root of the app: starts the parts, keeps the screen, shows messages and dialogs.</summary>
public partial class App : Control
{
    public static App It { get; private set; } = null!;
    public static readonly string Version = ProjectSettings.GetSetting("application/config/version").AsString();
    /// <summary>Screen points to pixels, as CSS counts them.</summary>
    public new static float Scale { get; private set; } = 1;
    /// <summary>A phone or tablet: larger targets, no hover.</summary>
    public static readonly bool Touch = OS.HasFeature("mobile") || OS.GetCmdlineUserArgs().Contains("--touch");
    /// <summary>Narrow screens put the tabs at the bottom and one column in the middle.</summary>
    public static bool Phone => It.Size.X < 600 || It.Size.Y < 500;
    public static bool Upright => It.Size.X < 600;

    public Shell Shell { get; private set; } = null!;
    Control _over = null!;
    VBoxContainer _said = null!;
    (bool, bool, bool) _phone;

    public bool IsRunning() => true;

    public override void _EnterTree() => It = this;

    /// <summary>Godot can wait forever inside its own shutdown, which would leave a closed app running. All that is kept has been written by now.</summary>
    public override void _ExitTree()
    {
        Screens.AccountCrash.Stop();
        new System.Threading.Thread(() => { System.Threading.Thread.Sleep(3000); System.Diagnostics.Process.GetCurrentProcess().Kill(); }) { IsBackground = true }.Start();
    }

    public override async void _Ready()
    {
        Settings.Load();
        Screens.AccountStart.Run();
        FitScreen();
        Look.Use(Settings.Theme);
        Theme = Look.Sheet;
        Window(true);
        AddChild(Shell = new Shell());
        AddChild(_over = new Control { MouseFilter = MouseFilterEnum.Ignore }.Fill());
        AddChild(_said = Ui.Col().Do(c => { c.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); c.MouseFilter = MouseFilterEnum.Ignore; }));
        Sound.Start();
        AddChild(new Meter());
        GetViewport().SizeChanged += Fit;
        Session.Changed += SignedIn;
        Api.Recall();
        LocalDuels.Start();
        Outage.Changed += Shell.Refresh;
        Play.Online += _ => { if (Play.From == Play.Server && LocalDuels.Can) Shell.Refresh(); };
        Devtools.Start(this);
        await Enter();
    }

    /// <summary>Asks the server who we are, then shows the first screen.</summary>
    public async Task Enter()
    {
        Route.Show(new Screens.Waiting());
        try { await Session.Refresh(); }
        catch (ApiError e) { Route.Show(new Screens.NoServer(e.Message)); return; }
        Route.Go(Session.In ? Route.Start : "/sign-in");
    }

    bool _wasIn;
    void SignedIn()
    {
        if (Session.In == _wasIn) { Shell.Refresh(); return; }
        _wasIn = Session.In;
        if (Session.In) { Play.Start(); Screens.DeckSources.Start(); Live.Start(); } else { Play.Stop(); if (Route.Path != "/sign-in" && Route.Path != "") Route.Go("/sign-in"); }
        Shell.Refresh();
    }

    public override void _Process(double delta) { Play.Pump(); LocalDuels.Pump(delta); Outage.Pump(delta); Screens.LobbyTwin.Pump(delta); Device(delta); }

    // ---- window ----
    void FitScreen()
    {
        var auto = DisplayServer.ScreenGetScale();
        if (!OS.HasFeature("mobile") && !OS.HasFeature("macos")) auto = Math.Max(1, DisplayServer.ScreenGetDpi() / 96f);
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--scale=")) is { } said) auto = float.Parse(said[8..], System.Globalization.CultureInfo.InvariantCulture);
        Scale = auto;
        GetTree().Root.ContentScaleFactor = auto;
    }

    static void Window(bool first)
    {
        if (OS.HasFeature("mobile")) return;
        DisplayServer.WindowSetMinSize(new Vector2I((int)(900 * Scale), (int)(600 * Scale)));
    }

    void Fit() { Shell.Fit(); if ((Phone, Upright, Touch && Size.X > Size.Y) is var now && now != _phone) { _phone = now; Rebuild(); } }

    /// <summary>Builds the whole surface again: another theme, or the phone was turned.</summary>
    public void Rebuild()
    {
        Look.Use(Settings.Theme);
        Theme = Look.Sheet;
        Shell.Build();
        Route.Again();
    }

    // ---- messages and dialogs ----
    /// <summary>A short message at the foot of the screen.</summary>
    public static void Say(string text, bool bad = false)
    {
        // The same words twice stay one message.
        foreach (var o in It._said.GetChildren().OfType<PanelContainer>()) if (o.GetMeta("said").AsString() == text) o.QueueFree();
        var p = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Stop };
        p.SetMeta("said", text);
        var box = LookTheme.Flat(Look.Pn, Look.Edge, 14, 7);
        box.BorderColor = bad ? Look.Red : Look.Green;
        p.AddThemeStyleboxOverride("panel", box);
        var words = Ui.Text(text, bad ? Look.Red2 : Look.Text, 13, 600);
        if (words.GetCombinedMinimumSize().X > It.Size.X - 90) { words.AutowrapMode = TextServer.AutowrapMode.WordSmart; words.CustomMinimumSize = new(It.Size.X - 90, 0); }
        words.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        p.AddChild(Ui.Row(10, words, Ui.IconButton("x", "Close", p.QueueFree, Step.Small, "Ghost")));
        It._said.AddChild(p);
        It._said.OffsetTop = Safe.T + Shell.Bar + 8 + Lift;
        var t = p.CreateTween();
        t.TweenProperty(p, "modulate:a", 1f, .15).From(0f);
        t.TweenInterval(bad ? 10 : 4);
        t.TweenProperty(p, "modulate:a", 0f, .3);
        t.TweenCallback(Callable.From(p.QueueFree));
    }

    /// <summary>Runs work that may fail on the server and says so when it does.</summary>
    public static async void Try(Func<Task> work)
    {
        try { await work(); }
        catch (ApiError e) { Say(e.Message, true); }
    }

    /// <summary>A dialog over the screen. Pressing beside it or Escape closes it. Returns what closes it.</summary>
    public static Action Dialog(string? title, Control body, float width = 420, Action? closed = null)
    {
        var scrim = new ColorRect { Color = new(.02f, .027f, .04f, .72f), MouseFilter = MouseFilterEnum.Stop }.Fill();
        var gone = false;
        void Close() { if (gone) return; gone = true; scrim.QueueFree(); closed?.Invoke(); }
        scrim.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }) Close(); };
        var panel = Ui.Panel(title, body, title is null ? null : Ui.IconButton("x", "Close", Close, Step.Small, "Ghost"));
        void Fit() => panel.CustomMinimumSize = new(Math.Min(width, Clear.Size.X - 16), 0);
        Fit();
        panel.TreeEntered += () => It.Resized += Fit;
        panel.TreeExiting += () => It.Resized -= Fit;
        panel.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        // A long question wraps.
        if (panel.FindChild("Title", true, false) is Label said)
        {
            said.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            said.Grow().SizeFlagsStretchRatio = 100;
            if (title!.Length > 40 && said.GetParent().GetParent() is PanelContainer bar) bar.AddThemeStyleboxOverride("panel", LookTheme.Pad(new RuleBox(), 16, 9));
        }
        var middle = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore }.Fill().With(panel);
        scrim.AddChild(Within(middle));
        It._over.AddChild(scrim);
        scrim.SetMeta("close", Callable.From(Close));
        return Close;
    }

    /// <summary>Asks before something that can't be taken back.</summary>
    public static void Ask(string title, string yes, Action then)
    {
        Action close = () => { };
        var words = Ui.Lines(title, Look.Text);
        close = Dialog(null, Ui.Pad(Ui.Col(16, words, Ui.Row(8, Ui.Space(), Ui.Button("Cancel", () => close()), Ui.Button(yes, () => { close(); then(); }, primary: true))), 18, 16), 380);
    }

    /// <summary>A menu that hangs from a button.</summary>
    public static void Menu(Control from, Control list, bool right = false, float width = 220)
    {
        var catcher = new Control { MouseFilter = MouseFilterEnum.Stop }.Fill();
        var box = new PanelContainer { ThemeTypeVariation = "Float", CustomMinimumSize = new(width, 0) }.With(list);
        catcher.AddChild(box);
        catcher.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }) catcher.QueueFree(); };
        catcher.SetMeta("close", Callable.From(catcher.QueueFree));
        It._over.AddChild(catcher);
        var r = from.GetGlobalRect();
        r.Position -= It.GlobalPosition;
        void Put()
        {
            var room = Clear.Grow(-8);
            var size = box.GetCombinedMinimumSize();
            size = new(size.X, Math.Min(size.Y, room.Size.Y));
            box.Size = size;
            box.Position = new(Mathf.Clamp(right ? r.End.X - size.X : r.Position.X, room.Position.X, Math.Max(room.Position.X, room.End.X - size.X)), r.End.Y + 4 + size.Y > room.End.Y + 4 ? Math.Max(room.Position.Y, r.Position.Y - size.Y - 4) : r.End.Y + 4);
        }
        Put();
        box.MinimumSizeChanged += Put;
        foreach (var b in list.FindChildren("*", "Button", true, false).OfType<Button>()) if (!b.HasMeta("stays")) b.Pressed += catcher.QueueFree;
    }

    /// <summary>One line of a menu.</summary>
    public static Button MenuItem(string text, Action press, string? icon = null, bool on = false) =>
        Ui.Item(Ui.Row(10, icon is null ? null : Ui.Icon(icon, 16, on ? Look.Gold2 : Look.Text), Ui.Text(text, on ? Look.Gold2 : Look.Text, 13, 600).Do(l => l.Grow()), on ? Ui.Icon("check", 14, Look.Gold) : null), press, on, 36);

    public static bool Covered => It._over.GetChildCount() > 0;
    public static void Uncover() { foreach (var c in It._over.GetChildren()) c.QueueFree(); }

    public override void _Input(InputEvent e)
    {
        Finger(e);
        // The mouse's own back button.
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Xbutton1, Pressed: true }) { GetViewport().SetInputAsHandled(); if (_over.GetChildCount() == 0) Route.Return(); }
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.Keycode == Key.Escape && _over.GetChildCount() > 0) { _over.GetChild(_over.GetChildCount() - 1).GetMeta("close").AsCallable().Call(); AcceptEvent(); }
        else if (k is { Keycode: Key.Left, AltPressed: true }) { AcceptEvent(); Route.Return(); }
        else if (k.Keycode == Key.F3) { Settings.Meter = !Settings.Meter; Settings.Save(); AcceptEvent(); }
    }
}
