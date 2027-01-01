using Godot;

namespace Omnigrave;

/// <summary>The frame of the app: the picture behind, the title bar (which is the window's own on a computer), the screen, and on a phone the tabs below.</summary>
public partial class Shell : Control
{
    /// <summary>How high the title bar is.</summary>
    public static float Bar => !App.Phone ? 52 : App.Upright ? 48 : 44;
    static readonly (string Id, string Name, string Icon)[] Tabs = [("home", "Home", "home"), ("play", "Play", "swords"), ("decks", "Decks", "deck"), ("cards", "Cards", "cards")];
    static bool Windowed => !OS.HasFeature("mobile") && !App.Touch;

    readonly Stage _stage = new();
    MarginContainer _safe = null!;
    PanelContainer _head = null!, _foot = null!;
    Control _hold = null!;
    /// <summary>Tools a screen puts beside the tabs, such as the Arena menu of a duel. Cleared when the screen changes.</summary>
    public HBoxContainer Tools { get; private set; } = null!;

    public Shell() => this.Fill();
    public override void _Ready() => Build();

    public void Build()
    {
        var screen = Route.Now;
        if (screen is not null) screen.GetParent()?.RemoveChild(screen);
        RemoveChildIf(_stage);
        this.Clear();
        AddChild(_stage.Fill());
        _safe = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore }.Fill();
        var col = Ui.Col(0);
        _head = new PanelContainer { ThemeTypeVariation = "Bare", CustomMinimumSize = new(0, Bar), MouseFilter = MouseFilterEnum.Stop };
        _head.GuiInput += Drag;
        _hold = new Control { MouseFilter = MouseFilterEnum.Ignore, ClipContents = true }.Grow(true);
        _foot = new PanelContainer { ThemeTypeVariation = "Bare" };
        Tools = Ui.Row();
        AddChild(_safe.With(col.With(_head, _hold, _foot)));
        if (Windowed) AddChild(new Edges().Fill());
        if (screen is not null) { _hold.ClipContents = screen is not Screen { Full: true }; _hold.AddChild(screen.Fill()); }
        Fit();
        Refresh();
    }

    void RemoveChildIf(Node n) { if (n.GetParent() == this) RemoveChild(n); }

    public void Put(Screen s)
    {
        Tools.Clear();
        _hold.Clear();
        _hold.ClipContents = !s.Full;
        _hold.AddChild(s.Fill());
        Refresh();
    }

    public void Fit()
    {
        var (l, t, r, b) = App.Safe;
        _safe.AddThemeConstantOverride("margin_left", (int)l); _safe.AddThemeConstantOverride("margin_top", (int)t);
        _safe.AddThemeConstantOverride("margin_right", (int)r); _safe.AddThemeConstantOverride("margin_bottom", (int)(App.Phone && !App.Upright ? Math.Min(b, 14) : b));
        if (_head.GetChildCount() > 0) Refresh();
    }

    /// <summary>Builds the title bar again for the current screen and player.</summary>
    public void Refresh()
    {
        var s = Route.Now;
        _stage.Show(s?.Stage ?? Screen.Behind.Whole);
        // A phone gives a duel the whole window.
        _head.Visible = s is not { Full: true };
        _head.AddThemeStyleboxOverride("panel", s is Duel.DuelScreen ? LookTheme.Flat(Look.Bg0).Do(b => (b.ExpandMarginLeft, b.ExpandMarginTop, b.ExpandMarginRight, _) = App.Safe) : new StyleBoxEmpty());
        if (Tools.GetParent() is { } at) at.RemoveChild(Tools);
        _head.Clear();
        var w = App.It.Size.X;
        var game = s is null ? default : s.GameInfo;
        var known = Session.In && s is { Bar: true };
        var row = Ui.Row(w < 1100 ? 7 : 12);
        var small = w < 1280 || !known || App.Phone;
        row.AddChild(new TextureButton { TextureNormal = Look.Brand(small ? "mark" : Look.Light ? "lockup-light" : "lockup", small ? 24 : 26), StretchMode = TextureButton.StretchModeEnum.KeepCentered, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = "All Games" }
            .Do(b => b.Pressed += () => { if (Session.In) Route.Go("/"); }));
        if (known)
        {
            if (!game.None || Route.Path != "/") row.AddChild(GameButton(game, w));
            if (!game.None && !App.Upright) row.AddChild(TabRow(s!, w));
            row.AddChild(Tools);
        }
        row.AddChild(Ui.Space());
        if (known)
        {
            if (Session.In && (Outage.On || !Play.Open && !_fresh)) row.AddChild(Ui.Text("Offline", Look.Red2, 12, 600));
            if (s is Duel.DuelScreen { Live: true }) row.AddChild(w < 1200 ? Ui.IconButton("flag", "Report", () => Screens.Report.Open(), kind: "Glass") : Ui.Button("Report", () => Screens.Report.Open(), "flag", kind: "Glass"));
            row.AddChild(Ui.IconButton(Settings.Mute ? "mute" : "sound", Settings.Mute ? "Sound On" : "Sound Off", () => { Settings.Mute = !Settings.Mute; Settings.Save(); Refresh(); }, kind: "Glass"));
            row.AddChild(Screens.Friends.Button(w < 1150));
            var face = Ui.Button("", kind: "Glass").Do(b => { b.TooltipText = b.AccessibilityName = "Account"; });
            var who = Ui.Row(8, new Screens.Face(Session.Name, Session.Me["picture"], 22), w < (App.Touch ? 900 : 1200) ? null : Ui.Text(Session.Name, null, 13, 600), Ui.Icon("chev", 14));
            Ui.Quiet(who);
            face.AddChild(Ui.Pad(who, 8, 0).Fill().Do(Ui.Quiet));
            face.CustomMinimumSize = new(who.GetCombinedMinimumSize().X + 16, face.CustomMinimumSize.Y);
            face.Pressed += () => App.Menu(face, Ui.Col(0,
                App.MenuItem("My Profile", () => Route.Go("/profile"), "user"), App.MenuItem("Replays", () => Route.Go("/replays"), "play"), App.MenuItem("Settings", () => Route.Go("/account"), "gear"),
                Session.Me["isAdmin"].Bool ? App.MenuItem("Admin", () => OS.ShellOpen(Api.Server + "/#/admin"), "lock") : null,
                App.MenuItem("Report a Problem", () => Screens.Report.Open(), "flag"),
                App.MenuItem("Sign Out", () => App.Ask("Sign Out", "Sign Out", () => App.Try(Session.SignOut)), "leave")), true);
            row.AddChild(face);
        }
        if (Windowed)
        {
            var frame = Ui.Row(0);
            foreach (var (icon, tip, kind, act) in new (string, string, string, Action)[] { ("min", "Minimize", "Frame", () => DisplayServer.WindowSetMode(DisplayServer.WindowMode.Minimized)), ("max", "Maximize", "Frame", Maximize), ("x", "Close", "FrameClose", () => GetTree().Quit()) })
                frame.AddChild(Ui.IconButton(icon, tip, act, kind: kind).Do(b => { b.CustomMinimumSize = new(44, 38); b.FocusMode = FocusModeEnum.None; }));
            frame.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            row.AddChild(frame);
        }
        _head.AddChild(Ui.Pad(row, 18, 0, Windowed ? 0 : 14, 0));
        Foot(s, game, known);
    }

    static string _last = "";
    // Says nothing about the line in the first moments, while it is still being opened.
    static bool _fresh => Time.GetTicksMsec() < 8000;

    void Foot(Screen? s, J game, bool known)
    {
        _foot.Clear();
        // Pages without a game of their own keep the tabs of the last one.
        if (!game.None) _last = s!.Game;
        var of = _last == "" && Session.Games.Any() ? Session.Games.First()["id"].Str : _last;
        _foot.Visible = known && of != "" && App.Upright && s is { Full: false } and not Duel.DuelScreen;
        if (!_foot.Visible) return;
        // Its color goes on under the home bar.
        _foot.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Pn.A(.94f)).Do(b => b.ExpandMarginBottom = App.Safe.B));
        var row = Ui.Row(0);
        foreach (var (id, name, icon) in Tabs)
        {
            var here = On(s!, id);
            var on = here && !Screens.Friends.Shown;
            var b = new Button { ThemeTypeVariation = "Item", CustomMinimumSize = new(0, 54) }.Grow();
            if (on) b.Draw += () => { b.DrawRect(new(Vector2.Zero, b.Size), Look.Wash); Brush.Fold(b.GetCanvasItem(), new(0, 0, b.Size.X, 2)); };
            var inside = Ui.Col(3, Ui.Icon(icon, 20, on ? Look.Gold2 : Look.Muted), Ui.Text(name, on ? Look.Gold2 : Look.Muted, 11, 600).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center));
            inside.Alignment = BoxContainer.AlignmentMode.Center;
            Ui.Quiet(inside);
            // Over the page lies the list of friends: its own tab only takes that away.
            b.Pressed += () => { if (here && Screens.Friends.Shown) { Screens.Friends.Close(); return; } Screens.Friends.Close(); Route.Go($"/{of}/{id}"); };
            row.AddChild(b.With(inside.Fill()));
        }
        row.AddChild(Screens.Friends.Tab());
        _foot.AddChild(row);
    }

    static bool On(Screen s, string id) => id switch { "home" => s is Screens.Home, "play" => s is Screens.PlayRooms or Screens.Lobby, "decks" => s is Screens.Decks or Screens.DeckBuilder or Screens.Balance, _ => s is Screens.Cards };

    static Control TabRow(Screen s, float w)
    {
        var row = Ui.Row(0);
        foreach (var (id, name, _) in Tabs)
        {
            var on = On(s, id);
            var b = new Button { Text = name, ThemeTypeVariation = "Tab", CustomMinimumSize = new(0, Bar), MouseDefaultCursorShape = CursorShape.PointingHand };
            if (w < 1200) foreach (var state in new[] { "normal", "hover", "pressed" }) b.AddThemeStyleboxOverride(state, LookTheme.Pad(new StyleBoxEmpty(), 9));
            if (on) { b.AddThemeColorOverride("font_color", Look.Gold2); b.AddThemeColorOverride("font_hover_color", Look.Gold2); b.Draw += () => Brush.Fold(b.GetCanvasItem(), new(16, Bar - 12, b.Size.X - 32, 2)); }
            b.Pressed += () => Route.Go($"/{s.Game}/{id}");
            row.AddChild(b);
        }
        var back = new PanelContainer();
        back.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        back.Draw += () => back.DrawRect(new(0, 10, back.Size.X, 32), Look.Pn.A(.78f));
        return back.With(row);
    }

    static Button GameButton(J game, float w)
    {
        var b = Ui.Button(game.None ? "Games" : w < 740 && !App.Upright ? "" : game["name"].Str, kind: "Glass");
        b.Icon = Look.Icon("chev", 14); b.IconAlignment = HorizontalAlignment.Right;
        if (!game.None) Badge(b, game["id"].Str);
        b.Pressed += () =>
        {
            var list = Ui.Col(0);
            foreach (var g in Session.Games)
            {
                var id = g["id"].Str;
                var on = id == game["id"].Str && !game.None;
                list.AddChild(Ui.Item(Ui.Row(10, GameMark(id, 28), Ui.Text(g["name"].Str, on ? Look.Gold2 : null, 13, 600).Do(l => l.Grow()), on ? Ui.Icon("check", 14, Look.Gold) : null), () => Route.Go($"/{id}/home"), on, 40));
            }
            list.AddChild(App.MenuItem("All Games", () => Route.Go("/"), "grid"));
            App.Menu(b, list, width: 240);
        };
        return b;
    }

    // The game's logo before its name. A wide one, such as lettering, gets more room.
    static async void Badge(Button b, string id)
    {
        var art = await Art.Get(Mark(id));
        if (art is null || !IsInstanceValid(b)) return;
        // Many logos are a square with clear room round the letters.
        var image = art.GetImage();
        if (image.IsCompressed()) image.Decompress();
        var drawn = image.GetUsedRect();
        var wide = drawn.Size.X > drawn.Size.Y * 1.5f;
        var size = wide ? new Vector2(44, 24) : new(20, 20);
        var mark = new TextureRect { Texture = wide ? new AtlasTexture { Atlas = art, Region = drawn, FilterClip = true } : art, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
        b.AddChild(mark);
        mark.AnchorTop = mark.AnchorBottom = .5f;
        (mark.OffsetLeft, mark.OffsetRight, mark.OffsetTop, mark.OffsetBottom) = (10, 10 + size.X, -size.Y / 2, size.Y / 2);
        // Its look is only known once it hangs in the window.
        if (b.IsInsideTree()) Room(); else b.Ready += Room;
        void Room()
        {
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
            {
                var box = (StyleBox)b.GetThemeStylebox(state).Duplicate();
                box.ContentMarginLeft = 18 + size.X;
                b.AddThemeStyleboxOverride(state, box);
            }
        }
    }

    static string Mark(string id) => $"/content/games/{id}/{Session.Game(id)["version"].Str}/client/icon.png";
    /// <summary>A game's logo.</summary>
    public static Control GameMark(string id, float size) => new CardArt(Mark(id)) { CustomMinimumSize = new(size, size), SizeFlagsVertical = SizeFlags.ShrinkCenter };

    // ---- the window ----
    static void Maximize() => DisplayServer.WindowSetMode(DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Maximized ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Maximized);
    void Drag(InputEvent e)
    {
        if (!Windowed || e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } m) return;
        if (m.DoubleClick) Maximize(); else DisplayServer.WindowStartDrag();
    }
}

