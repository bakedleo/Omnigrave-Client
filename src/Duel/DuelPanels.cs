using Godot;
using Omnigrave.Tables;

namespace Omnigrave.Duel;

/// <summary>A dark plate with cut corners over the table. `Lit`: the gold edge of whose turn it is.</summary>
public partial class CutBox : StyleBox
{
    public Color Edge = Look.Edge;
    public bool Lit;
    public float Cut = 10;
    static Vector2[] Shape(Rect2 r, float c) => [r.Position + new Vector2(c, 0), new(r.End.X - c, r.Position.Y), new(r.End.X, r.Position.Y + c), new(r.End.X, r.End.Y - c), new(r.End.X - c, r.End.Y), new(r.Position.X + c, r.End.Y), new(r.Position.X, r.End.Y - c), new(r.Position.X, r.Position.Y + c)];
    public override void _Draw(Rid on, Rect2 r)
    {
        if (r.Size.X < 3 * Cut || r.Size.Y < 3 * Cut) return;
        var edge = Lit ? Look.Gold2 : Edge;
        RenderingServer.CanvasItemAddPolygon(on, Shape(r, Cut), [edge]);
        var inside = Lit ? new Rect2(r.Position + new Vector2(5, 1), r.Size - new Vector2(6, 2)) : r.Grow(-1);
        Color top = Look.Mix(Look.PlateHi, Look.Pn, .4f), low = Look.Mix(Look.Pn, Look.Bg0, .6f);
        var s = Shape(inside, Cut - .4f);
        RenderingServer.CanvasItemAddPolygon(on, s, [.. s.Select(p => top.Lerp(low, Mathf.Clamp((p.Y - inside.Position.Y) / inside.Size.Y, 0, 1)))]);
    }
    public override Rect2 _GetDrawRect(Rect2 r) => r;
}

/// <summary>The panels round the table.</summary>
public partial class DuelScreen
{
    Control _field = null!, _hud = null!, _windows = null!;
    PanelContainer? _rail;
    readonly VBoxContainer?[] _plates = new VBoxContainer?[2];
    readonly PanelContainer?[] _plateBoxes = new PanelContainer?[2];
    PanelContainer? _question;
    VBoxContainer? _topBar, _asking, _card, _order, _foot, _section;
    HBoxContainer? _cardHead, _orderHead;
    Control? _over;
    bool _logOpen, _viewOpen;
    Action? _turned;

