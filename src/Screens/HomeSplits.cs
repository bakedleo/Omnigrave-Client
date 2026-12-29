using System.Globalization;
using Godot;

namespace Omnigrave.Screens;

/// <summary>
/// Panels side by side or one over another. Drag the space between two to resize them, drag a panel's title onto another panel to swap them;
/// a double click on the space sets everything back. The player's layout is kept under `key` in Settings.More.
/// </summary>
public partial class Splits : Container
{
    sealed class Part { public required string Name; public required Control It; public float First, Share, Min; }

    readonly string _key = "";
    readonly bool _down;
    readonly int _gap;
    readonly List<Part> _first = [], _parts = [];
    readonly Control _mark = new() { MouseFilter = MouseFilterEnum.Ignore, ZIndex = 1 };
    int _held = -1;
    float _from, _shareA, _pairs;
    Part? _moving, _onto;

    public Splits() { }
    public Splits(string key, bool down, int gap)
    {
        (_key, _down, _gap) = (key, down, gap);
        MouseFilter = MouseFilterEnum.Pass;
        this.Grow(true);
        _mark.Draw += () => { if (_onto is not null) _mark.DrawRect(_onto.It.GetRect().Grow(-1), Look.Gold, false, 2); };
        AddChild(_mark);
    }

    /// <summary>Adds a panel with its share of the space and the least it can get in points. A nested Splits is moved with its neighbours, not by itself.</summary>
    public Splits Add(string name, Control it, float share, float min)
    {
        var p = new Part { Name = name, It = it, First = share, Share = share, Min = min };
        _first.Add(p); _parts.Add(p);
        AddChild(it);
        MoveChild(_mark, -1);
        if (Title(it) is { } bar) { bar.MouseFilter = MouseFilterEnum.Stop; bar.GuiInput += e => Move(p, bar, e); }
        Recall();
        return this;
    }

    static Control? Title(Control panel) => panel is Splits ? null : panel.FindChild("Title", true, false)?.GetParent()?.GetParent() as Control;

    public void Reset()
    {
        _parts.Clear();
        foreach (var p in _first) { p.Share = p.First; _parts.Add(p); }
        Settings.More.Remove(_key);
        Settings.Save();
        QueueSort();
    }

    void Recall()
    {
        if (!Settings.More.TryGetValue(_key, out var had)) return;
        var order = new List<Part>();
        foreach (var one in had.Split(';'))
        {
            var at = one.IndexOf('=');
            if (at > 0 && _parts.Find(p => p.Name == one[..at]) is { } p && float.TryParse(one[(at + 1)..], CultureInfo.InvariantCulture, out var share) && share > 0) { p.Share = share; order.Add(p); }
        }
        order.AddRange(_first.Where(p => !order.Contains(p)));
        _parts.Clear();
        _parts.AddRange(order);
    }

    void Keep() { Settings.More[_key] = string.Join(';', _parts.Select(p => p.Name + "=" + p.Share.ToString("0.###", CultureInfo.InvariantCulture))); Settings.Save(); }

    float Along(Vector2 v) => _down ? v.Y : v.X;
    /// <summary>A panel's least length: what is in it may need more with larger text or for fingers.</summary>
    float Least(Part p) => Math.Max(p.Min, Math.Min(p.Min * 1.35f, Along(p.It.GetCombinedMinimumSize())));
    float Room => Math.Max(1, Along(Size) - _gap * (_parts.Count - 1));

    /// <summary>The length of each panel: its share, but never less than its least while there is room.</summary>
    float[] Lengths()
    {
        var res = new float[_parts.Count];
        var small = new bool[_parts.Count];
        var room = Room;
        for (var again = true; again;)
        {
            again = false;
            var left = room - _parts.Where((_, i) => small[i]).Sum(Least);
            var shares = _parts.Where((_, i) => !small[i]).Sum(p => p.Share);
            for (var i = 0; i < res.Length; i++)
            {
                res[i] = small[i] ? Least(_parts[i]) : Math.Max(0, left * _parts[i].Share / shares);
                if (!small[i] && res[i] < Least(_parts[i]) && small.Count(s => !s) > 1) small[i] = again = true;
            }
        }
        return res;
    }

    public override Vector2 _GetMinimumSize() => Vector2.Zero;

    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren || _parts.Count == 0) return;
        var at = 0f;
        var len = Lengths();
        for (var i = 0; i < len.Length; i++)
        {
            FitChildInRect(_parts[i].It, _down ? new(0, at, Size.X, len[i]) : new(at, 0, len[i], Size.Y));
            at += len[i] + _gap;
        }
        FitChildInRect(_mark, new(Vector2.Zero, Size));
    }

    /// <summary>The space between two panels that a point is on, or -1.</summary>
    int Between(Vector2 p)
    {
        var at = 0f;
        var len = Lengths();
        for (var i = 0; i + 1 < len.Length; i++) { at += len[i]; if (Along(p) >= at - 3 && Along(p) <= at + _gap + 3) return i; at += _gap; }
        return -1;
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m)
        {
            if (_held < 0) { MouseDefaultCursorShape = Between(m.Position) < 0 ? CursorShape.Arrow : _down ? CursorShape.Vsize : CursorShape.Hsize; return; }
            Part a = _parts[_held], b = _parts[_held + 1];
            float least = Least(a) / Room, most = _pairs - Least(b) / Room;
            if (most > least) a.Share = Mathf.Clamp(_shareA + (Along(m.Position) - _from) / Room, least, most);
            b.Share = _pairs - a.Share;
            QueueSort();
            AcceptEvent();
        }
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            if (b.Pressed && Between(b.Position) is >= 0 and var i)
            {
                AcceptEvent();
                if (b.DoubleClick) { Reset(); return; }
                var len = Lengths();
                // From here on the shares are what is seen, also where a least length held one up.
                for (var n = 0; n < len.Length; n++) _parts[n].Share = len[n] / Room;
                _held = i; _from = Along(b.Position); _shareA = _parts[i].Share; _pairs = _parts[i].Share + _parts[i + 1].Share;
            }
            else if (!b.Pressed && _held >= 0) { _held = -1; Keep(); AcceptEvent(); }
        }
    }

    void Move(Part p, Control bar, InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            if (b.Pressed) _moving = p;
            else if (_moving is not null)
            {
                if (_onto is not null) { int i = _parts.IndexOf(p), j = _parts.IndexOf(_onto); (_parts[i], _parts[j]) = (_parts[j], _parts[i]); Keep(); QueueSort(); }
                p.It.Modulate = Colors.White;
                _moving = _onto = null;
                _mark.QueueRedraw();
            }
        }
        else if (e is InputEventMouseMotion m && _moving == p)
        {
            var at = m.GlobalPosition - GlobalPosition;
            _onto = _parts.Find(o => o != p && o.It.GetRect().HasPoint(at));
            p.It.Modulate = new(1, 1, 1, _onto is null ? 1 : .55f);
            _mark.QueueRedraw();
        }
    }
}