/// <summary>The edges of a window without a system frame: drag one to change its size.</summary>
public partial class Edges : Control
{
    const float Near = 5;
    public Edges() => MouseFilter = MouseFilterEnum.Pass;
    DisplayServer.WindowResizeEdge? At(Vector2 p)
    {
        if (DisplayServer.WindowGetMode() != DisplayServer.WindowMode.Windowed) return null;
        bool l = p.X < Near, r = p.X > Size.X - Near, t = p.Y < Near, b = p.Y > Size.Y - Near;
        return (l, t, r, b) switch
        {
            (true, true, _, _) => DisplayServer.WindowResizeEdge.TopLeft, (_, true, true, _) => DisplayServer.WindowResizeEdge.TopRight,
            (true, _, _, true) => DisplayServer.WindowResizeEdge.BottomLeft, (_, _, true, true) => DisplayServer.WindowResizeEdge.BottomRight,
            (true, _, _, _) => DisplayServer.WindowResizeEdge.Left, (_, _, true, _) => DisplayServer.WindowResizeEdge.Right,
            (_, true, _, _) => DisplayServer.WindowResizeEdge.Top, (_, _, _, true) => DisplayServer.WindowResizeEdge.Bottom, _ => null
        };
    }
    public override bool _HasPoint(Vector2 p) => At(p) is not null;
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouse m && At(m.Position) is { } edge)
        {
            MouseDefaultCursorShape = edge switch { DisplayServer.WindowResizeEdge.Left or DisplayServer.WindowResizeEdge.Right => CursorShape.Hsize, DisplayServer.WindowResizeEdge.Top or DisplayServer.WindowResizeEdge.Bottom => CursorShape.Vsize, DisplayServer.WindowResizeEdge.TopLeft or DisplayServer.WindowResizeEdge.BottomRight => CursorShape.Fdiagsize, _ => CursorShape.Bdiagsize };
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) DisplayServer.WindowStartResize(edge);
        }
    }
}

