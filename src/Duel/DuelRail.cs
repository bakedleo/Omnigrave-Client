using System.Globalization;
using Godot;

namespace Omnigrave.Duel;

/// <summary>The rail as the player sized and placed it: one choice for all games, in duels and in replays. A mouse sizes it at its edge and drags one of its headers to the other side.</summary>
public partial class DuelScreen
{
    const string RailKey = "duel.rail";
    const float RailLeast = 232;
    /// <summary>The width the player chose, 0 for the usual one, and the side.</summary>
    static float _railOwn = -1;
    static bool _railLeft;
    static void ReadRail()
    {
        if (_railOwn >= 0) return;
        var kept = Settings.More.GetValueOrDefault(RailKey, "").Split(' ');
        _railLeft = kept[0] == "left";
        _railOwn = kept.Length > 1 && float.TryParse(kept[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var w) && w >= 0 ? w : 0;
    }
    static void KeepRail()
    {
        Settings.More[RailKey] = (_railLeft ? "left " : "right ") + _railOwn.ToString("0", CultureInfo.InvariantCulture);
        Settings.Save();
    }

    private protected virtual float RailUsual(float w) => (Rules?.RailWide(w) ?? Math.Clamp(w * .165f, App.Touch ? 266 : 238, 324)) * Math.Max(1, Look.Type);
    /// <summary>How wide the rail of a window or tablet stands now. The table stays wide enough for the question to lie clear of the piles.</summary>
    public float RailWide
    {
        get
        {
            ReadRail();
            var (w, h) = (App.It.Size.X, App.It.Size.Y);
            if (_railOwn == 0) return RailUsual(w);
            return MathF.Round(Math.Clamp(_railOwn, RailLeast, Math.Max(RailLeast, Math.Min(Math.Min(w * .4f, w - 640), Math.Max(320, w - h * 1.2f + 48)))));
        }
    }

    /// <summary>The player put the preview away: the table takes the whole window, and only the tools, the pass choices and the phases stay, at the top right.</summary>
    static bool _railAway;
    bool RailAway => _railAway && !Kept;
    void Bare()
    {
        _orderHead = Ui.Row(0);
        _foot = Ui.Col(0);
        var box = Boxed(LookTheme.Pad(new CutBox(), 1, 1), Ui.Col(0, Boxed(LookTheme.Pad(new StyleBoxEmpty(), 11, 0), _orderHead).High(34), _foot));
        box.MouseFilter = MouseFilterEnum.Stop;
        box.AnchorLeft = box.AnchorRight = 1; box.GrowHorizontal = GrowDirection.Begin;
        box.OffsetLeft = box.OffsetRight = -12; box.OffsetTop = 12;
        box.CustomMinimumSize = new(RailWide, 0);
        _field.AnchorRight = 1;
        _hud.AddChild(box);
    }
    /// <summary>Hides the preview or shows it again.</summary>
    void PutRailAway() { _railAway = !_railAway; this.Clear(); Frame(); Seat(); _dirty = true; }

    /// <summary>What stands beside the rail and takes the rest of the window's width.</summary>
    readonly List<Control> _besideRail = [];
    Control? _grip;

    // How wide it was put last: a window that grows gives it more room.
    float _railStands;
    void WatchRail() { if (_rail is not null && _form is ("" or "wide") && _railStands != RailWide) { PlaceRail(); Change(); } }

    /// <summary>Puts the rail, and what stands beside it, in their places.</summary>
    void PlaceRail()
    {
        if (_rail is null) return;
        var wide = _railStands = RailWide;
        foreach (var c in _besideRail)
        {
            c.AnchorLeft = 0; c.AnchorRight = 1;
            (c.OffsetLeft, c.OffsetRight) = _railLeft ? (wide, 0f) : (0f, -wide);
        }
        _rail.AddThemeStyleboxOverride("panel", Side(_railLeft ? 0 : 1, 0, _railLeft ? 1 : 0, 0));
        _rail.AnchorTop = 0; _rail.AnchorBottom = 1;
        _rail.AnchorLeft = _rail.AnchorRight = _railLeft ? 0 : 1;
        (_rail.OffsetLeft, _rail.OffsetRight) = _railLeft ? (0f, wide) : (-wide, 0f);
        if (_grip is null) return;
        // Mostly on the table's side of the line, so that it never covers a scroll bar in the rail.
        _grip.AnchorBottom = 1;
        _grip.AnchorLeft = _grip.AnchorRight = _railLeft ? 0 : 1;
        (_grip.OffsetLeft, _grip.OffsetRight) = _railLeft ? (wide - 2, wide + 6) : (-wide - 6, -wide + 2);
        _grip.QueueRedraw();
    }

    /// <summary>The rail can be taken with the mouse. A finger has other uses for both places.</summary>
    void MoveRail()
    {
        if (_rail is null || App.Touch) return;
        var (sizes, over) = (false, false);
        var from = 0f;
        var grip = _grip = new Control { MouseDefaultCursorShape = CursorShape.Hsize };
        grip.MouseEntered += () => { over = true; grip.QueueRedraw(); };
        grip.MouseExited += () => { over = false; grip.QueueRedraw(); };
        grip.Draw += () => { if (over || sizes) grip.DrawRect(new(_railLeft ? 1 : 5, 0, 2, grip.Size.Y), Look.Gold); };
        grip.GuiInput += e =>
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
            {
                if (b.DoubleClick) { sizes = false; _railOwn = 0; KeepRail(); Resized_(); }
                else if (b.Pressed) { sizes = true; from = RailWide - (_railLeft ? 1 : -1) * b.GlobalPosition.X; }
                else if (sizes) { sizes = false; if (_railOwn > 0) { _railOwn = RailWide; KeepRail(); } }
                grip.QueueRedraw();
                grip.AcceptEvent();
            }
            else if (e is InputEventMouseMotion m && sizes)
            {
                _railOwn = Math.Max(1, from + (_railLeft ? 1 : -1) * m.GlobalPosition.X);
                Resized_();
                grip.AcceptEvent();
            }
        };
        AddChild(grip);
        foreach (var head in _rail.FindChildren("*", nameof(PanelContainer), true, false).OfType<PanelContainer>().Where(p => p.HasMeta("head"))) Takes(head);
        void Resized_() { PlaceRail(); Change(); }
    }

