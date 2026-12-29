using Godot;

namespace Omnigrave.Screens;

/// <summary>The panels of Settings.</summary>
static class AccountSections
{
    public static PanelContainer Plate(string title, params Control[] parts)
    {
        var col = Ui.Col(0);
        foreach (var p in parts)
        {
            if (col.GetChildCount() > 0) col.AddChild(Ui.Line());
            col.AddChild(p);
        }
        var panel = Ui.Panel(title, col);
        panel.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
        ((Label)panel.FindChild("Title", true, false)).AddThemeFontSizeOverride("font_size", Look.Px(PageParts.Narrow ? 16 : 20));
        return panel;
    }
    public static Control Pad(Control c) => Ui.Pad(c.Grow(), PageParts.Narrow ? 14 : 18, PageParts.Narrow ? 14 : 18);
    static Control List(params Control[] rows) => Ui.Pad(PageParts.Lined(rows), PageParts.Narrow ? 14 : 18, 5);

    // Large letters on a phone: a choice of three or more stands under its name.
    static Control Row(string name, Control value) => PageParts.Narrow && Look.Type > 1.1f && value.FindChildren("*", "BaseButton", true, false).Count > 2
        ? Ui.Col(8, Ui.Lines(name, Look.Muted, 14), Ui.Row(0, value)) : Ui.Row(12, Ui.Lines(name, Look.Muted, 14), value).High(32);
    static Control Row(string name, string value) => Row(name, Ui.Lines(value, null, 14, 700).Do(l => { l.HorizontalAlignment = HorizontalAlignment.Right; l.AutowrapMode = TextServer.AutowrapMode.Arbitrary; l.SizeFlagsStretchRatio = 1.8f; }));
    static Control OnOff(string name, bool on, Action<bool> set) => Row(name, Ui.Choice([(true, "On"), (false, "Off")], on, set));

    // ---- look ----
    public static Control Themes()
    {
        var grid = new PageTiles(PageParts.Narrow ? 100 : 158, PageParts.Narrow ? 8 : 16);
        foreach (var id in Look.ThemeNames) grid.AddChild(new ThemeTile(id));
        return Plate("Theme", Pad(grid));
    }

    // ---- this device ----
    static ulong _soon;
    /// <summary>Saves while a slider moves, but not for every step of it.</summary>
    static async void SaveSoon()
    {
        var mine = ++_soon;
        await App.It.ToSignal(App.It.GetTree().CreateTimer(.08), SceneTreeTimer.SignalName.Timeout);
        if (mine == _soon) Settings.Save();
    }

    public static Control General()
    {
        List<HSlider> sliders = [];
        Control Level(string name, double value, Action<double> set)
        {
            var said = Ui.Text($"{Math.Round(value * 100)}%", Look.Gold2, 14, 600).Wide(Look.Px(46)).Do(l => l.HorizontalAlignment = HorizontalAlignment.Right);
            var s = Ui.Slider(value, v => { set(v); said.Text = $"{Math.Round(v * 100)}%"; SaveSoon(); });
            s.Editable = !Settings.Mute;
            s.CustomMinimumSize = new(PageParts.Narrow ? 120 : 220, 32);
            s.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
            s.AccessibilityName = name;
            sliders.Add(s);
            return Row(name, Ui.Row(12, s, said));
        }
        return Plate("General", List(
            OnOff("Sound", !Settings.Mute, on => { Settings.Mute = !on; Settings.Save(); foreach (var s in sliders) s.Editable = on; App.It.Shell.Refresh(); }),
            Level("Volume", Settings.Volume, v => Settings.Volume = v),
            Level("Music", Settings.Music, v => Settings.Music = v),
            Row("Text Size", Ui.Choice(Look.TextSizes.Select(t => (t.Name, t.Name)), Settings.TextSize, s => { Settings.TextSize = s; Settings.Save(); App.It.CallDeferred(App.MethodName.Rebuild); })),
            Row("Card Text", Ui.Choice([(true, "Errata"), (false, "Printed")], Errata, on => { Settings.More["errata"] = on ? "1" : "0"; Settings.Save(); })),
            OnOff("Send Crash Reports", AccountCrash.On, on => AccountCrash.On = on)));
    }
    /// <summary>The player's card text: errata, or as printed. Duels are asked for with it.</summary>
    public static bool Errata => Settings.More.GetValueOrDefault("errata", "1") != "0";