/// <summary>The chosen arena behind the menus.</summary>
public partial class Stage : Control
{
    Texture2D? _pic;
    string _of = "";
    Screen.Behind _as;
    public Stage() { MouseFilter = MouseFilterEnum.Ignore; ClipContents = true; Resized += QueueRedraw; TextureFilter = TextureFilterEnum.LinearWithMipmaps; }

    public void Show(Screen.Behind how)
    {
        if (_of != Settings.Arena) { _of = Settings.Arena; _pic = ResourceLoader.Exists($"res://data/stage/{_of}.webp") ? GD.Load<Texture2D>($"res://data/stage/{_of}.webp") : null; }
        _as = how;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var on = GetCanvasItem();
        if (_as == Screen.Behind.None) return; // the 3D world shows through
        DrawRect(new(Vector2.Zero, Size), Look.Bg0);
        if (_as == Screen.Behind.None) return;
        float w = Size.X, h = Size.Y;
        if (_pic is not null)
        {
            var strip = _as == Screen.Behind.Strip;
            var box = new Vector2(w, strip ? 330 : h);
            var p = _pic.GetSize();
            var k = Math.Max(box.X / p.X, box.Y / p.Y);
            var part = box / k;
            DrawTextureRectRegion(_pic, new(Vector2.Zero, box), new((p.X - part.X) * (strip ? .5f : .66f), 0, part.X, part.Y), new(1, 1, 1, strip ? .85f : 1));
        }
        void Down(float y0, float y1, float a0, float a1) => Brush.Quad(on, new(0, y0), new(w, y0), new(w, y1), new(0, y1), Look.Bg0.A(a0), Look.Bg0.A(a0), Look.Bg0.A(a1), Look.Bg0.A(a1));
        switch (_as)
        {
            case Screen.Behind.Strip: Down(0, 80, .7f, .34f); Down(80, 330, .34f, 1); break;
            case Screen.Behind.Whole: Down(h * .4f, h, 0, .8f); DrawRect(new(Vector2.Zero, Size), Look.Bg0.A(.3f)); break;
            case Screen.Behind.Open:
                var open = Mathf.Clamp(w * .147f, h * .262f, h * .33f);
                Down(0, 60, .34f, 0);
                var side = Look.Light ? .7f : .46f;
                Brush.Quad(on, new(0, 0), new(w * .38f, 0), new(w * .38f, h), new(0, h), Look.Bg0.A(side), Look.Bg0.A(0), Look.Bg0.A(0), Look.Bg0.A(side));
                Down(open, open + 60, 0, .45f); Down(open + 60, h * .72f, .45f, .55f); Down(h * .72f, h * .79f, .55f, 1); Down(h * .79f, h, 1, 1);
                break;
        }
    }
}
