using Godot;

namespace Omnigrave.Tables;

/// <summary>What the player does at the table: pointing, picking, dragging cards, and the camera.</summary>
public partial class TableView
{
    /// <summary>A card or pile was clicked, with the pointer's place.</summary>
    public event Action<string, Vector2>? Picked;
    /// <summary>The pointer came over a card, or a finger held it: show it large.</summary>
    public event Action<string>? Looked;
    /// <summary>A finger rests on a card (true) and lets go (false).</summary>
    public event Action<string, bool>? Held;
    public event Action<Spot>? Placed;
    /// <summary>The empty table was clicked.</summary>
    public event Action? Missed;
    /// <summary>A hand card was let go on one of its places. True: it stays there until the next board.</summary>
    public Func<string, Spot, Vector2, bool>? Dropped;
    /// <summary>Where each card of the own hand may be dropped.</summary>
    public Dictionary<string, List<Spot>>? Drops;
    /// <summary>The cards of the field that move when the player drags this one, the one they lie on first; null when it can't be moved. And where that one was laid: the game's layout then puts it there.</summary>
    public Func<string, IReadOnlyList<string>?>? Slides;
    public event Action<string, Vector2>? Slid;
    CardNode? _slid;
    readonly List<CardNode> _along = [];
    void Slide(Vector2 p)
    {
        var way = Eye.OnTable(p) - Eye.OnTable(_from);
        foreach (var c in _along.Prepend(_slid!)) if (IsInstanceValid(c)) (c.Push, c.PushStart) = (new Vector3(way.X, way.Y, .16f), -1);
        Stir();
    }
    /// <summary>The player moved the camera.</summary>
    public event Action? Turned;

    CardNode? _over, _held, _pressed, _laidDown;
    float _heldAt;
    Vector2? _loose;
    Vector2 _from;
    double _since;
    bool _long, _moved;
    float _tilt = Seat.Home, _zoom = 1;
    Vector2 _pan;
    float _shake;
    readonly Dictionary<int, Vector2> _fingers = [];
    (float Away, Vector2 Middle)? _pinch;

    /// <summary>The part of the screen that hears the pointer. The screen puts it under its panels.</summary>
    public Control Pad => _pad ??= new TablePad(this);
    TablePad? _pad;

    // ---- camera ----
    public float Tilt { get => _tilt; set { _tilt = Math.Clamp(value, 0, 1); Settings.Tilt = _tilt; Turned?.Invoke(); } }
    /// <summary>How the camera stands: its height, how near, and how far it is moved aside.</summary>
    public (float Tilt, float Zoom, Vector2 Pan) Camera
    {
        get => (_tilt, _zoom, _pan);
        set { _zoom = Math.Clamp(value.Zoom, .6f, 3); _pan = value.Pan.Clamp(-Vector2.One * .9f, Vector2.One * .9f); Tilt = value.Tilt; }
    }
    public float Zoom => Eye.Box is null && Arena.Data.Mini ? _zoom / .8f : _zoom;
    public void ZoomBy(float k) { _zoom = Math.Clamp(_zoom * k, .6f, 3); if (_zoom <= 1) _pan = default; Turned?.Invoke(); }
    public void Home(float tilt = Seat.Home) { Tilt = tilt; _zoom = Arena.Data.Mini && Eye.Box is null ? .8f : 1; _pan = default; Turned?.Invoke(); }
    /// <summary>The camera rises and looks at the room when a game ends.</summary>
    public bool Over { get; set { if (value && !field) Rise(); field = value; } }
    public void Shake(float k) { if (Settings.Motion) _shake = Math.Max(_shake, k); }