    public static Control Graphics() => Plate("Graphics", List(
        Row("Quality", Ui.Select([(0, "Low"), (1, "Medium"), (2, "High"), (3, "Cinematic")], Settings.Quality, q => { Settings.Quality = q; Settings.Save(); }).Do(Short)),
        Row("Frame Rate", Ui.Select(new[] { 0, 30, 60, 120 }.Append(Settings.Frames).Distinct().Order().Select(f => (f, f == 0 ? "Auto" : $"{f} FPS")), Settings.Frames, f => { Settings.Frames = f; Settings.Save(); }).Do(Short)),
        OnOff("Calm Scene", Settings.Calm, on => { Settings.Calm = on; Settings.Save(); }),
        OnOff("Show Performance", Settings.Meter, on => { Settings.Meter = on; Settings.Save(); })));
    static void Short(OptionButton o) { o.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd; o.CustomMinimumSize = new(150, o.CustomMinimumSize.Y); }

    // ---- account ----
    public static Control Profile()
    {
        var me = Session.Me;
        return Plate("Profile",
            List(Row("Username", me["name"].Str),
                Row("Email", me["email"].Or("None") + (me.Has("email") && !me["emailVerified"].Bool && Session.Info["mail"].Bool ? " (Not Verified)" : "")),
                Row("Discord", me["discord"]["name"].Or("Not Linked")),
                Row("Version", App.Version)),
            Pad(Ui.Row(Ui.Button("Sign Out", () => App.Try(Session.SignOut)))));
    }

    public static Control Privacy()
    {
        var hold = Ui.Col(0, PageParts.Loading());
        void Draw(J now)
        {
            async void Save(string name, object value)
            {
                var next = new Body { ["hidden"] = now["hidden"].Bool, ["challenges"] = now["challenges"].Int, ["friendAsks"] = now["friendAsks"].Bool };
                next[name] = value;
                var was = now;
                now = J.Of(next);
                try { await Api.Put("/me/privacy", next); }
                catch (ApiError e) { App.Say(e.Message, true); if (GodotObject.IsInstanceValid(hold)) Draw(was); }
            }
            hold.Clear().AddChild(List(
                OnOff("Appear Offline", now["hidden"].Bool, on => Save("hidden", on)),
                Row("Challenges From", Ui.Choice([(2, "Everyone"), (1, "Friends"), (0, "Nobody")], now["challenges"].Int, v => Save("challenges", v))),
                Row("Friend Requests From", Ui.Choice([(true, "Everyone"), (false, "Nobody")], now["friendAsks"].Bool, v => Save("friendAsks", v)))));
        }
        Load(hold, () => Api.Get("/me/privacy"), Draw);
        return Plate("Privacy", hold);
    }

    /// <summary>Asks the server and shows the answer in `hold`, or what went wrong with a way to try again.</summary>
    public static async void Load(Control hold, Func<Task<J>> ask, Action<J> draw)
    {
        try { var got = await ask(); if (GodotObject.IsInstanceValid(hold)) draw(got); }
        catch (ApiError e) { if (GodotObject.IsInstanceValid(hold)) hold.Clear().AddChild(PageParts.Failed(e.Message, () => { hold.Clear().AddChild(PageParts.Loading()); Load(hold, ask, draw); })); }
    }

    static PageForm.Line? Current(string name) => Session.Me["hasPassword"].Bool ? new(name, "Current Password", Secret: true) : null;
    static Body Send(Dictionary<string, string> v) { var b = new Body(); foreach (var (k, x) in v) b[k] = x; return b; }

