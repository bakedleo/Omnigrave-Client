using Godot;
using Omnigrave.Arenas;
using Omnigrave.Screens;

namespace Omnigrave.Duel;

/// <summary>What opens over the table: the card menu, choices, piles, the log, View, the Arena menu, undo, siding and the held card of a phone.</summary>
public partial class DuelScreen
{
    void PaintWindows()
    {
        foreach (var c in _windows.GetChildren()) if (c is not Label) { _windows.RemoveChild(c); c.QueueFree(); }
        if (Pile is { } pile) { if (Rules.Pile(pile) is { } w) _windows.AddChild(w); else Pile = null; }
        if (Prompt is not null && _undo is null && Rules.Window() is { } window) _windows.AddChild(window);
        if (_logOpen) _windows.AddChild(LogWindow());
        if (_viewOpen) _windows.AddChild(ViewWindow());
        if (Focus is { } focus) _windows.AddChild(CardMenu(focus.Key, focus.At));
        if (_undo is { } undo && !_undoAsked && !Watching) _windows.AddChild(UndoWindow(undo));
        Siding(_state["phase"].Str == "siding" && !FirstDeck.None && !Watching && (_next || Over is null));
    }

    // Lies in the middle of the table, or fills a phone.
    PanelContainer Floating(string title, Control body, Control? foot = null, float width = 0, params Node?[] head)
    {
        var phone = _form is "tall" or "low";
        var row = Ui.Row(8, Ui.Title(title, 14).Do(l => { l.ClipText = true; l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; l.Grow(); })).With(head);
        var p = new PanelContainer { ThemeTypeVariation = "Float", MouseFilter = MouseFilterEnum.Stop }.With(Ui.Col(0, Head(row).High(40), body.Grow(true), foot is null ? null : Ui.Pad(foot, 12, 8, 12, 12)));
        var r = Area();
        void Put()
        {
            var most = r.Size * new Vector2(phone ? 1 : .92f, _form == "tall" ? .7f : _form == "low" ? .86f : .82f);
            var want = p.GetCombinedMinimumSize();
            var size = new Vector2(phone ? r.Size.X : Math.Min(Math.Max(Math.Max(width, want.X), 340), most.X), Math.Min(want.Y, most.Y));
            p.Size = size;
            p.Position = phone ? new(r.Position.X, r.End.Y - size.Y) : (r.GetCenter() - size / 2).Round();
        }
        p.Ready += Put;
        p.MinimumSizeChanged += Put;
        return p;
    }
    Rect2 Area() { var r = _form == "tall" ? new Rect2(GlobalPosition, Size) : _field.GetGlobalRect(); r.Position -= _windows.GlobalPosition; return r; }

    // Cards side by side that wrap, in a box that scrolls once it is full.
    Control Cards(IEnumerable<Control> cards, float tall)
    {
        var list = cards.ToList();
        var r = Area();
        var phone = _form is "tall" or "low";
        float wide = tall * .786f + 8, room = phone ? r.Size.X - 24 : Math.Min(836, r.Size.X * .92f - 24);
        int most = Math.Max(1, (int)((room + 10) / (wide + 10))), across = Math.Clamp(list.Count, 1, most), rows = (list.Count + across - 1) / across;
        var grid = new GridContainer { Columns = across, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Pass };
        grid.AddThemeConstantOverride("h_separation", 10); grid.AddThemeConstantOverride("v_separation", 10);
        foreach (var c in list) { Wrap(c, wide - 12); grid.AddChild(c.Wide(wide)); }
        var pad = Ui.Pad(new CenterContainer { MouseFilter = MouseFilterEnum.Pass }.With(grid), 12, 12);
        var scroll = Ui.Scroll(pad);
        pad.MinimumSizeChanged += Fit;
        scroll.Ready += Fit;
        void Fit() { var need = pad.GetCombinedMinimumSize(); scroll.CustomMinimumSize = new(need.X, Math.Min(need.Y, r.Size.Y * (_form == "tall" ? .5f : .82f) - 100)); }
        return scroll;
    }