    bool _seated;
    void LookAround(float delta)
    {
        if (!_seated) { _seated = true; _zoom = Eye.Zoom; }
        var k = Settings.Motion ? 1 - MathF.Exp(-delta * 9) : 1;
        var tilt = Eye.Box is not null ? 0 : _tilt;
        if (Math.Abs(Eye.Tilt - tilt) + Math.Abs(Eye.Zoom - _zoom) + (Eye.Pan - _pan).Length() > 1e-4f) { Eye.Tilt = Mathf.Lerp(Eye.Tilt, tilt, k); Eye.Zoom = Mathf.Lerp(Eye.Zoom, _zoom, k); Eye.Pan = Eye.Pan.Lerp(_pan, k); }
        Head(delta);
        var view = GetViewport().GetVisibleRect().Size;
        var pan = Eye.Pan;
        if (_shake > .0005f) { _shake *= MathF.Exp(-delta * 11); Eye.Pan += new Vector2(MathF.Sin((float)_t * 91), MathF.Cos((float)_t * 77)) * _shake * .16f; }
        Eye.Look(view.X / view.Y);
        Eye.Pan = pan;
        if (_pressed is not null && !_long && !_moved && Time.GetTicksMsec() / 1000.0 - _since > .38 && App.Touch) { _long = true; Looked?.Invoke(_pressed.Key); Held?.Invoke(_pressed.Key, true); }
    }

    void ZoomAt(Vector2 at, float k)
    {
        var was = _zoom;
        _zoom = Math.Clamp(_zoom * k, .6f, 3);
        k = _zoom / was;
        var view = GetViewport().GetVisibleRect().Size;
        var a = at / view - Eye.Open.GetCenter();
        _pan = _zoom <= 1 && k < 1 ? _pan * .6f : a + (_pan - a) * k;
        _pan = _pan.Clamp(-Vector2.One * .9f, Vector2.One * .9f);
        Turned?.Invoke();
    }

    // ---- what is under the pointer ----
    static bool Inside(Vector2[] q, Vector2 p) => Geometry2D.IsPointInPolygon(p, q);

    CardNode? At(Vector2 p)
    {
        if (_over is { Hand: true, Piece.Side: > 0 } up && Inside(Corners(up.Now), p)) return up;
        for (var i = _hand.Count - 1; i >= 0; i--) if (Inside(Corners(_hand[i].Now), p)) return _hand[i];
        // A lifted card leaves its place: that still belongs to it.
        if (_over is { Hand: true, Piece.Side: > 0 } was) { var q = Corners(was.Now); q[2].Y = q[3].Y = GetViewport().GetVisibleRect().Size.Y; if (Inside(q, p)) return was; }
        return _cards.Values.Where(c => c.Visible && !(c.Hand && c.Piece.Side > 0)).OrderByDescending(c => c.Now.At.Z + c.Thick * c.Now.Size).FirstOrDefault(c => Inside(Corners(c.Hand ? c.Now : Top(c)), p));
    }

    Slot? PlaceAt(Vector2 p, IReadOnlyList<Spot> open)
    {
        var at = Eye.OnTable(p);
        return _slots.Where(s => s.Index >= 0 && s.Holds(at) && open.Any(s.Is)).OrderBy(s => new Vector2(s.X - at.X, s.Y - at.Y).LengthSquared()).FirstOrDefault();
    }

    /// <summary>For trying: how far off a point of the screen lands from the place that shows there, at the worst place.</summary>
    internal string Aims()
    {
        var off = Layout.Slots.Select(s => (Slot: s, Off: (Eye.OnTable(Eye.OnScreen(new(s.X, s.Y, 0))) - new Vector3(s.X, s.Y, 0)).Length())).OrderByDescending(s => s.Off).ToList();
        var open = Layout.Slots.Where(s => s.Index >= 0).Select(s => new Spot(s.Zone, s.Index, s.Side == 0 ? 1 : s.Side)).ToList();
        var wrong = open.Count(s => WhereOnScreen(s) is not { } p || PlaceAt(p, open)?.Is(s) != true);
        // Outlines that lie on each other.
        var all = Layout.Slots.Select(s => (Slot: s, Size: Drawn(s))).ToList();
        for (var i = 0; i < all.Count; i++) for (var j = i + 1; j < all.Count; j++)
            if (Math.Min((all[i].Size.W + all[j].Size.W) / 2 - Math.Abs(all[i].Slot.X - all[j].Slot.X), (all[i].Size.H + all[j].Size.H) / 2 - Math.Abs(all[i].Slot.Y - all[j].Slot.Y)) is > -.03f and var deep)
                GD.Print($"aims overlap {all[i].Slot.Zone} {all[i].Slot.Index} side {all[i].Slot.Side} and {all[j].Slot.Zone} {all[j].Slot.Index} side {all[j].Slot.Side}: {deep:0.00}");
        return $"{off.Count} places, {wrong} of {open.Count} wrong, worst {off[0].Slot.Zone} {off[0].Slot.Index} side {off[0].Slot.Side}: {off[0].Off:0.0000} off";
    }