    public static Control Email()
    {
        var hold = Ui.Col(0);
        void Draw()
        {
            hold.Clear();
            var me = Session.Me;
            var mail = Session.Info["mail"].Bool;
            List<Control> parts = [Pad(new PageForm("Change Email", [new("email", "Email", Value: me["email"].Str, Email: true), Current("password")], async v =>
            {
                await Api.Post("/me/email", Send(v));
                if (mail) return "Code sent to that address. Enter it below.";
                await Session.Refresh();
                return "Email changed.";
            }))];
            if (mail)
            {
                parts.Add(Pad(new PageForm("Verify", [new("value", "Code from the Email", Code: true)], async v => { await Api.Post("/me/email/verify", Send(v)); await Session.Refresh(); return "Verified."; })));
                if (me.Has("email") && !me["emailVerified"].Bool) parts.Add(Pad(new PageForm("Send the Code Again", [], async _ => { await Api.Post("/me/email/resend"); return "Code sent."; })));
            }
            hold.AddChild(Plate("Email", [.. parts]));
        }
        Draw();
        return hold;
    }

    public static Control Password() => Plate("Password", Pad(new PageForm(Session.Me["hasPassword"].Bool ? "Change Password" : "Set Password",
        [Current("current"), new("next", "New Password", Secret: true, Hint: "At Least 10 Characters")], async v => { await Api.Post("/me/password", Send(v)); await Session.Refresh(); return "Password changed."; })));

    /// <summary>What this device is called where the server has no name for it.</summary>
    static string Here => OS.GetName() switch { "iOS" => OS.GetModelName().Contains("iPad") ? "iPad App" : "iPhone App", "Windows" => "Windows App", _ => "Omnigrave App" };

    public static Control Devices()
    {
        var hold = Ui.Col(0, PageParts.Loading());
        void Draw(J list) => hold.Clear().AddChild(List([.. list.Select(d =>
        {
            var name = d["app"].Bool && d["current"].Bool ? Here : d["name"].Or(d["app"].Bool ? "Omnigrave App" : "Browser");
            var said = Ui.Text(d["current"].Bool ? "This Device" : "Last Used " + DuelText.Day(d["used"]), null, 14, 700);
            var out_ = d["current"].Bool ? null : Ui.Button("Sign Out", () => App.Ask($"Sign Out {name}?", "Sign Out", () => App.Try(async () => { await Api.Post("/me/devices/sign-out", new Body { ["id"] = d["id"].Str }); Again(); })), size: Step.Small);
            return PageParts.Narrow && out_ is not null
                ? Ui.Row(12, Ui.Col(3, Ui.Lines(name, Look.Muted, 14), said).Grow(), out_)
                : Row(name, Ui.Row(12, said, out_));
        })]));
        void Again() { if (GodotObject.IsInstanceValid(hold)) Load(hold, () => Api.Get("/me/devices"), Draw); }
        Again();
        return Plate("Signed-In Devices", hold, Pad(Ui.Row(Ui.Button("Sign Out Everywhere", () => App.Ask("Sign Out on Every Device?", "Sign Out", () => App.Try(async () =>
        {
            await Api.Post("/me/sign-out-everywhere");
            Api.Keep(null);
            await Session.Refresh();
        }))))));
    }

    public static Control Data()
    {
        var me = Session.Me;
        return Plate("My Data",
            Pad(Ui.Row(Ui.Button("Download My Data", () => App.Try(async () =>
            {
                var (bytes, _) = await Api.Raw("GET", "/api/v1/me/export");
                await AccountFiles.Save($"omnigrave-{me["name"].Str}.json", bytes);
            }), "down"))),
            Pad(new PageForm("Delete Account", [Current("password"), me["twoStep"].Bool ? new("code", "Code", Code: true) : null], v =>
            {
                App.Ask($"Delete the account {me["name"].Str} with its decks, friends and duels? This cannot be undone.", "Delete", () => App.Try(async () =>
                {
                    await Api.Post("/me/delete", Send(v));
                    Api.Keep(null);
                    await Session.Refresh();
                }));
                return Task.FromResult<string?>(null);
            })));
    }