    static StyleBox Side(int l, int t, int r, int b, Color? fill = null) { var s = new StyleBoxFlat { BgColor = fill ?? Look.Pn, BorderColor = Look.Line, BorderWidthLeft = l, BorderWidthTop = t, BorderWidthRight = r, BorderWidthBottom = b }; return s; }
    static PanelContainer Boxed(StyleBox s, Control? inside = null) { var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", s); return inside is null ? p : p.With(inside); }

    /// <summary>Lays out the screen for its shape. The panels are filled by Paint.</summary>
    void Frame()
    {
        _rail = null; _question = null; _asking = _card = _order = _foot = _section = null; _cardHead = _orderHead = null; _over = null; _logLines = null; _logScroll = null;
        _besideRail.Clear(); _grip = null;
        _field = new Control { MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
        _hud = new Control { MouseFilter = MouseFilterEnum.Ignore }.Fill();
        _windows = new Control { MouseFilter = MouseFilterEnum.Ignore }.Fill();
        if (_form == "tall") Tall(); else if (_form == "low") Low(); else { Wide(); MoveRail(); PlaceRail(); }
        _field.AddChild(_hud);
        if (Rules?.Over() is { } over) _hud.AddChild(_over = over.Fill());
        AddChild(_windows);
        if (Full) { var gone = new DuelAway(this); gone.SetAnchorsPreset(LayoutPreset.CenterTop); gone.GrowHorizontal = GrowDirection.Both; gone.OffsetTop = 8; _hud.AddChild(gone); }
        _field.Resized += Seat;
        Tools();
    }

    // A window or tablet: the plates lie on the table, the rail stands at the right.
    private protected virtual void Wide()
    {
        var wide = RailWide;
        _field.AnchorBottom = 1;
        _besideRail.Add(_field);
        AddChild(_field);
        foreach (var top in new[] { true, false })
        {
            var i = top ? 1 : 0;
            var box = Boxed(LookTheme.Pad(new CutBox(), 13, 9), _plates[i] = Ui.Col(0));
            box.AnchorTop = box.AnchorBottom = top ? 0 : 1;
            box.OffsetLeft = 12; box.OffsetTop = box.OffsetBottom = top ? 12 : -12;
            box.GrowVertical = top ? GrowDirection.End : GrowDirection.Begin;
            box.CustomMinimumSize = new(Rules.PlateWide(App.It.Size.X - wide), 0);
            _hud.AddChild(_plateBoxes[i] = box);
        }
        _question = Boxed(LookTheme.Pad(new CutBox(), 15, 12), _asking = Ui.Col(8));
        _question.AnchorLeft = _question.AnchorRight = _question.AnchorTop = _question.AnchorBottom = 1;
        _question.OffsetRight = _question.OffsetLeft = _question.OffsetBottom = _question.OffsetTop = -12;
        _question.GrowHorizontal = _question.GrowVertical = GrowDirection.Begin;
        // Words that wrap know their height only once they have a width: the panel closes up again then.
        var asks = _question;
        asks.MinimumSizeChanged += () => Callable.From(() => { if (IsInstanceValid(asks) && Calm("question")) asks.ResetSize(); }).CallDeferred();
        _hud.AddChild(_question);

        if (RailAway) { Bare(); return; }
        _rail = Boxed(Side(1, 0, 0, 0));
        _rail.MouseFilter = MouseFilterEnum.Stop;
        var col = Ui.Col(0);
        _cardHead = Ui.Row(4);
        _card = Ui.Col(5);
        _orderHead = Ui.Row(0);
        _order = Ui.Col(0);
        _section = Ui.Col(0);
        _foot = Ui.Col(0);
        var waits = Ui.Scroll(_order);
        waits.SizeFlagsVertical = SizeFlags.Fill;
        var order = _order;
        void Stand() { if (IsInstanceValid(order) && IsInstanceValid(waits)) waits.CustomMinimumSize = new(0, Math.Min(order.GetCombinedMinimumSize().Y, App.It.Size.Y * .24f)); }
        order.Resized += Stand;
        // Words that wrap know their height only once they have their width.
        order.MinimumSizeChanged += () => Callable.From(Stand).CallDeferred();
        // The bar always has its room, taken from the margin: if it came and went, the picture would make room for it and it would go again, for ever.
        var card = Ui.Scroll(Ui.Pad(_card, 12, 10, App.Touch ? 12 : 6, 10)).Grow(true);
        if (card.VerticalScrollMode == ScrollContainer.ScrollMode.Auto) card.VerticalScrollMode = ScrollContainer.ScrollMode.Reserve;
        if (Rules.LogInRail)
        {
            _order = null; waits.Free();
            _logged = 0;
            waits = _logScroll = Following(Ui.Scroll(Ui.Pad(_logLines = Ui.Col(2), 12, 8))).Grow(true);
            card.SizeFlagsStretchRatio = 2.3f;
        }
        var below = Ui.Col(0, Head(_orderHead), waits);
        col.With(Head(_cardHead), card, _section, Boxed(Side(0, 1, 0, 0), below).Do(b => { if (Rules.LogInRail) b.Grow(true); }), _foot);
        AddChild(_rail.With(col));
    }

    static PanelContainer Head(HBoxContainer row) => Boxed(LookTheme.Pad(Side(0, 0, 0, 1, Look.Head), 11, 0), row).High(34).Do(p => p.SetMeta("head", true));

    /// <summary>The panels' color goes on to the edges of the glass, under the island and the home bar.</summary>
    void Edges(float rail)
    {
        if (!Full) return;
        var on = new Control { MouseFilter = MouseFilterEnum.Ignore }.Fill();
        on.Draw += () =>
        {
            var (_, t, r, b) = App.Safe;
            var (w, h) = (on.Size.X, on.Size.Y);
            if (rail == 0) { on.DrawRect(new(0, -t, w, t), Look.Pn); on.DrawRect(new(0, h, w, b), Look.Pn); }
            else { on.DrawRect(new(w, -t, r, h + t + b), Look.Pn); on.DrawRect(new(w - rail, h, rail, b), Look.Pn); }
        };
        AddChild(on);
    }

    // A phone held upright: a strip for each player, the table between them, the phases and End Turn at the foot.
    private protected virtual void Tall()
    {
        var col = Ui.Col(0).Fill();
        var line = Ui.Row(0);
        _plateBoxes[1] = Boxed(Side(0, 0, 0, 1), Ui.Col(0, line.High(40), _topBar = Ui.Col(0)));
        line.With(_plates[1] = Ui.Col(0).Grow(), Ui.Pad(_orderHead = Ui.Row(2), 0, 0, 8, 0));
        _plateBoxes[0] = Boxed(Side(0, 1, 0, 0), _plates[0] = Ui.Col(0).High(40));
        _foot = Ui.Col(0);
        _question = Boxed(LookTheme.Pad(Side(0, 1, 0, 0), 12, 8), _asking = Ui.Col(6));
        Edges(0);
        // The question's room is always the same, or the table would change its size with every question. A longer one takes the phases and the own strip up with it, so that the life always shows.
        var room = new Control { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new(0, Rules.AskRoom) };
        _question.CustomMinimumSize = new(0, Rules.AskRoom);
        var (foot, own, below) = (_foot, _plateBoxes[0]!, Ui.Col(0, _plateBoxes[0], _foot, _question));
        void Room() => room.CustomMinimumSize = new(0, Rules.AskRoom + foot.GetCombinedMinimumSize().Y + own.GetCombinedMinimumSize().Y);
        foot.MinimumSizeChanged += Room;
        own.MinimumSizeChanged += Room;
        own.Ready += Room;
        room.AddChild(below);
        below.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        below.GrowVertical = GrowDirection.Begin;
        AddChild(col.With(_plateBoxes[1], _field.Grow(true), room));
    }

    // Held sideways: the table fills the height, a narrow rail has both players, the phases and the question.
    private protected virtual void Low()
    {
        const float wide = 212;
        _field.AnchorRight = _field.AnchorBottom = 1; _field.OffsetRight = -wide;
        AddChild(_field);
        Edges(wide);
        _rail = Boxed(Side(1, 0, 0, 0));
        _rail.MouseFilter = MouseFilterEnum.Stop;
        _rail.AnchorLeft = _rail.AnchorRight = _rail.AnchorBottom = 1; _rail.OffsetLeft = -wide;
        _plateBoxes[1] = Boxed(Side(0, 0, 0, 1), _plates[1] = Ui.Col(0).High(46));
        _plateBoxes[0] = Boxed(Side(0, 1, 0, 0), _plates[0] = Ui.Col(0).High(46));
        _foot = Ui.Col(0);
        _question = Boxed(LookTheme.Pad(new StyleBoxEmpty(), 10, 6), Ui.Scroll(_asking = Ui.Col(6))).Grow(true);
        AddChild(_rail.With(Ui.Col(0, _plateBoxes[1], Ui.Pad(_orderHead = Ui.Row(6).High(34), 10, 0), _foot, _question, _plateBoxes[0])));
    }

    /// <summary>The table fits into what the panels leave of the window.</summary>
    void Seat()
    {
        if (Table is null || !IsInsideTree() || _field is null) return;
        if (Table.Pad.GetParent() != _field) { Table.Pad.GetParent()?.RemoveChild(Table.Pad); _field.AddChild(Table.Pad); _field.MoveChild(Table.Pad, 0); }
        var view = GetViewport().GetVisibleRect().Size;
        var r = _field.GetGlobalRect();
        if (r.Size.X < 10 || r.Size.Y < 10) return;
        Table.Eye.Open = new(r.Position / view, r.Size / view);
        Table.HandRoom = Form == "" || Form == "wide" ? Math.Max(.38f, (r.Size.X - 2 * (Math.Max(Rules.PlateWide(r.Size.X), QuestionWide) + 20)) / r.Size.Y) : r.Size.X / r.Size.Y * .97f;
        Table.HandClear = Form == "tall";
        Table.HandScale = Form == "tall" ? Kept || App.Clear.Size.X >= 600 ? 1.1f : 1.42f : Form == "low" ? 1.14f : 1;
        // Another shape of table for another shape of screen.
        _dirty = true;
    }

    // ---- what fills them ----
    private protected virtual void Paint()
    {
        if (Rules is null || _field is null) return;
        for (var i = 0; i < 2; i++) PaintPlate(i);
        PaintQuestion();
        Preview();
        PaintRail();
        PaintWindows();
    }

    // The newest number still rising by seat, and how many stand under each other: the next one starts below it, wherever it is by then.
    readonly (Label? Last, int Row)[] _rising = new (Label?, int)[2];
    void Float(int seat, int n)
    {
        if (!Settings.Motion || _plateBoxes[seat == Me ? 0 : 1] is not { } box) return;
        var l = Ui.Text((n > 0 ? "+" : "") + n.ToString("N0"), n > 0 ? Look.Green : Look.Red2, 17, 800);
        l.AddThemeColorOverride("font_outline_color", new(0, 0, 0, .8f)); l.AddThemeConstantOverride("outline_size", 6);
        _windows.AddChild(l);
        // Upright the buttons stand in the opponent's plate: there it rises below them.
        var at = box.GlobalPosition + new Vector2(box.Size.X - 50, _form == "tall" && seat != Me ? box.Size.Y + 28 : 14);
        // It rises by 26 and stays in the window.
        at.Y = Math.Max(at.Y, 30);
        var (last, row) = _rising[seat];
        row = last is not null && IsInstanceValid(last) && !last.IsQueuedForDeletion() ? row + 1 : 0;
        if (row > 0) at = new(at.X - 78 * (row / 3), row % 3 == 0 ? at.Y : Math.Max(at.Y, last!.GlobalPosition.Y + last.GetCombinedMinimumSize().Y + 3));
        _rising[seat] = (l, row);
        l.GlobalPosition = new(Math.Min(at.X, GetViewportRect().Size.X - l.GetCombinedMinimumSize().X - 6), at.Y);
        var t = l.CreateTween().SetParallel();
        t.TweenProperty(l, "position:y", l.Position.Y - 26, 1.3 / Settings.Speed).SetEase(Tween.EaseType.Out);
        t.TweenProperty(l, "modulate:a", 0f, .4).SetDelay(.9 / Settings.Speed);
        t.Chain().TweenCallback(Callable.From(l.QueueFree));
    }

    /// <summary>Something over the table for a moment, such as dice: on the own half for side 1, on the other for -1.</summary>
    public void Toast(Control what, int side)
    {
        if (_hud is null || !IsInstanceValid(_hud)) { what.Free(); return; }
        Ui.Quiet(what);
        _hud.AddChild(what);
        what.AnchorLeft = what.AnchorRight = .5f; what.AnchorTop = what.AnchorBottom = side > 0 ? .6f : .32f;
        what.GrowHorizontal = GrowDirection.Both; what.GrowVertical = GrowDirection.Both;
        var t = what.CreateTween();
        t.TweenProperty(what, "modulate:a", 1f, .15).From(0f);
        t.TweenInterval(1.2 / Settings.Speed);
        t.TweenProperty(what, "modulate:a", 0f, .25);
        t.TweenCallback(Callable.From(what.QueueFree));
    }

    readonly double[] _lifeShown = [-1, -1];
    void PaintPlate(int i)
    {
        if (_plates[i] is not { } col) return;
        var seat = i == 0 ? Me : 1 - Me;
        var phone = _form is "tall" or "low";
        var turn = TurnSeat == seat;
        var own = Rules.OwnPlate(seat, phone, Away(seat), Over is null && Left(seat) is { } time ? $"{time / 60}:{time % 60:00}" : "", _runs[seat]);
        if (own is null || own.GetParent() != col) { if (own?.GetParent() is { } was) was.RemoveChild(own); col.Clear(); if (own is not null) col.AddChild(own); }
        if (_plateBoxes[i]!.GetThemeStylebox("panel") is CutBox cut) { cut.Lit = turn; _plateBoxes[i]!.QueueRedraw(); }
        else _plateBoxes[i]!.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = Look.Pn, BorderColor = turn ? Look.Gold2 : Look.Line, BorderWidthLeft = turn ? 4 : 0, BorderWidthTop = turn ? 0 : i == 0 ? 1 : 0, BorderWidthBottom = !turn && i == 1 ? 1 : 0 });
        if (own is not null) return;
        var name = Ui.Title(SeatName(seat).ToUpperInvariant(), phone ? 13 : 12, turn ? Look.Gold2 : Look.Gold);
        name.ClipText = true; name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        var row = Ui.Row(6, name.Grow(), Away(seat) ? Ui.Caps("Away", Look.Gold) : null, Over is null && Left(seat) is { } left ? Ui.Text($"{left / 60}:{left % 60:00}", left <= 15 ? Look.Red2 : _runs[seat] ? Look.Text : Look.Muted, 12, 700) : null);
        if (Rules.Plate(seat, col)) { col.AddChild(row); col.MoveChild(row, 0); return; }
        var life = Rules.Life(seat);
        var words = Ui.Row(4, Ui.Text(Board is null ? "" : life.ToString("N0"), Look.Bright, phone ? 21 : (int)Math.Clamp(App.It.Size.X * .0165f, 21, 29), 700), _form == "low" && (Away(seat) || Left(seat) is not null) ? null : Ui.Text(Board is null ? "" : Rules.LifeName, Look.Muted, 11, 600).Do(l => l.SizeFlagsVertical = SizeFlags.ShrinkEnd));
        words.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        if (phone) { name.SizeFlagsHorizontal = SizeFlags.Fill; name.CustomMinimumSize = new(Math.Min(_form == "tall" ? 110 : Away(seat) || Left(seat) is not null ? 72 : 84, name.GetThemeFont("font").GetStringSize(name.Text, fontSize: Look.Px(13)).X + 4), 0); }
        var extra = col.GetChildren().OfType<Control>().ToList();
        foreach (var e in extra) col.RemoveChild(e);
        // The own strip of an upright phone has room beside the life; elsewhere what the game adds stands below.
        var beside = _form == "tall" && i == 0;
        if (phone) col.AddChild(Ui.Pad(Ui.Row(12, [row.Do(r => r.SizeFlagsHorizontal = SizeFlags.Fill), words, .. beside && extra.Count > 0 ? extra.Prepend(Ui.Space()) : []]), 12, beside && extra.Count > 0 ? 4 : 0).Grow(true)); else { col.AddChild(row); col.AddChild(words); }
        var bar = new LifeBar { Mine = i == 0, Part = _lifeShown[i] < 0 ? life / (float)Math.Max(1, Rules.FullLife) : (float)_lifeShown[i], CustomMinimumSize = new(0, phone ? 3 : 3) };
        var to = Mathf.Clamp(life / (float)Math.Max(1, Rules.FullLife), 0, 1);
        _lifeShown[i] = to;
        if (Math.Abs(bar.Part - to) > .001f) bar.CreateTween().TweenProperty(bar, nameof(LifeBar.Part), to, .5); else bar.Part = to;
        if (_form == "tall" && i == 1 && _topBar is not null) { _topBar.Clear(); _topBar.AddChild(bar); }
        else col.AddChild(phone ? bar : Ui.Pad(bar, 0, 5, 0, 1));
        if (!beside) foreach (var e in extra) col.AddChild(phone ? Ui.Pad(e, 12, 5) : e);
    }

