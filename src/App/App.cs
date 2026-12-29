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
        AddChild(_said = Ui.Col().Do(c => { c.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide); c.GrowVertical = GrowDirection.Begin; c.OffsetBottom = -24; c.MouseFilter = MouseFilterEnum.Ignore; c.Alignment = BoxContainer.AlignmentMode.End; }));
        Sound.Start();
        AddChild(new Meter());
        GetViewport().SizeChanged += Fit;
        Session.Changed += SignedIn;
        Api.Recall();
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

    public override void _Process(double delta) => Play.Pump();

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

    /// <summary>What notches and the home bar cover, in points: left, top, right, bottom.</summary>
    public static (float L, float T, float R, float B) Safe
    {
        get
        {
            if (!OS.HasFeature("mobile")) return default;
            var all = DisplayServer.WindowGetSize();
            var r = DisplayServer.GetDisplaySafeArea();
            return (r.Position.X / Scale, r.Position.Y / Scale, (all.X - r.End.X) / Scale, (all.Y - r.End.Y) / Scale);
        }
    }

    // ---- messages and dialogs ----
    /// <summary>A short message at the foot of the screen.</summary>
    public static void Say(string text, bool bad = false)
    {
        var p = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Pn, bad ? Look.Red : Look.Edge, 16, 10));
        p.AddChild(Ui.Text(text, bad ? Look.Red2 : Look.Text, 13, 600));
        It._said.AddChild(p);
        var t = p.CreateTween();
        t.TweenInterval(bad ? 5 : 3);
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
        panel.CustomMinimumSize = new(Math.Min(width, It.Size.X - 16), 0);
        panel.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        // A long question wraps.
        if (panel.FindChild("Title", true, false) is Label said)
        {
            said.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            said.Grow().SizeFlagsStretchRatio = 100;
            if (title!.Length > 40 && said.GetParent().GetParent() is PanelContainer bar) bar.AddThemeStyleboxOverride("panel", LookTheme.Pad(new RuleBox(), 16, 9));
        }
        var middle = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore }.Fill().With(panel);
        scrim.AddChild(middle);
        It._over.AddChild(scrim);
        scrim.SetMeta("close", Callable.From(Close));
        return Close;
    }

    /// <summary>Asks before something that can't be taken back.</summary>
    public static void Ask(string title, string yes, Action then)
    {
        Action close = () => { };
        close = Dialog(title, Ui.Pad(Ui.Row(Ui.Space(), Ui.Button("Cancel", () => close()), Ui.Button(yes, () => { close(); then(); }, primary: true)), 16, 16), Math.Clamp(title.Length * 13, 340, 560));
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
        void Put()
        {
            var size = box.GetCombinedMinimumSize();
            size = new(size.X, Math.Min(size.Y, It.Size.Y - 16));
            box.Size = size;
            box.Position = new(Mathf.Clamp(right ? r.End.X - size.X : r.Position.X, 8, Math.Max(8, It.Size.X - size.X - 8)), r.End.Y + 4 + size.Y > It.Size.Y ? Math.Max(8, r.Position.Y - size.Y - 4) : r.End.Y + 4);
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

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.Keycode == Key.Escape && _over.GetChildCount() > 0) { _over.GetChild(_over.GetChildCount() - 1).GetMeta("close").AsCallable().Call(); AcceptEvent(); }
        else if (k.Keycode == Key.F3) { Settings.Meter = !Settings.Meter; Settings.Save(); AcceptEvent(); }
    }
}