    /// <summary>A header that carries the rail to the other side.</summary>
    void Takes(PanelContainer head)
    {
        head.MouseFilter = MouseFilterEnum.Stop;
        head.MouseDefaultCursorShape = CursorShape.Drag;
        Vector2? down = null;
        Panel? target = null;
        head.GuiInput += e =>
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
            {
                if (b.Pressed) down = b.GlobalPosition;
                else
                {
                    down = null;
                    if (target is null) return;
                    target.QueueFree(); target = null;
                    var left = b.GlobalPosition.X < GlobalPosition.X + Size.X / 2;
                    if (left != _railLeft) { _railLeft = left; KeepRail(); PlaceRail(); Change(); }
                }
                head.AcceptEvent();
            }
            else if (e is InputEventMouseMotion m && down is { } at)
            {
                if (target is null)
                {
                    if ((m.GlobalPosition - at).Length() < 6) return;
                    target = new Panel { MouseFilter = MouseFilterEnum.Ignore };
                    target.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = Look.Wash, BorderColor = Look.Gold, BorderWidthLeft = 2, BorderWidthTop = 2, BorderWidthRight = 2, BorderWidthBottom = 2 });
                    AddChild(target);
                }
                var left = m.GlobalPosition.X < GlobalPosition.X + Size.X / 2;
                target.AnchorLeft = target.AnchorRight = left ? 0 : 1; target.AnchorBottom = 1;
                (target.OffsetLeft, target.OffsetRight) = left ? (0f, RailWide) : (-RailWide, 0f);
                head.AcceptEvent();
            }
        };
        // A frame that is drawn anew in the middle of it leaves nothing behind.
        head.TreeExiting += () => { if (target is not null && IsInstanceValid(target)) target.QueueFree(); };
    }
}