    // The turn timer: seconds left by seat when they were sent, and whose clock runs.
    readonly double?[] _left = new double?[2];
    readonly bool[] _runs = new bool[2];
    double _sentAt;
    int _second = -1;
    public static double Seconds => Time.GetTicksMsec() / 1000.0;
    void Clock(J b)
    {
        for (var i = 0; i < 2; i++) (_left[i], _runs[i]) = (b["left"][i].IsNumber ? b["left"][i].Num : null, false);
        foreach (var s in b["running"]) if (s.Int is 0 or 1) _runs[s.Int] = true;
        _sentAt = Seconds; _second = -1;
        _dirty = true;
    }
    int? Left(int seat) => _left[seat] is { } at ? (int)Math.Ceiling(Math.Max(0, at - (_runs[seat] ? Seconds - _sentAt : 0))) : null;
    void Tick()
    {
        if (!_runs[0] && !_runs[1] || (int)Seconds == _second) return;
        _second = (int)Seconds;
        for (var i = 0; i < 2; i++) PaintPlate(i);
        if (!Watching && _runs[Me] && Left(Me) is <= 10 and > 0) Sound.Play("tick");
    }

    Label Said(string text) => Ui.Title(text, 15, Look.Gold).Do(l => l.AutowrapMode = TextServer.AutowrapMode.WordSmart);