    internal void Point(Vector2 p)
    {
        if (_held is not null) { Carry(p); return; }
        if (_slid is not null) { if (IsInstanceValid(_slid) && _slid.Berth is not null) Slide(p); return; }
        if (_pressed is not null && (p - _from).Length() > (App.Touch ? 10 : 6))
        {
            _moved = true;
            if (_long) { Held?.Invoke(_pressed.Key, false); _long = false; }
            if (_pressed is { Hand: true, Piece.Side: > 0 } && !Still) { _held = _pressed; _heldAt = _hand.IndexOf(_held); Sound.Play("lift", Eye.OnTable(p).X); Carry(p); return; }
            if (_pressed is { Hand: false, Flying: false, PushStart: < 0 } && Slides?.Invoke(_pressed.Key) is { Count: > 0 } all && _cards.TryGetValue(all[0], out var lead)) { _slid = lead; _along.Clear(); _along.AddRange(all.Skip(1).Select(k => _cards.GetValueOrDefault(k)).OfType<CardNode>()); Sound.Play("lift", Eye.OnTable(p).X); Slide(p); return; }
        }
        if (App.Touch && _pressed is null) return;
        var c = At(p);
        Hover(c);
        var aim = c is null && _laid.Open.Count > 0 ? PlaceAt(p, _laid.Open) : null;
        if (aim != _aim) { _aim = aim; Lit(); }
        Pad.MouseDefaultCursorShape = c is { Piece.Ready: true } || aim is not null || c is { Hand: true, Piece.Side: > 0 } ? Control.CursorShape.PointingHand : Control.CursorShape.Arrow;
    }

    void Hover(CardNode? c)
    {
        if (c == _over) return;
        if (_over is not null && IsInstanceValid(_over)) _over.Over = false;
        _over = c;
        if (c is null) return;
        c.Over = true;
        if (!App.Touch) Looked?.Invoke(c.Key);
    }

    void Carry(Vector2 p)
    {
        var view = GetViewport().GetVisibleRect().Size;
        var spots = Drops?.GetValueOrDefault(_held!.Key);
        var over = p.Y < Eye.Open.End.Y * view.Y - Eye.Open.Size.Y * view.Y * (Eye.Box is null ? .2f : .24f);
        _loose = over ? p : null;
        if (!over)
        {
            // Along the fan: the others make room.
            var row = _hand.Where(c => c != _held).ToList();
            var at = row.Count(c => Eye.OnScreen(c.Rest.At).X < p.X);
            _hand.Remove(_held!); _hand.Insert(at, _held!);
            _heldAt = at;
            _loose = new(p.X, 0);
            var rest = Eye.Open.End.Y * view.Y - Eye.Open.Size.Y * view.Y * .1f;
            _loose = new(p.X, Math.Max(p.Y, rest - 40));
        }
        Slot? aim = null;
        if (over && spots is { Count: > 0 })
        {
            aim = PlaceAt(p, spots);
            // A flow row has no open places while a card is dragged: the end or gap nearest to it.
            if (aim is null && _slots.Find(s => s.Row && spots.Any(o => o.Zone == s.Zone && o.Side == s.Side && o.On is null) && s.Holds(Eye.OnTable(p))) is { } row)
                aim = Layout.Gaps(_laid.Pieces, spots).Where(g => g.Zone == row.Zone && g.Side == row.Side).OrderBy(g => Math.Abs(g.X - Eye.OnTable(p).X)).FirstOrDefault();
            if (aim is null && spots.Any(s => s.Zone == "table") && Layout.OwnSide is { } own && own.Holds(Eye.OnTable(p))) aim = own;
        }
        if (over) { var on = Eye.OnTable(p); Sound.Drag(on.X, on.Y); } else Sound.Release();
        Hover(over && spots?.Any(s => s.On is not null) == true ? _cards.Values.FirstOrDefault(c => c != _held && spots.Any(s => s.On == c.Key) && Inside(Corners(c.Now), p)) : null);
        _aim = aim;
        Lit();
    }

