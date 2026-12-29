using Godot;

namespace Omnigrave.Screens;

/// <summary>Panels side by side. The player drags the gap between two to share the room, double-clicks it for the first widths, and drags a panel by its title to another place. The device remembers it.</summary>
public partial class CardPanels : Container
{
    sealed class Pane { public string Id = ""; public Control Panel = null!; public float Share, First; public bool Held; }
    const float Least = 180;
    readonly string _key = "";
    readonly List<Pane> _panes = [];
    readonly List<Control> _gaps = [];
    Control? _mark;
    string _one = "";
    float Gap => App.Phone ? 8 : App.Touch && App.It.Size.X < 1100 ? 0 : 14;

    public CardPanels() { }
    /// <param name="key">What it is remembered by, such as "ygo.layout.deck".</param>
    public CardPanels(string key, params (string Id, Control? Panel, float Share)[] panes)
    {
        _key = key;
        this.Grow(true);
        foreach (var (id, panel, share) in panes) if (panel is not null) { _panes.Add(new() { Id = id, Panel = panel, Share = share, First = share }); AddChild(panel); }
        foreach (var part in Settings.More.GetValueOrDefault(key, "").Split(',').Reverse())
        {
            var w = part.Split(':');
            if (w.Length != 2 || _panes.Find(p => p.Id == w[0]) is not { } pane || !float.TryParse(w[1], System.Globalization.CultureInfo.InvariantCulture, out var share) || share is not (> .05f and < 50)) continue;
            pane.Share = share;
            _panes.Remove(pane); _panes.Insert(0, pane);
        }
        for (var i = 1; i < _panes.Count; i++) { var at = i - 1; var g = new Control { MouseDefaultCursorShape = CursorShape.Hsize }; g.GuiInput += e => Resize(at, e); _gaps.Add(g); AddChild(g); }
        if (!App.Touch) foreach (var p in _panes) if (CardUi.HeadOf(p.Panel) is { } head) head.GuiInput += e => Carry(p, head, e);
    }

    /// <summary>Shows only this panel, for a small screen. Empty: all of them.</summary>
    public string One { get => _one; set { _one = value; foreach (var p in _panes) p.Panel.Visible = value == "" || p.Id == value; QueueSort(); } }

    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren) return;
        foreach (var g in _gaps) g.Visible = _one == "";
        if (_one != "") { foreach (var p in _panes) if (p.Id == _one) FitChildInRect(p.Panel, new(Vector2.Zero, Size)); return; }
        var wide = Widths();
        var x = 0f;
        for (var i = 0; i < _panes.Count; i++)
        {
            FitChildInRect(_panes[i].Panel, new(x, 0, wide[i], Size.Y));
            x += wide[i];
            if (i < _gaps.Count) FitChildInRect(_gaps[i], new(x, 0, Gap, Size.Y));
            x += Gap;
        }
    }

    float[] Widths()
    {
        var room = Size.X - Gap * (_panes.Count - 1);
        var all = _panes.Sum(p => p.Share);
        var wide = _panes.Select(p => room * p.Share / all).ToArray();
        var least = Leasts(room);
        // Panels that would be too narrow take from the others by what those have to spare.
        var short_ = wide.Select((w, i) => Math.Max(0, least[i] - w)).Sum();
        if (short_ <= 0) return wide;
        var spare = wide.Select((w, i) => Math.Max(0, w - least[i])).Sum();
        return [.. wide.Select((w, i) => MathF.Floor(w < least[i] ? least[i] : w - (spare > 0 ? short_ * (w - least[i]) / spare : 0)))];
    }
    /// <summary>The narrowest each panel may get: what is in it has to fit.</summary>
    float[] Leasts(float room)
    {
        var least = _panes.Select(p => Math.Max(Least, p.Panel.GetCombinedMinimumSize().X)).ToArray();
        var all = least.Sum();
        return all <= room ? least : [.. least.Select(l => l * room / all)];
    }

    void Resize(int at, InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            if (b is { Pressed: true, DoubleClick: true }) foreach (var p in _panes) p.Share = p.First;
            QueueSort();
            if (!b.Pressed || b.DoubleClick) Remember();
        }
        if (e is not InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } m) return;
        var wide = Widths();
        var least = Leasts(wide.Sum());
        var by = Math.Clamp(m.Relative.X, Math.Min(0, least[at] - wide[at]), Math.Max(0, wide[at + 1] - least[at + 1]));
        wide[at] += by; wide[at + 1] -= by;
        var room = wide.Sum();
        for (var i = 0; i < wide.Length; i++) _panes[i].Share = wide[i] / room * _panes.Count;
        QueueSort();
    }

    void Carry(Pane p, Control head, InputEvent e)
    {
        if (_one != "") return;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            if (b.Pressed) { p.Held = true; return; }
            p.Held = false;
            if (_mark is null) return;
            _mark.QueueFree(); _mark = null; p.Panel.Modulate = Colors.White;
            if (Under(b.GlobalPosition) is not { } to || to == p) return;
            int i = _panes.IndexOf(p), j = _panes.IndexOf(to);
            (_panes[i], _panes[j]) = (to, p);
            QueueSort(); Remember();
        }
        if (e is not InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } m || !p.Held) return;
        if (_mark is null)
        {
            if (new Rect2(Vector2.Zero, head.Size).Grow(6).HasPoint(m.GlobalPosition - head.GlobalPosition)) return;
            p.Panel.Modulate = Colors.White.A(.6f);
            _mark = new Control { MouseFilter = MouseFilterEnum.Ignore, TopLevel = true };
            _mark.Draw += () => { _mark.DrawRect(new(Vector2.Zero, _mark.Size), Look.Gold.A(.1f)); _mark.DrawRect(new(Vector2.One, _mark.Size - 2 * Vector2.One), Look.Gold, false, 2); };
            AddChild(_mark);
        }
        var over = Under(m.GlobalPosition);
        _mark.Visible = over is not null && over != p;
        if (over is not null) { _mark.GlobalPosition = over.Panel.GlobalPosition; _mark.Size = over.Panel.Size; }
    }
    Pane? Under(Vector2 at) => _panes.Find(p => p.Panel.GetGlobalRect().HasPoint(at));

    void Remember() { Settings.More[_key] = string.Join(',', _panes.Select(p => FormattableString.Invariant($"{p.Id}:{p.Share:0.###}"))); Settings.Save(); }
}