    float QuestionWide => Math.Clamp(_field.Size.X * .5f - _field.Size.Y * .36f - 16, 228, 302);
    /// <summary>Breaks wrapping words here and now: a label only knows its height a frame after its width, and the panel would open too high.</summary>
    static void Wrap(Node from, float wide)
    {
        foreach (var l in from.FindChildren("*", "Label", true, false).OfType<Label>())
        {
            if (l.AutowrapMode == TextServer.AutowrapMode.Off) continue;
            using var lines = new TextParagraph { Width = wide - (l.GetParent() is HBoxContainer ? 64 : 0) };
            lines.AddString(l.Text, l.GetThemeFont("font"), l.GetThemeFontSize("font_size"));
            l.AutowrapMode = TextServer.AutowrapMode.Off;
            l.Text = string.Join('\n', Enumerable.Range(0, lines.GetLineCount()).Select(i => { var r = lines.GetLineRange(i); return l.Text[r.X..Math.Min(r.Y, l.Text.Length)].TrimEnd(); }));
        }
    }

    const int EndWide = 132, EndGap = 10;
    string _saying = "";
    void PaintQuestion()
    {
        if (_asking is not { } slot || _question is null) return;
        var writes = slot.FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().Any(e => e.PlaceholderText == "Chat" && e.HasFocus());
        slot.Clear();
        // Filled before it hangs in the tree, so that its words are broken before anyone asks how high they are.
        var col = Ui.Col(_form == "" || _form == "wide" ? 8 : 6);
        var window = Prompt is not null && _undo is null && Rules.Window() is not null;
        var (hide, beside) = (false, false);
        if (Offline || Restoring || View.None) col.AddChild(Said(View.None && !Offline ? "Setting Up" : "Reconnecting"));
        else if (_undoAsked) col.AddChild(Said("Undo Asked"));
        else if (Prompt is not null && !window) { if (Rules.Quiet) hide = true; else Rules.Question(col); }
        else if (Prompt is not null) hide = true;
        else if (Over is { } over) PaintEnd(col, over);
        else if (Watching)
        {
            col.AddChild(Said("Watching"));
            var lines = Ui.Col(2);
            foreach (var (name, text) in _chat.TakeLast(8)) lines.AddChild(Ui.Row(5, Ui.Text(name, Look.Gold, 12, 700), Ui.Text(text, null, 12, 500, true)));
            col.AddChild(lines);
            // The duel goes on while something is being written.
            var say = Ui.Input("Chat", _saying, t => _saying = t);
            say.MaxLength = 200;
            say.TextSubmitted += t => { if (t.Trim() == "") return; _ = Quietly("room.chat", new Body { ["roomId"] = Room, ["text"] = t.Trim() }); say.Text = _saying = ""; };
            col.AddChild(say);
            if (writes) { say.Ready += () => { say.GrabFocus(); say.CaretColumn = _saying.Length; }; }
        }
        else if (Rules.Busy && _form is not ("tall" or "low")) hide = true;
        else col.AddChild(Said("Waiting").Do(l => l.Modulate = new(1, 1, 1, .75f)));
        var phone = _form is "tall" or "low";
        if (phone && !Watching && Over is null && Rules.Passing(true) is { } pass) { col.AddChild(pass); hide = false; }
        if (phone && Over is null && !Watching && Rules.EndTurn is { } end && _undo is null) { 
            var stop = Ui.Button(Rules.EndName, end, primary: true, size: Step.Large);
            // Upright it stands beside the question, at the foot.
            if (_form == "low") col.AddChild(Ui.Row(8, stop.Grow()));
            else { stop.Wide(EndWide); stop.SizeFlagsVertical = SizeFlags.ShrinkEnd; beside = true; col = Ui.Col(0, Ui.Row(EndGap, col.Grow(), stop)); }
            hide = false;
        }
        _question.Visible = !hide || phone;
        Wrap(col, _form == "tall" ? App.It.Size.X - 28 - (beside ? EndWide + EndGap : 0) : _form == "low" ? 184 : QuestionWide - 34);
        slot.AddChild(col);
        if (phone) return;
        _question.CustomMinimumSize = new(QuestionWide, 0);
        _question.ResetSize();
        // Words that wrap know their height only once they have a width.
        Callable.From(() => { if (_question is { } q && IsInstanceValid(q)) q.ResetSize(); }).CallDeferred();
    }