    internal void Press(Vector2 p)
    {
        _from = p; _moved = _long = false; _since = Time.GetTicksMsec() / 1000.0;
        _pressed = At(p);
        if (App.Touch) { Hover(_pressed); if (_pressed is null) Point(p); }
    }

    internal void Release(Vector2 p)
    {
        var (held, pressed, aim, over, was) = (_held, _pressed, _aim, _over, _long);
        _held = _pressed = null; _loose = null; _long = false;
        if (held is not null)
        {
            _aim = null;
            Sound.Release(); Sound.Play("drop", Eye.OnTable(p).X);
            Spot? to = over is not null && over != held && Drops?.GetValueOrDefault(held.Key)?.Any(s => s.On == over.Key) == true ? new Spot("", 0, over.Piece.Side, over.Key)
                : aim is null ? null : aim.Zone == "table" ? Spot.Table : new Spot(aim.Zone, aim.Index, aim.Side == 0 ? 1 : aim.Side);
            held.FanAt = _hand.IndexOf(held);
            if (to is { } spot && Dropped?.Invoke(held.Key, spot, p) == true) LayDown(held, aim, Eye.OnTable(p));
            else { held.From = held.Now; held.Start = Now; held.Time = 180; held.Arc = 0; }
            if (App.Touch) Hover(null);
            Lit();
            return;
        }
        if (_slid is { } laid)
        {
            _slid = null;
            if (!IsInstanceValid(laid) || laid.Berth is not { } b) return;
            var to = new Vector2(b.X + laid.Push.X, b.Y + laid.Push.Y);
            foreach (var c in _along.Prepend(laid)) { if (!IsInstanceValid(c) || c.Berth is null) continue; (c.Now.At, c.Push) = (c.Now.At + c.Push, default); Fly(c, 0, 200, 0); }
            _along.Clear();
            Slid?.Invoke(laid.Key, to);
            if (App.Touch) Hover(null);
            return;
        }
        if (was && pressed is not null) { Held?.Invoke(pressed.Key, false); Hover(null); return; }
        if (_moved) { if (App.Touch) Hover(null); return; }
        // It may have moved on between press and release: what was pressed counts.
        if (pressed is not null && _cards.GetValueOrDefault(pressed.Key) == pressed) { Picked?.Invoke(pressed.Key, p); if (App.Touch) Hover(null); return; }
        if (PlaceAt(p, _laid.Open) is { } s) { _aim = null; Placed?.Invoke(new(s.Zone, s.Index, s.Side == 0 ? 1 : s.Side)); return; }
        Missed?.Invoke();
    }

    /// <summary>The dropped card lies on its place until the next board takes it on.</summary>
    void LayDown(CardNode c, Slot? on, Vector3 at)
    {
        _laidDown = c;
        // Where any place will do, it lies where it was let go.
        var (x, y, high) = on is null || on.Zone == "table" ? (at.X, at.Y, Layout.Size) : (on.X, on.Y, on.H);
        c.Berth = new(x, y, .02f, high, false, 0, y);
        c.Rest = new(new(x, y, .02f), Quaternion.Identity, high);
        c.From = c.Now; c.Start = Now; c.Time = 160; c.Arc = .1f;
        _hand.Remove(c);
    }
    /// <summary>A dropped card goes back to the hand.</summary>
    public void PutBack()
    {
        if (_laidDown is not { } c || !IsInstanceValid(c) || !_cards.ContainsValue(c) || !c.Hand) { _laidDown = null; return; }
        _laidDown = null;
        c.Berth = null;
        if (!_hand.Contains(c)) _hand.Add(c);
        c.From = c.Now; c.Start = Now; c.Time = 220; c.Arc = .1f;
    }