    public static Control Discord()
    {
        if (Session.Me["discord"].IsObject)
            return Plate("Discord Link", Pad(new PageForm("Unlink Discord", [Current("password")], async v => { await Api.Post("/me/discord/unlink", Send(v)); await Session.Refresh(); return "Unlinked."; })));
        // Discord answers to the website, so linking happens there.
        var go = Ui.Button("Link Discord", () => OS.ShellOpen(Api.Server + "/#/account/discord"), "link");
        return Plate("Discord Link", Pad(Ui.Row(go, Ui.Button("Refresh", () => App.Try(async () => { await Session.Refresh(); if (Session.Me["discord"].IsObject) Route.Again(); }), "undo"))));
    }
}

/// <summary>One theme to choose: its table, its gold and its name, in its own colours.</summary>
partial class ThemeTile : Button
{
    static readonly J Colours = J.File("res://data/themes.json");
    /// <summary>The table each theme suggests.</summary>
    static readonly Dictionary<string, string> Tables = new() { ["midnight"] = "astral", ["ember"] = "lanternwick", ["garnet"] = "cinder", ["rose"] = "corsair", ["amethyst"] = "astral", ["tide"] = "pearlwater", ["grove"] = "moonwell", ["silver"] = "moonwell", ["obsidian"] = "cinder", ["ivory"] = "pearlwater" };
    readonly string _id = "midnight";
    readonly Texture2D? _pic;
    float High => PageParts.Narrow ? 74 : 112;

    public ThemeTile() { }
    public ThemeTile(string id)
    {
        _id = id;
        var at = $"res://data/stage/{Tables.GetValueOrDefault(id, "lanternwick")}.webp";
        if (ResourceLoader.Exists(at)) _pic = GD.Load<Texture2D>(at);
        CustomMinimumSize = new(90, High + Look.Px(17) + 24);
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Pass;
        AccessibilityName = Name_;
        foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        Pressed += () => Callable.From(() => AccountStart.Choose(id)).CallDeferred();
    }
    string Name_ => char.ToUpperInvariant(_id[0]) + _id[1..];
    Color C(string name) => new(Colours[_id][name].Str);

    public override void _Draw()
    {
        var on = GetCanvasItem();
        var all = new Rect2(Vector2.Zero, Size);
        DrawRect(all, C("pn"));
        var box = new Rect2(0, 0, Size.X, High);
        if (_pic is not null)
        {
            var p = _pic.GetSize();
            var k = Math.Max(box.Size.X / p.X, box.Size.Y / p.Y);
            DrawTextureRectRegion(_pic, box, new((p - box.Size / k) / 2, box.Size / k));
        }
        Color low = C("bg0");
        Brush.Quad(on, new(0, High * .2f), new(Size.X, High * .2f), new(Size.X, High * .92f), new(0, High * .92f), low.A(0), low.A(0), low, low);
        DrawRect(new(0, High * .92f, Size.X, High * .08f), low);
        var fold = new Rect2(Size.X - 56, High - 26, 46, 16);
        Color hi = C("gold-hi"), mid = C("gold"), dark = C("gold-lo");
        Brush.Slant(on, fold, 112, (hi, 0), (hi, .34f), (mid, .342f), (mid, .71f), (dark, .712f), (dark, 1));
        var px = Look.Px(PageParts.Narrow ? 14 : 16);
        var font = Look.Display();
        DrawString(font, new(PageParts.Narrow ? 9 : 12, High + 10 + font.GetAscent(px)), Name_, HorizontalAlignment.Left, Size.X - 14, px, C("text"));
        var chosen = Settings.Theme == _id;
        Brush.Frame(on, all, chosen || IsHovered() || HasFocus() ? Look.Gold : Look.Line2, chosen ? 2 : 1);
        if (chosen) Brush.Corner(on, all, 20, Look.Gold);
    }
}