    void PaintEnd(VBoxContainer col, J over)
    {
        int? winner = over["winner"].None || over["winner"].Raw == "null" ? null : over["winner"].Int;
        col.AddChild(Said(winner is null ? "Draw" : Watching ? $"{SeatName(winner.Value)} Won" : winner == Me ? "Victory" : "Defeat"));
        if (EndWords(over["reason"].Str) is { Length: > 0 } why) col.AddChild(Ui.Lines(why, Look.Muted, 12));
        // The server does not count the game of someone who leaves, and a match given up early has no score that fits its winner.
        int Won(int seat) => _state["wins"][seat].Int + (winner == seat && _counted == Counted ? 1 : 0);
        if (!over["more"].Bool && _state["bestOf"].IntOr(1) > 1 && winner is { } w && Won(w) > Won(1 - w)) col.AddChild(Ui.Text($"Match {Won(Me)}-{Won(1 - Me)}", Look.Muted, 12));
        // Held sideways the numbers may need scrolling: the way out stands before them.
        var narrow = _form == "low";
        if (narrow) Leave();
        if (over["stats"]["counts"] is { IsList: true } stats)
        {
            var grid = new GridContainer { Columns = 3 };
            if (_form == "tall" && App.It.Size.X >= 600) { grid.Wide(340); grid.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; } else grid.Grow();
            grid.AddThemeConstantOverride("h_separation", narrow ? 7 : 12); grid.AddThemeConstantOverride("v_separation", 3);
            static Label Right(Label l) { l.HorizontalAlignment = HorizontalAlignment.Right; l.SizeFlagsHorizontal = SizeFlags.Fill; return l; }
            var played = TimeSpan.FromSeconds(over["stats"]["seconds"].Num);
            var time = played.TotalSeconds < 1 ? "" : " · " + played.ToString(played.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss");
            grid.With(Ui.Text($"Turn {over["stats"]["turns"].Int}{time}", Look.Muted, 12).Do(l => l.Grow()), Right(Ui.Text(Watching ? SeatName(Me) : "You", Look.Gold, 12, 600)), Right(Ui.Text(Watching ? SeatName(1 - Me) : "Opponent", Look.Gold, narrow ? 11 : 12, 600)));
            foreach (var s in stats)
            {
                var (mine, theirs) = (s["seats"][Me].Int, s["seats"][1 - Me].Int);
                Label Count(int n, int other) => Right(Ui.Text(n.ToString("N0"), n > other ? Look.Gold2 : null, 12, n > other ? 700 : 500));
                grid.With(Ui.Text(TitleCase(s["label"].Str), Look.Muted, narrow ? 11 : 12).Do(l => { if (!narrow) return; l.Grow(); l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; }), Count(mine, theirs), Count(theirs, mine));
            }
            col.AddChild(grid);
        }
        if (!narrow) Leave();
        void Leave()
        {
            if (over["more"].Bool) { if (!Watching && !_next) col.AddChild(Ui.Button("Next Game", () => { _next = true; Change(); }, primary: true)); }
            else { var gone = _state["phase"].Str == "over" && !_lobby; col.AddChild(Ui.Button(gone ? "Play" : "Lobby", () => Route.Go(gone ? $"/{Game}/play" : $"/{Game}/lobby/{Room}"), primary: true)); }
        }
    }

    static string EndWords(string reason) => reason switch
    {
        "surrender" or "surrendered" => "By surrender", "timeout" or "time" => "Out of time", "disconnect" or "left" or "claim" => "The other player left", "" => "", _ => reason.Contains(' ') ? reason : ""
    };

    // Sizes that depend on each other may go back and forth for ever within one frame, until the engine's list of calls is full and the app ends.
    readonly Dictionary<string, (ulong Frame, int Times)> _calm = [];
    bool Calm(string what)
    {
        var frame = Engine.GetProcessFrames();
        var n = _calm.TryGetValue(what, out var was) && was.Frame == frame ? was.Times + 1 : 1;
        _calm[what] = (frame, n);
        if (n == 30) GD.Print("sizes: the ", what, " finds no rest at ", App.It.Size);
        return n < 30;
    }

    /// <summary>The previewed card, in the rail or in the large view of a phone.</summary>
    void Preview()
    {
        if (_card is null || Rules is null) return;
        _cardHead!.Clear();
        var image = Rules.PreviewImage(Viewed);
        _cardHead.With(Ui.Title("Card Preview", 13).Do(l => l.Grow()));
        if (Viewed is not null) Rules.PreviewHead(_cardHead, Viewed);
        if (image != "") _cardHead.AddChild(Ui.IconButton("zoom", "Zoom", () => Zoom(image), Step.Small, "Ghost"));
        _card.Clear();
        Rules.Preview(_card, Viewed);
        if (_card.GetParent()?.GetParent() is ScrollContainer s) { s.ScrollVertical = 0; Fit(s); }
    }

    /// <summary>The picture gives way to the text, down to a size that still shows which card it is: then nothing has to scroll.</summary>
    void Fit(ScrollContainer s)
    {
        if (_card!.GetChildren().OfType<CardArt>().FirstOrDefault() is not { } art) return;
        var (full, box) = (art.CustomMinimumSize, _card);
        void Shrink()
        {
            if (!IsInstanceValid(art) || !art.IsInsideTree() || !IsInstanceValid(s) || s.Size.Y < 1) return;
            var rest = ((Control)box.GetParent()).GetCombinedMinimumSize().Y - art.CustomMinimumSize.Y;
            var tall = MathF.Floor(Math.Clamp(s.Size.Y - rest, Math.Min(110, full.Y), full.Y));
            // Whole points, and larger again only with room to spare: rounding alone would send it back and forth.
            var now = art.CustomMinimumSize.Y;
            if ((tall < now - .5f || tall > now + 1.5f) && Calm("preview")) art.CustomMinimumSize = new(MathF.Round(full.X * tall / full.Y), tall);
        }
        // Words that wrap know their height only once they have their width.
        Action Soon = () => { Calm("bar"); Callable.From(Shrink).CallDeferred(); };
        box.MinimumSizeChanged += Soon;
        s.Resized += Soon;
        var heard = true;
        art.TreeExiting += () => { if (!heard) return; heard = false; box.MinimumSizeChanged -= Soon; if (IsInstanceValid(s)) s.Resized -= Soon; };
        Shrink();
        Soon();
    }

    /// <summary>A card's picture as large as the window allows.</summary>
    public static void Zoom(string image)
    {
        var high = Math.Min(App.It.Size.Y - 90, 820);
        var art = new CardArt(image) { CustomMinimumSize = new(Math.Min(high * .72f, App.It.Size.X - 40), high) };
        Action close = () => { };
        close = App.Dialog(null, art.Do(a => { a.MouseFilter = MouseFilterEnum.Stop; a.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }) close(); }; }), art.CustomMinimumSize.X);
    }

    void PaintRail()
    {
        if (_orderHead is { } head)
        {
            head.Clear();
            var phone = _form is "tall" or "low";
            var log = !phone && Rules.LogInRail;
            if (log) head.With(Ui.Title("Duel Log", 13), Games() is { } games ? Ui.Pad(games, 8, 0, 0, 0) : null, Ui.Space());
            else if (!phone) head.With(Ui.Title("Resolution", 13), Ui.Text($"· {Rules.Waiting}", Look.Text, 13, 600).Do(l => l.Text = " " + l.Text), Ui.Space());
            else head.AddChild(Ui.Space());
            Button Small(string icon, string tip, Action act, bool can = true) => Ui.IconButton(icon, tip, act, Step.Small, "Ghost").Do(b => { b.Disabled = !can; if (!can) b.Modulate = new(1, 1, 1, .45f); });
            var playing = !Watching && Over is null;
            Button eye = null!;
            head.AddChild(eye = Small("eye", "View", () => { _viewOpen = !_viewOpen; Change(); }));
            if (playing) head.With(Small("undo", "Undo", Undo, CanUndo), Small("surrender", "Surrender", Surrender));
            if (phone) { Button gear = null!; head.AddChild(gear = Small("gear", "Options", () => Options(gear))); }
            if (!log) head.AddChild(new Button { Text = "Log", ThemeTypeVariation = "Ghost", CustomMinimumSize = new(32, 28), MouseDefaultCursorShape = CursorShape.PointingHand }.Do(b => { b.Ready += () => b.Tight(3); b.AddThemeColorOverride("font_color", Look.Gold); b.AddThemeFontSizeOverride("font_size", Look.Px(12)); b.Pressed += () => { _logOpen = !_logOpen; Change(); }; }));
        }
        if (_order is { } order)
        {
            order.Clear();
            Rules.Order(order);
            if (order.GetChildCount() == 0) order.AddChild(Ui.Pad(Ui.Muted("No pending effects", 12), 12, 12));
            order.EmitSignal(Control.SignalName.Resized);
        }
        PaintLog();
        if (_section is { } section) { section.Clear(); if (Rules.Section() is { } own) section.AddChild(own); }
        if (_foot is not { } foot) return;
        foot.Clear();
        var low = _form is "tall" or "low";
        if (!low && !Watching && Over is null && Rules.Passing(false) is { } pass) foot.AddChild(Boxed(LookTheme.Pad(Side(0, 1, 0, 0), 12, 6), pass));
        var steps = Rules.Phases();
        if (steps.Count > 0)
        {
            var row = Ui.Row(0);
            row.AddChild(Ui.Pad(Ui.Text($"T{Rules.Turn}", Look.Text, 11, 700), _form == "low" ? 5 : 8, 0, _form == "low" ? 3 : 6, 0));
            List<(Button Button, Control Inside)> names = [];
            foreach (var p in steps)
            {
                var ink = p.On ? Look.Gold2 : p.Go is not null ? Look.Text : Look.Dim;
                var b = new Button { ThemeTypeVariation = "Item", CustomMinimumSize = new(0, low ? 38 : 54), Disabled = p.Go is null, TooltipText = "" }.Grow();
                b.MouseDefaultCursorShape = p.Go is null ? CursorShape.Arrow : CursorShape.PointingHand;
                var inside = Ui.Col(4, low ? null : Ui.Icon(p.Icon, 16, ink), Ui.Text(p.Name, ink, _form == "tall" ? 12 : _form == "low" ? 11 : 10, 700).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center));
                inside.Alignment = BoxContainer.AlignmentMode.Center;
                Ui.Quiet(inside);
                b.AddChild(inside.Fill());
                b.ShowBehindParent = false;
                b.Draw += () => { if (p.On) b.DrawRect(new(Vector2.Zero, b.Size), Look.Wash); if (p.On || p.Go is not null) b.DrawRect(new(0, b.Size.Y - 2, b.Size.X, 2), Look.Gold); };
                if (p.Go is { } go) b.Pressed += go;
                names.Add((b, inside));
                row.AddChild(b);
            }
            // Room for the whole name: a long one takes it from the short ones. Too long together, they all give some.
            row.Ready += () =>
            {
                float room = _form switch { "low" => 211 - row.GetChild<Control>(0).GetCombinedMinimumSize().X, "tall" => App.It.Size.X - 32, _ => RailWide - 10 - row.GetChild<Control>(0).GetCombinedMinimumSize().X }, all = names.Sum(n => n.Inside.GetCombinedMinimumSize().X), air = Math.Clamp((room - all) / names.Count, 0, 8);
                foreach (var (b, inside) in names) { b.Tight(1); b.CustomMinimumSize = new(MathF.Floor(inside.GetCombinedMinimumSize().X * Math.Min(1, room / all) + air), b.CustomMinimumSize.Y); }
            };
            foot.AddChild(Boxed(Side(0, 1, 0, 0), low ? row : Ui.Pad(row, 0, 0, 8, 0)));
        }
        if (!low && !Watching)
        {
            var end = Over is null && _undo is null ? Rules.EndTurn : null;
            // Beside the table without a rail it stands only while it does something.
            if (RailAway && end is null) return;
            foot.AddChild(Ui.Pad(Ui.Button(Rules.EndName, end, primary: end is not null).Do(b => { b.Disabled = end is null; b.CustomMinimumSize = new(0, 38); b.Grow(); if (end is null) b.Modulate = new(1, 1, 1, .5f); }), 12, 8, 12, 12));
        }
    }

    /// <summary>One line of the resolution order: its number in a diamond, a name, a note. `next`: it resolves now.</summary>
    public Control OrderLine(int number, string name, string note, bool next, Action<bool>? over = null)
    {
        var mark = new Control { CustomMinimumSize = new(22, 22), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        mark.Draw += () =>
        {
            var c = mark.Size / 2;
            Vector2[] d = [c + new Vector2(0, -11), c + new Vector2(11, 0), c + new Vector2(0, 11), c + new Vector2(-11, 0)];
            if (next) mark.DrawColoredPolygon(d, Look.Gold); else mark.DrawPolyline([.. d, d[0]], Look.Edge, 1, true);
            var font = Look.Sans(800); var text = number.ToString();
            mark.DrawString(font, c + new Vector2(-font.GetStringSize(text, fontSize: 10).X / 2, 3.6f), text, fontSize: 10, modulate: next ? Look.OnGold : Look.Gold);
        };
        var words = Ui.Col(0, Ui.Text(name, null, 12, 700, true), note == "" ? null : Ui.Text(note, Look.Muted, 11, 500, true)).Grow();
        var box = Boxed(LookTheme.Pad(new StyleBoxFlat { BgColor = next ? Look.Wash : Colors.Transparent, BorderColor = Look.Gold, BorderWidthLeft = next ? 3 : 0 }, 14, 9), Ui.Row(14, mark, words));
        box.MouseFilter = MouseFilterEnum.Stop;
        if (over is not null) { box.MouseEntered += () => over(true); box.MouseExited += () => over(false); }
        return box;
    }

    /// <summary>Pass Until with its points, or what goes on now and how to stop it. `slim`: the points stand under the words, for the narrow side of a phone held sideways.</summary>
    public static Control PassRow(string? active, string stop, Action end, IEnumerable<(string Name, bool Can, Action Go)> points, bool slim = false)
    {
        var row = Ui.Row(4);
        if (active is not null) return row.With(Ui.Text(active, Look.Gold2, 12, 600, true), Ui.Button(stop, end, size: Step.Small));
        // Large letters need the whole width for the points.
        slim |= Look.Px(100) > 108;
        var words = Ui.Text("Pass Until", Look.Muted, 11, 500);
        if (!slim) row.AddChild(words.Do(l => l.Grow()));
        row.AddThemeConstantOverride("separation", 5);
        foreach (var (name, can, go) in points) row.AddChild(Ui.Button(name, go, size: Step.Small).Do(b => { b.Disabled = !can; b.AddThemeFontSizeOverride("font_size", Look.Px(11)); if (!can) b.Modulate = new(1, 1, 1, .5f); b.Ready += () => b.Tight(); if (slim) b.Grow(); }));
        return slim ? Ui.Col(4, words, row) : row;
    }
}