    Control ChoiceCard(string image, Func<Control>? face, string name, string place, float tall, string badge, bool on, bool ready, Action press, Action? look)
    {
        var art = face?.Invoke() ?? (image == "" ? Boxed(LookTheme.Flat(Look.Bg2, Look.Line2), Ui.Lines(name, null, 11, 600).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center)) : new CardArt(image) { Says = name });
        art.CustomMinimumSize = new(tall * .7f, tall);
        art.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        var col = Ui.Col(4, art, name == "" || image == "" && face is null ? null : Ui.Lines(name, null, 11, 600).Do(l => { l.HorizontalAlignment = HorizontalAlignment.Center; l.MaxLinesVisible = 3; }), place == "" ? null : Ui.Caps(place).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center));
        var b = new PanelContainer { MouseFilter = MouseFilterEnum.Pass, MouseDefaultCursorShape = CursorShape.PointingHand, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        b.AddThemeStyleboxOverride("panel", LookTheme.Pad(new StyleBoxFlat { BgColor = on ? Look.Pn2 : Colors.Transparent, BorderColor = on ? Look.Gold : ready ? Look.Gold.A(.55f) : Colors.Transparent, BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2 }, 4));
        Ui.Quiet(col);
        b.AddChild(col);
        if (badge != "")
        {
            var n = Boxed(LookTheme.Flat(Look.Gold, Look.Gold), Ui.Text(badge, Look.OnGold, 11, 800).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center));
            n.CustomMinimumSize = new(20, 20); n.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; n.SizeFlagsVertical = SizeFlags.ShrinkBegin; n.MouseFilter = MouseFilterEnum.Ignore;
            b.AddChild(n);
        }
        var down = Vector2.Zero;
        // A card held on a phone or tablet shows large, as one on the table does.
        int presses = 0;
        bool held = false, large = false;
        void Let() { held = false; if (large) Big(null, default); }
        b.TreeExiting += Let;
        b.GuiInput += async e =>
        {
            if (held && e is InputEventMouseMotion move && (move.GlobalPosition - down).Length() >= 9) Let();
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } m) return;
            if (!m.Pressed) { var was = large; Let(); large = false; if (!was && (m.GlobalPosition - down).Length() < 9) press(); return; }
            down = m.GlobalPosition;
            look?.Invoke();
            if (_form == "" || look is null) return;
            var now = ++presses;
            (held, large) = (true, false);
            await ToSignal(GetTree().CreateTimer(.35), SceneTreeTimer.SignalName.Timeout);
            if (!IsInstanceValid(b) || !b.IsInsideTree() || !held || now != presses || Viewed is null) return;
            large = true;
            Big(Viewed, b.GetGlobalRect());
        };
        b.MouseEntered += () => look?.Invoke();
        return b;
    }

    /// <summary>The window for answers that are cards off the table. `more` stands above the cards, such as a name search.</summary>
    public Control Choose(string title, string about, List<Choice> cards, List<Option> loose, bool cancel, Control? more = null, float tall = 128, string no = "Cancel")
    {
        var p = Prompt!;
        // Held sideways a phone has room for one row of small cards.
        if (_form == "low") tall = Math.Min(tall, Math.Max(80, Area().Size.Y * .5f - 72));
        Control body = Cards(cards.Select(c =>
        {
            // Of several copies a press takes the next, and once all are taken gives them back.
            var copies = c.Copies ?? [c.Option];
            var taken = copies.Where(o => Picks.Contains(o.Id)).ToList();
            void Press()
            {
                if (taken.Count == 0 || copies.Count > taken.Count && Picks.Count < p.Max) Choose(copies.First(o => !taken.Contains(o))); else foreach (var o in taken) Choose(o);
            }
            return ChoiceCard(c.Image, c.Face, c.Name, c.Place, tall, !p.Many || taken.Count == 0 ? "" : taken.Count > 1 ? taken.Count + "×" : (Picks.IndexOf(taken[0].Id) + 1).ToString(), taken.Count > 0, false, Press, c.Look is null ? null : () => { if (Rules.LookAt(c.Look) is { } l) Show(l); });
        }), tall);
        if (more is not null) body = Ui.Col(0, Ui.Pad(more, 12, 10, 12, 0), body.Grow(true));
        var foot = Ui.Row(6, Ui.Space());
        foreach (var o in loose) foot.AddChild(Ui.Button(TitleCase(o.Label), () => Choose(o)));
        if (p.Many) foot.AddChild(Ui.Button("OK", () => Send(), primary: true).Do(b => b.Disabled = Picks.Count < p.Min));
        if (cancel) foot.AddChild(Ui.Button(no, () => Send()));
        var w = Floating(title, body, foot.GetChildCount() > 1 ? foot : null, 340, p.Many ? Ui.Text($"{Picks.Count} / {p.Max}", Look.Gold, 13, 700) : null, about == "" ? null : Ui.Text(about, Look.Muted, 12),
            Ui.IconButton(_tucked ? "up" : "down", _tucked ? "Show" : "Hide", () => { _tucked = !_tucked; Change(); }, Step.Small, "Ghost"));
        // Tucked away, the table can be looked at.
        if (_tucked) { body.Visible = false; if (foot.GetParent() is Control f) f.Visible = false; w.Ready += () => { w.Position = new(w.Position.X, Area().End.Y - 40 - (_form == "" ? 0 : 4)); }; }
        return w;
    }
    bool _tucked;

    /// <summary>The window of a pile: its cards newest first, in a chosen order. `foot`: the answers of a question about them.</summary>
    public Control PileWindow(string title, IReadOnlyList<(string Key, string Image, string Name, bool Ready, bool Picked, Func<Control>? Face)> cards, IReadOnlyList<(string Id, string Name)> sorts, string sort, Action<string> resort, Action<string, Vector2> pick, Action<int> look, Control? foot = null)
    {
        var tall = _form is "tall" or "low" ? 118f : 142f;
        var body = Cards(cards.Select((c, i) => ChoiceCard(c.Image, c.Face, c.Name, "", tall, "", c.Picked, c.Ready, () => pick(c.Key, GetGlobalMousePosition()), () => look(i))), tall);
        return Floating(title, body, foot, 340, Ui.Text(cards.Count.ToString(), Look.Gold, 13, 700), sorts.Count == 0 ? null : Ui.Select(sorts.Select(s => (s.Id, s.Name)), sort, resort).Do(s => { s.SizeFlagsHorizontal = SizeFlags.Fill; s.CustomMinimumSize = new(104, 28); }),
            Ui.IconButton("x", "Close", () => { Pile = null; Change(); }, Step.Small, "Ghost"));
    }

    public static string TitleCase(string s) => string.Join(' ', s.Split(' ').Select((w, i) => w.Length == 0 || i > 0 && w is "of" or "the" or "a" or "an" or "to" or "in" or "on" or "and" or "or" or "for" or "from" or "with" ? w : char.ToUpperInvariant(w[0]) + w[1..]));

    /// <summary>A line of a card menu. `icon` is a key of data/icons.json.</summary>
    public Button MenuLine(string text, Action press, string? icon = null)
    {
        var b = Ui.Button(text, press, icon);
        b.Alignment = HorizontalAlignment.Left;
        b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        b.CustomMinimumSize = new(212, App.Touch ? 40 : 32);
        return b;
    }

    Control CardMenu(string key, Vector2 at)
    {
        var col = Ui.Col(5, Ui.Pad(Ui.Lines(Rules.MenuName(key), Look.Gold2, 13, 700), 2, 3, 2, 4));
        foreach (var c in Rules.Menu(key)) col.AddChild(c);
        col.AddChild(Ui.Button("Cancel", CloseFocus, kind: "Ghost").Do(b => b.AddThemeColorOverride("font_color", Look.Muted)));
        var scroll = Ui.Scroll(col);
        var box = new PanelContainer { ThemeTypeVariation = "Float", MouseFilter = MouseFilterEnum.Stop };
        box.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Pn, Look.Edge, 10, 10));
        box.AddChild(scroll);
        void Put()
        {
            var r = Table?.Anchor(key);
            float high = Math.Min(col.GetCombinedMinimumSize().Y, App.Clear.Size.Y * .65f);
            scroll.CustomMinimumSize = new(212, high);
            box.Size = new(232, high + 20);
            var area = Area();
            // Beside the card, at the side with more room; over a hand card.
            var card = r is { } a ? new Rect2(a.Position - _windows.GlobalPosition, a.Size) : new Rect2(at - _windows.GlobalPosition, new(1, 1));
            var x = card.End.X + 14 + 232 < area.End.X ? card.End.X + 14 : card.Position.X - 14 - 232;
            if (x < area.Position.X + 4) x = Math.Clamp(card.GetCenter().X - 116, area.Position.X + 4, area.End.X - 236);
            box.Position = new Vector2(x, Math.Clamp(card.GetCenter().Y - box.Size.Y / 2, area.Position.Y + 6, Math.Max(area.Position.Y + 6, area.End.Y - box.Size.Y - 6))).Round();
        }
        box.Ready += Put;
        col.MinimumSizeChanged += Put;
        return box;
    }

    Control LogWindow()
    {
        var lines = Ui.Col(2);
        AddLines(lines, 0);
        var scroll = Ui.Scroll(Ui.Pad(lines, 12, 8));
        var p = new PanelContainer { ThemeTypeVariation = "Float", MouseFilter = MouseFilterEnum.Stop }.With(Ui.Col(0, Head(Ui.Row(8, Ui.Title("Duel Log", 13), Games(), Ui.Space(), Ui.IconButton("x", "Close Log", () => { _logOpen = false; Change(); }, Step.Small, "Ghost"))), scroll.Grow(true)));
        var r = Area();
        var phone = _form is "tall" or "low";
        var size = phone ? new Vector2(r.Size.X, r.Size.Y * .55f) : new(Math.Min(390, r.Size.X * .5f), r.Size.Y * .44f);
        p.Ready += () => { p.Size = size; p.Position = phone ? new(r.Position.X, r.Position.Y + (_form == "tall" ? 44 : 0)) : new(r.End.X - size.X - 12, r.Position.Y + r.Size.Y * .08f); Callable.From(() => { if (IsInstanceValid(scroll)) scroll.ScrollVertical = 1 << 20; }).CallDeferred(); };
        return p;
    }

    Control ViewWindow()
    {
        Control Row(string name, Control c) => Ui.Pair(name, c);
        void Set(Action a) { a(); Settings.Save(); Change(); }
        var col = Ui.Col(6, Row("Text Size", Ui.Choice([("S", "S"), ("M", "M"), ("L", "L")], PreviewText, t => { PreviewText = t; Change(); })), Ui.Line());
        foreach (var c in Rules.ViewRows()) col.AddChild(c);
        col.With(Row("Zone Labels", Ui.Switch(Settings.ZoneLabels, v => Set(() => Settings.ZoneLabels = v))), Row("Motion", Ui.Switch(Settings.Motion, v => Set(() => Settings.Motion = v))), Row("Confirm Phase Change", Ui.Switch(Settings.ConfirmPhase, v => Set(() => Settings.ConfirmPhase = v))));
        var p = new PanelContainer { ThemeTypeVariation = "Float", MouseFilter = MouseFilterEnum.Stop }.With(Ui.Col(0, Head(Ui.Row(8, Ui.Icon("eye", 15), Ui.Title("View", 13), Ui.Space(), Ui.Button("Reset", () => Set(() => { PreviewText = "M"; Settings.ZoneLabels = Settings.Motion = true; Settings.ConfirmPhase = false; Rules.ViewReset(); }), size: Step.Small, kind: "Ghost"), Ui.IconButton("x", "Close", () => { _viewOpen = false; Change(); }, Step.Small, "Ghost"))), Ui.Pad(col, 14, 10)));
        p.Ready += () => { p.Size = new(320, 0); var r = new Rect2(Vector2.Zero, _windows.Size); p.Position = _form is "tall" or "low" ? new(r.End.X - 324, 46) : new(r.End.X - 328, Math.Max(4, r.End.Y - p.GetCombinedMinimumSize().Y - 190)); };
        return p;
    }

    Control UndoWindow(J undo)
    {
        void Reply(bool allow) { _undo = null; _ = Quietly("duel.undo.reply", new Body { ["roomId"] = Room, ["allow"] = allow }); Change(); }
        var name = SeatName(undo["seat"].Int);
        var seen = undo["seen"].Bool;
        var dim = new ColorRect { Color = new(0, 0, 0, .45f), MouseFilter = MouseFilterEnum.Stop }.Fill();
        var box = Ui.Panel("Undo Request", Ui.Pad(Ui.Col(12, Ui.Row(10, Rooms.Face(name, 36), Ui.Col(0, Ui.Text(name, null, 14, 700), Ui.Muted("Take Back Last Move"))),
            Ui.Row(8, Ui.Chip(seen ? "Hidden Cards Seen" : "No Hidden Cards Seen", seen ? Ui.Tone.Bad : Ui.Tone.Good), Ui.Chip($"Undo {undo["used"].Int}")),
            Ui.Row(8, Ui.Button("Decline", () => Reply(false)).Do(b => b.Grow()), Ui.Button("Allow", () => Reply(true), primary: true).Do(b => b.Grow()))), 14, 14));
        box.CustomMinimumSize = new(Math.Min(420, App.Clear.Size.X - 16), 0); box.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        return dim.With(new CenterContainer { MouseFilter = MouseFilterEnum.Ignore }.Fill().With(box));
    }

    // Between two games of a match the side deck screen takes the duel's place.
    SideBoard? _side;
    DuelNext? _again;
    void Siding(bool on)
    {
        if (!on)
        {
            if (_side is not null && IsInstanceValid(_side)) _side.QueueFree();
            if (_again is not null && IsInstanceValid(_again)) _again.QueueFree();
            (_side, _again) = (null, null);
            return;
        }
        if (_side is not null && IsInstanceValid(_side)) { _side.Room(_state, Me); return; }
        if (_again is not null && IsInstanceValid(_again)) { _again.Room(_state, Me); return; }
        var first = Zones.From(FirstDeck);
        Task Ready(Zones deck, bool? goFirst) => Omnigrave.Play.Ask("room.ready", new Body { ["roomId"] = Room, ["deckName"] = "", ["deck"] = deck, ["errata"] = Settings.More.GetValueOrDefault("errata", "on"), ["goFirst"] = goFirst });
        Task Back() => Omnigrave.Play.Ask("room.unready", Here);
        if (!Rules.Sides)
        {
            _again = new DuelNext { Go = goFirst => Ready(first, goFirst), Unready = Back, Surrender = Surrender, Over = () => _form == "tall" || !IsInstanceValid(_field) ? 0 : Math.Max(0, GetGlobalRect().End.X - _field.GetGlobalRect().End.X) };
            _again.Room(_state, Me);
            AddChild(_again.Fill());
            return;
        }
        _side = LobbySide.Between(this);
        _side.Extra = () => Full ? new DuelAway(this) : null;
        _side.Room(_state, Me);
        AddChild(_side.Fill());
    }

    // ---- the held card of a phone ----
    Control? _big;
    void Hold(string key, bool on) => Big(on ? Rules.LookAt(key) : null, Table?.Anchor(key) ?? new Rect2(App.It.Size / 2, Vector2.One));
    /// <summary>A card held shows large on the side away from it, until it is let go.</summary>
    void Big(object? card, Rect2 a)
    {
        if (_big is not null && IsInstanceValid(_big)) _big.QueueFree();
        _big = null;
        if (card is null) return;
        var r = App.Clear;
        var box = Ui.Col(5);
        Rules.Preview(box, card);
        var p = new PanelContainer { ThemeTypeVariation = "Float", MouseFilter = MouseFilterEnum.Ignore }.With(Ui.Pad(box, 12, 12));
        Ui.Quiet(p);
        var wide = Math.Min(330, r.Size.X - 24);
        p.CustomMinimumSize = new(wide, 0);
        p.ClipContents = true;
        p.Modulate = Colors.Transparent;
        p.Ready += async () =>
        {
            // The text knows its height once it has its width.
            for (var i = 0; i < 2; i++) { p.Size = new(wide, 0); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); if (!IsInstanceValid(p)) return; }
            var high = Math.Min(p.GetCombinedMinimumSize().Y, r.Size.Y - 24);
            p.Size = new(wide, high);
            var x = _form == "tall" ? (r.Size.X - wide) / 2 : a.GetCenter().X < r.GetCenter().X ? r.Size.X - wide - 12 : 12;
            p.Position = r.Position + new Vector2(x, _form == "tall" ? a.GetCenter().Y > r.GetCenter().Y ? 12 : r.Size.Y - high - 12 : (r.Size.Y - high) / 2);
            p.Modulate = Colors.White;
        };
        App.It.AddChild(_big = p);
    }

    // ---- the Arena menu ----
    void Tools()
    {
        var shell = App.It.Shell;
        shell.Tools.Clear();
        if (Kept && (Parts.Contains("test") || int.TryParse(Parts.ElementAtOrDefault(1), out _))) shell.Tools.AddChild(Ui.Button(App.It.Size.X < 1100 ? "" : "Balance Test", () => Route.Go($"/{Game}/balance"), "scales", kind: "Glass").Do(t => t.TooltipText = t.AccessibilityName = "Balance Test"));
        if (Full || Kept && App.Phone) return;
        Button b = null!;
        b = Ui.Button("Arena", () => ArenaMenu(b), kind: "Glass");
        b.Icon = Look.Icon("chev", 14); b.IconAlignment = HorizontalAlignment.Right;
        shell.Tools.AddChild(b);
        shell.Tools.AddChild(new DuelAway(this));
    }

    void Options(Button from) => App.Menu(from, Ui.Col(0,
        App.MenuItem("Arena", () => Callable.From(() => ArenaMenu(null)).CallDeferred(), "sparkle"), App.MenuItem("Report a Problem", () => Callable.From(Report.Open).CallDeferred(), "flag"),
        App.MenuItem(Settings.Mute ? "Sound On" : "Sound Off", () => { Settings.Mute = !Settings.Mute; Settings.Save(); }, Settings.Mute ? "mute" : "sound"), App.MenuItem("Lobbies", () => Route.Go($"/{Game}/play"), "leave")), true);

    void ArenaMenu(Button? from)
    {
        if (Table is null) return;
        var col = Ui.Col(7);
        Control Row(string name, Control c, float wide = 150) { c.CustomMinimumSize = new(wide, 30); c.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; return Ui.Row(12, Ui.Text(name, null, 12).Do(l => l.Grow()), c); }
        void Fill()
        {
            col.Clear();
            void Set(Action a, bool again = false) { a(); Settings.Save(); if (again) Callable.From(Fill).CallDeferred(); }
            col.AddChild(Row("Scene", Ui.Select(ArenaData.All.Select(a => (a.Id, a.Name)), Settings.Arena, id => Set(() => Settings.Arena = id, true))));
            if (ArenaData.HasMini(Settings.Arena)) col.AddChild(Ui.Choice([(false, "Full Room"), (true, "Miniature")], Settings.Mini, m => Set(() => Settings.Mini = m), true));
            if (Table!.Eye.Box is null)
            {
                var tilt = Table.Tilt;
                Button View(string name, float t, bool on) => Ui.Button(name, () => { Table.Home(t); Settings.Save(); Callable.From(Fill).CallDeferred(); }).Do(b => { b.Grow(); if (on) b.AddThemeColorOverride("font_color", Look.Gold2); });
                col.AddChild(Ui.Row(6, View("Seated", 1, tilt > .99f), View("Arena", Tables.Seat.Scenic, Math.Abs(tilt - Tables.Seat.Scenic) < .01f), View("Default", Tables.Seat.Home, Math.Abs(tilt - Tables.Seat.Home) < .01f), View("Overhead", 0, tilt <= .01f)));
            }
            var zoom = Ui.Text($"{Mathf.RoundToInt(Table.Zoom * 100)}%", null, 12, 600).Do(l => { l.HorizontalAlignment = HorizontalAlignment.Center; l.Grow(); });
            col.AddChild(Ui.Row(6, Ui.IconButton("min", "Zoom Out", () => Table.ZoomBy(.89f)), zoom, Ui.IconButton("plus", "Zoom In", () => Table.ZoomBy(1.12f)), Ui.IconButton("undo", "Reset Camera", () => { Table.Home(); Callable.From(Fill).CallDeferred(); })));
            _turned = () => { if (IsInstanceValid(zoom)) zoom.Text = $"{Mathf.RoundToInt(Table.Zoom * 100)}%"; };
            if (Table.Eye.Box is null) col.AddChild(Row("Tilt", Ui.Slider(Table.Tilt, v => Table.Tilt = (float)v), 128));
            if (_form is "" or "wide" && !Kept) col.AddChild(Ui.Button(_railAway ? "Show Preview" : "Hide Preview", () => { PutRailAway(); Callable.From(Fill).CallDeferred(); }));
            // A camera to come back to, as the player keeps it.
            string Number(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            var kept = Settings.More.GetValueOrDefault("duel.camera", "").Split(' ').Select(v => float.TryParse(v, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : float.NaN).ToArray();
            col.AddChild(Ui.Row(6, Ui.Button("Save Camera", () => { var (t, z, p) = Table.Camera; Set(() => Settings.More["duel.camera"] = string.Join(' ', new[] { t, z, p.X, p.Y }.Select(Number)), true); }).Grow(),
                Ui.Button("Recall Camera", () => { Table.Camera = (kept[0], kept[1], new(kept[2], kept[3])); Set(() => { }, true); }).Grow().Do(b => b.Disabled = kept.Length != 4 || kept.Any(float.IsNaN))));
            foreach (var c in Rules.ArenaRows()) col.AddChild(c);
            col.AddChild(Row("Animation Speed", Ui.Select(new[] { .5, .75, 1, 1.25, 1.5, 2 }.Select(s => (s, s.ToString(System.Globalization.CultureInfo.InvariantCulture) + "×")), Settings.Speed, s => Set(() => Settings.Speed = s))));
            col.AddChild(Row("Quality", Ui.Select([(0, "Low"), (1, "Medium"), (2, "High"), (3, "Cinematic")], Settings.Quality, q => Set(() => Settings.Quality = q))));
            col.AddChild(Row("Frame Rate", Ui.Select([(0, "Auto"), (30, "30 FPS"), (60, "60 FPS"), (120, "120 FPS")], Settings.Frames, f => Set(() => Settings.Frames = f))));
            col.AddChild(Row("Card Finish", Ui.Select([("paper", "Paper"), ("sleeve", "Sleeve"), ("foil", "Foil")], Settings.More.GetValueOrDefault("finish", "paper"), f => { Set(() => Settings.More["finish"] = f); Table.Finish = f switch { "sleeve" => 1, "foil" => 2, _ => 0 }; Change(); })));
            col.AddChild(Row("Calm Scene", Ui.Switch(Settings.Calm, v => Set(() => Settings.Calm = v)), 38));
            col.AddChild(Row("Sound", Ui.Switch(!Settings.Mute, v => Set(() => Settings.Mute = !v)), 38));
            foreach (var (name, get, set) in new (string, double, Action<double>)[] { ("Volume", Settings.Volume, v => Settings.Volume = v), ("Music", Settings.Music, v => Settings.Music = v), ("Ambience", Settings.Ambience, v => Settings.Ambience = v), ("Effects", Settings.Effects, v => Settings.Effects = v), ("Combat", Settings.Combat, v => Settings.Combat = v), ("Abilities", Settings.Abilities, v => Settings.Abilities = v), ("Interface", Settings.Interface, v => Settings.Interface = v) })
                col.AddChild(Row(name, Ui.Slider(get, set).Do(s => s.DragEnded += _ => Settings.Save()), 128));
            foreach (var b in col.FindChildren("*", "Button", true, false)) b.SetMeta("stays", true);
        }
        Fill();
        var scroll = Ui.Scroll(Ui.Pad(col, 12, 12));
        scroll.CustomMinimumSize = new(300, Math.Min(col.GetCombinedMinimumSize().Y + 24, App.Clear.Size.Y - 70));
        if (from is not null) App.Menu(from, scroll, width: 300);
        else App.Dialog("Arena", scroll, 320);
    }
}