    internal void Leave() { if (_held is null) { Hover(null); if (_aim is not null) { _aim = null; Lit(); } } }

    // ---- camera by hand ----
    bool _turning, _shifting, _drags, _skipped;
    Vector2 _turned;
    float _tiltFrom;
    Vector2? _pointer;
    internal void Event(InputEvent e)
    {
        // Measured from where the pointer was here before: its own report counts from anywhere, after a jump or another window.
        var by = e is InputEventMouse at ? at.Position - (_pointer ?? at.Position) : default;
        if (e is InputEventMouse now) _pointer = now.Position;
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } b when _fingers.Count < 2:
                _drags = false;
                // A press while the camera shows the room only ends that.
                if (b.Pressed && Skip()) { _skipped = true; break; }
                if (!b.Pressed && _skipped) { _skipped = false; break; }
                if (b.Pressed) { Press(b.Position + Pad.GlobalPosition); _drags = _pressed is null; } else Release(b.Position + Pad.GlobalPosition);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } b:
                _turning = b.Pressed; _turned = default; _tiltFrom = _tilt; if (!b.Pressed) HeadBack();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle } b: _shifting = b.Pressed; break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true } b: ZoomAt(b.Position + Pad.GlobalPosition, 1.09f); break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true } b: ZoomAt(b.Position + Pad.GlobalPosition, 1 / 1.09f); break;
            case InputEventMouseMotion m:
                var view = GetViewport().GetVisibleRect().Size;
                if (_turning) { _turned += by; if (_moment == Moment.Hand || _turned.Length() > 5) HeadBy(_turned); }
                // The empty table under the pointer moves the picture.
                else if (_drags && (_moved || (m.Position + Pad.GlobalPosition - _from).Length() > 6) || _shifting) { _moved = true; _pan = (_pan + by / view).Clamp(-Vector2.One * .9f, Vector2.One * .9f); Turned?.Invoke(); }
                else if (_fingers.Count < 2) Point(m.Position + Pad.GlobalPosition);
                break;
            case InputEventScreenTouch t:
                if (t.Pressed) _fingers[t.Index] = t.Position; else _fingers.Remove(t.Index);
                _pinch = null;
                if (_fingers.Count == 2)
                {
                    // A second finger: it was no press on a card.
                    if (_long && _pressed is not null) Held?.Invoke(_pressed.Key, false);
                    if (_slid is not null) foreach (var c in _along.Prepend(_slid)) if (IsInstanceValid(c)) Shove(c, default, 160);
                    _pressed = _held = _slid = null; _loose = null; _long = _drags = false; _moved = true; Hover(null); Lit();
                }
                break;
            case InputEventScreenDrag d:
                _fingers[d.Index] = d.Position;
                if (_fingers.Count != 2) break;
                var (a, z) = (_fingers.Values.First(), _fingers.Values.Last());
                var (away, middle) = ((a - z).Length(), (a + z) / 2);
                if (_pinch is { } was)
                {
                    ZoomAt(middle + Pad.GlobalPosition, away / Math.Max(1, was.Away));
                    var slid = middle - was.Middle;
                    if (_zoom > 1.02f || Eye.Box is not null) _pan = (_pan + slid / GetViewport().GetVisibleRect().Size).Clamp(-Vector2.One * .9f, Vector2.One * .9f);
                    else Tilt = _tilt - slid.Y / GetViewport().GetVisibleRect().Size.Y * 1.6f;
                }
                _pinch = (away, middle);
                break;
        }
    }
}

/// <summary>The surface over the table that hears the pointer.</summary>
public partial class TablePad : Control
{
    readonly TableView _table;
    public TablePad() => _table = null!;
    public TablePad(TableView table) { _table = table; MouseFilter = MouseFilterEnum.Stop; this.Fill(); MouseExited += _table.Leave; }
    public override void _GuiInput(InputEvent e) { _table.Event(e); }
}
