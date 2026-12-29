using System.Collections;
using Godot;

namespace Omnigrave.Arenas;

/// <summary>A door of the square: its hinge, which way the house looks, and how far it is open.</summary>
sealed class Gate
{
    public Vector2 Out, Inside;
    public Transform3D Frame;
    public float Open, Goal;
    public bool Busy;
}

/// <summary>A narrow way out between two houses: one at a time.</summary>
sealed class Alley { public Vector2 Mouth, Through, End; public bool Busy; }

/// <summary>A street lamp that somebody lights and puts out.</summary>
sealed class Lantern { public Vector2 At; public float Level = 1, Goal = 1; }

/// <summary>
/// The people of Lanternwick. Goods move between the piles and the stalls, mugs reach the tables and are emptied, lamps are lit and trimmed, leaves
/// fall and are swept up, wood goes on the fire. Others come in by a lane or out of a house, do or see something, and leave again. What they change
/// stays changed, so the square never repeats itself.
/// </summary>
sealed class Town
{
    public const float Ground = -.82f;
    sealed class Pile { public Vector2 At; public List<Thing> Items = []; public int Due; }
    sealed class Table { public Vector2 At; public bool[] Mugs = [false, false]; }
    sealed class Stall { public Vector2 At; public float Turn, End = 1; public int Count, Due, Kind; }
    sealed class Heap { public Vector2 At; public float Amount; }
    sealed class Hen { public Vector2 At, Home, To; public float Yaw, Peck, Go, Flee, Hop; public bool Walks; }
    static readonly Thing[] Goods = [Thing.Crate, Thing.Barrel, Thing.Sack, Thing.Pumpkin];
    static readonly Vector3[] Slots = [new(-.2f, 0, 0), new(.21f, .03f, 0), new(.01f, .02f, .37f), new(.02f, .4f, 0)];

    readonly Street _s;
    readonly Crowd _c;
    readonly List<Pile> _piles;
    readonly List<Table> _tables;
    readonly List<Stall> _stalls;
    readonly List<Heap> _heaps;
    readonly List<Hen> _hens;
    readonly List<Gate> _gates;
    readonly Hen _dog = new() { At = new(-Street.X - .57f, 3) };
    readonly Walker _master;
    readonly Vector2 _fire = Street.Spread(4.94f, 8.05f);
    readonly List<Alley> _alleys = [];
    readonly Vector2[] _lanes;
    readonly int _most;
    public readonly List<Lantern> Lamps = [];
    public readonly List<Gate> Gates;
    /// <summary>How high the fire burns, 0 to 1.</summary>
    public float Heat = .8f;
    float _clock, _next = 2, _cheer;

    static Vector2 At(float x, float y) => Street.Spread(x, y);

    public Town(Crowd crowd, List<Gate> gates, int most, Walls walls)
    {
        _s = new() { Walls = walls };
        (_c, Gates, _most) = (crowd, gates, most);
        _lanes = [At(6.3f, -11), At(-6.3f, -11)];
        // Between two houses, and round the back of one of them.
        _alleys.Add(new() { Mouth = new(10.35f, 1.87f), Through = new(14.35f, 1.87f), End = new(14.45f, 3.2f) });
        _alleys.Add(new() { Mouth = new(-10.35f, .58f), Through = new(-13.95f, .58f), End = new(-14.05f, 2.2f) });
        _piles = [.. (((float X, float Y, int N)[])[(-6.95f, 8, 2), (6.72f, 7.95f, 3), (10, .05f, 1), (-9.98f, -5.95f, 2), (10, -6.6f, 1), (-3.75f, 8.03f, 0)]).Select(p => new Pile { At = At(p.X, p.Y), Items = [.. Enumerable.Range(0, p.N).Select(_ => _s.Pick(Goods))] })];
        _tables = [new() { At = At(9.75f, -2.14f) }, new() { At = At(-9.75f, -2.14f) }];
        _stalls = [new() { At = At(1, 8.06f), End = -1, Kind = 0 }, new() { At = At(-2, 8.06f), Kind = 1 }, new() { At = At(-9.98f, 3.71f), Turn = MathF.PI / 2, Kind = 2 }];
        foreach (var s in _stalls) s.Count = _s.Dice.Next(6, 13);
        Vector2[] trees = [At(-10.16f, 6.81f), At(10.12f, 4.09f), At(-10.35f, -.43f), At(9.85f, -5.14f)];
        _heaps = [.. trees.Select(t => new Heap { At = t, Amount = _s.Span(.3f, 1) })];
        _hens = [.. (((float X, float Y)[])[(9.35f, -6.6f), (9.1f, -6.2f), (9.5f, -6)]).Select(h => new Hen { At = At(h.X, h.Y), Home = At(h.X, h.Y), To = At(h.X, h.Y), Yaw = _s.Span(0, 6) })];
        foreach (var side in (int[])[-1, 1]) foreach (var y in (float[])[-3.8f, side > 0 ? 2.7f : 1.9f, 5.3f])
        {
            var l = new Lantern { At = At(side * 9.82f, y) };
            if (y < 0 && side > 0) l.Level = l.Goal = .06f;
            Lamps.Add(l);
        }

        // What stands about, for people to walk round.
        void Stands(Vector2 at, float r) => _s.Things.Add(new(at.X, at.Y, r));
        foreach (var p in _piles) Stands(p.At, .3f);
        foreach (var t in _tables) { Stands(t.At, .42f); Stands(t.At + new Vector2(0, .68f), .18f); Stands(t.At - new Vector2(0, .68f), .18f); }
        foreach (var t in trees) Stands(t, .5f);
        foreach (var s in _stalls) Stands(s.At, .42f);
        foreach (var l in Lamps)
        {
            Stands(l.At, .08f);
            var side = Math.Sign(l.At.X);
            Stands(l.At + new Vector2(0, -.36f * side), .2f); Stands(l.At + new Vector2(0, -.68f * side), .14f);
            if (side > 0 || l.At.Y < 5) Stands(l.At + new Vector2(0, .44f * side), .14f);
        }
        foreach (var side in (int[])[-1, 1]) { foreach (var y in (float[])[-6.28f, -2.9f, 1.1f, 4.42f, 6.55f]) Stands(new(side * 8.88f, y), .1f); Stands(At(side * 5, -13.6f), .5f); }
        Stands(At(-4.9f, 7.91f), .08f); Stands(At(9.53f, -.77f), .24f); Stands(At(9.23f, 7.73f), .52f); Stands(At(-9.31f, -7.62f), .52f);
        _gates = [.. gates.Where(g => !Blocked(g))];

        Walker Start(Looks look, float x, float y, Func<Walker, IEnumerator> day) => _s.Add(look, At(x, y), day);
        Start(new(0x4d7956, 0x54322b, 0xbc7342, 1.02f, Hat.Brim), -9, -1, Porter);
        Start(new(0xb36d32, 0x392935, 0x965437, 1.07f, Beard: true), 9, -5, Porter);
        Start(new(0x426d6a, 0x723a28, 0xd68955, 1.06f, Hat.Cap), -9, 5, Lamplighter);
        Start(new(0x685283, 0xd7c6ad, 0xe6a571, 1.02f, Hat.Bun), -3, 7, Sweeper);
        Start(new(0x864345, 0x5f3724, 0xf5bb84, 1.11f, Hat.Bun, 0xe5c9a6), 3, 7, Innkeeper);
        Walker? friend = null;
        _master = Start(new(0x9e4638, 0xbc6a37, 0xf4c995, .79f, Hat.Cap), -4, 7, p => Child(p, () => friend));
        friend = Start(new(0xc88235, 0x332027, 0xad6b51, .74f, Hat.Cap), -2, 7, p => Child(p, () => _master));
        Start(new(0x334268, 0xdacbb3, 0x9c6047, 1.19f, Hat.Wizard, 0, true), 4, -7.3f, Wizard);
        Looks[] keepers = [new(0x4b856c, 0x543626, 0xc3885b, 1, Hat.Cook, 0xe5c9a6), new(0x744933, 0xccc1af, 0xf1b078, 1.04f, Hat.Bun, 0xe5c9a6), new(0x774156, 0x30272d, 0x975033, .98f, Hat.Cap, 0xc9d6b8)];
        for (var i = 0; i < 3; i++) { var s = _stalls[i]; _s.Add(keepers[i], Behind(s), p => { p.Still = true; return Keeper(p, s); }); }
        // The day has already begun when the duel opens.
        for (var i = 0; i < 300; i++) Live(.1f);
    }

    static Vector2 Way(float a) => new(MathF.Cos(a), MathF.Sin(a));
    static Vector2 Front(Stall s) => s.At + new Vector2(MathF.Sin(s.Turn), -MathF.Cos(s.Turn)) * .68f;
    static Vector2 Behind(Stall s) => s.At + Way(s.Turn) * .96f * s.End + new Vector2(MathF.Sin(s.Turn), -MathF.Cos(s.Turn)) * .1f;
    static Vector2 Beside(Vector2 o, float d = .58f)
    {
        var w = o - Street.At(Street.Near(o));
        var l = Math.Max(.001f, w.Length());
        return o - w / l * Math.Min(d, Math.Max(.3f, l - .6f));
    }
    /// <summary>Beside a table, at one of its two stools.</summary>
    static Vector2 Stool(Table t, int i) => t.At + new Vector2(-Math.Sign(t.At.X) * .22f, i > 0 ? 1.1f : -1.1f);
    static Vector2 Strand(float s) => Street.At(s, Street.Stand(s));
    Vector2 Spot() => Strand(_s.Dice.NextSingle() * Street.Length);
    static Vector2 Beyond(Gate g) => Street.At(Street.Near(g.Out), .62f);

    /// <summary>Something stands on the way from the walk to the step.</summary>
    bool Blocked(Gate g)
    {
        Vector2 a = Beyond(g), d = g.Inside - a;
        foreach (var t in _s.Things.Append(new(_fire.X, _fire.Y + .45f, 1.1f)).Concat(_stalls.Select(s => new Vector3(Behind(s).X, Behind(s).Y, .25f))))
        {
            var o = new Vector2(t.X, t.Y);
            if ((a + d * Math.Clamp((o - a).Dot(d) / d.LengthSquared(), 0, 1)).DistanceTo(o) < t.Z + .31f) return true;
        }
        return false;
    }

    /// <summary>How high the ground is on the way through a door: 0 outside, 1 inside.</summary>
    static float Rise(float f) => .145f * Mathf.SmoothStep(.1f, .3f, f * 1.47f);

    // Days.

    IEnumerator Enter(Walker p, Gate g)
    {
        yield return _s.Walk(p, Beyond(g));
        while (g.Busy) yield return null;
        g.Busy = true;
        yield return _s.Through(p, Beyond(g));
        yield return _s.Face(p, g.Out);
        g.Goal = 1;
        yield return _s.Wait(.5f);
        yield return _s.Through(p, g.Out);
        yield return _s.Through(p, g.Inside, Rise, .5f);
        p.Gone = p.Still = true; p.Z = 0; g.Goal = 0;
        yield return _s.Wait(.9f);
        g.Busy = false;
    }

    IEnumerator Leave(Walker p, Gate g)
    {
        while (g.Busy) yield return null;
        g.Busy = true; p.Gone = false; p.Still = true;
        p.At = p.Was = g.Inside; p.Z = Rise(1);
        var d = g.Out - g.Inside;
        p.Yaw = MathF.Atan2(d.X, -d.Y);
        g.Goal = 1;
        yield return _s.Wait(.7f);
        yield return _s.Through(p, g.Out, f => Rise(1 - f), .5f);
        yield return _s.Through(p, Beyond(g));
        g.Goal = 0; g.Busy = false;
    }

    IEnumerator Out(Walker p, Alley a)
    {
        yield return _s.Walk(p, a.Mouth);
        yield return _s.Through(p, a.Mouth);
        while (a.Busy) yield return null;
        a.Busy = true;
        yield return _s.Through(p, a.Through);
        yield return _s.Through(p, a.End);
        a.Busy = false;
    }

    IEnumerator In(Walker p, Alley a)
    {
        while (a.Busy) yield return null;
        a.Busy = true; p.Gone = false; p.Still = true; p.At = p.Was = a.End;
        yield return _s.Through(p, a.Through);
        yield return _s.Through(p, a.Mouth);
        a.Busy = false;
    }

    /// <summary>Now and then somebody has something to do indoors, and may come out of another house.</summary>
    IEnumerator Indoors(Walker p, float chance)
    {
        if (_gates.Count == 0 || !_s.Chance(chance)) yield break;
        yield return Enter(p, _s.Pick(_gates));
        yield return _s.Wait(_s.Span(3, 14));
        yield return Leave(p, _s.Pick(_gates));
    }

    IEnumerator Greet(Walker p, float seconds = 1.4f) { p.Aim.Wave = .8f; yield return _s.Wait(seconds); p.Aim.Wave = 0; }

    IEnumerator Porter(Walker p)
    {
        while (true)
        {
            var from = _piles.Where(o => o.Items.Count > 0).OrderByDescending(o => o.Items.Count).ElementAtOrDefault(_s.Dice.Next(2)) ?? _s.Pick(_piles);
            yield return _s.Walk(p, Beside(from.At));
            yield return _s.Face(p, from.At);
            if (from.Items.Count > 0)
            {
                yield return _s.Handle(p, true, () => { if (from.Items.Count > 0) { p.Holds = from.Items[^1]; from.Items.RemoveAt(from.Items.Count - 1); } });
                var low = _stalls.Find(s => s.Count + s.Due < 6);
                if (p.Holds != Thing.None && low is not null)
                {
                    low.Due += 6;
                    yield return _s.Walk(p, Front(low), .5f);
                    yield return _s.Face(p, low.At);
                    yield return _s.Handle(p, false, () => { p.Holds = Thing.None; low.Due -= 6; low.Count = Math.Min(12, low.Count + 6); });
                }
                else if (p.Holds != Thing.None)
                {
                    var to = _piles.Where(o => o != from && o.Items.Count + o.Due < 4).OrderBy(o => o.Items.Count).ElementAtOrDefault(_s.Dice.Next(2)) ?? from;
                    to.Due++;
                    yield return _s.Walk(p, Beside(to.At), .5f);
                    yield return _s.Face(p, to.At);
                    yield return _s.Handle(p, true, () => { to.Items.Add(p.Holds); p.Holds = Thing.None; to.Due--; });
                }
            }
            if (_s.Chance(.3f)) yield return Greet(p);
            yield return _s.Wait(_s.Span(.6f, 4));
            yield return Indoors(p, .16f);
        }
    }

    IEnumerator Lamplighter(Walker p)
    {
        p.Tool = (_, hand) => { _c.Rod(0x5a3a26, hand + new Vector3(0, 0, -.5f), hand + new Vector3(0, 0, .95f), .02f); _c.Glow(0xffc85a, hand + new Vector3(0, 0, 1), new(.045f, .045f, .08f)); };
        p.Aim.Reach = .5f;
        while (true)
        {
            // Most lamps burn. One that is out is lit first; now and then one is put out to trim its wick.
            var dark = Lamps.FindAll(l => l.Goal < .5f);
            var lamp = _s.Pick(dark.Count > 0 && (dark.Count > 2 || _s.Chance(.7f)) ? dark : Lamps);
            yield return _s.Walk(p, Beside(lamp.At, .45f));
            yield return _s.Face(p, lamp.At);
            p.Aim.Reach = 1;
            yield return _s.Wait(1.1f);
            lamp.Goal = lamp.Goal > .5f ? .06f : 1;
            yield return _s.Wait(.6f);
            p.Aim.Reach = .5f;
            yield return _s.Wait(_s.Span(1, 5));
        }
    }

    IEnumerator Sweeper(Walker p)
    {
        p.Tool = (w, hand) =>
        {
            var turn = new Basis(new Vector3(0, 0, 1), w.Yaw);
            var end = new Vector3(w.At.X, w.At.Y, Ground + .05f) + turn * new Vector3(.16f * MathF.Sin(w.Sweep), -.42f, 0);
            _c.Rod(0x8a5f38, hand + new Vector3(0, 0, .32f), end, .02f);
            _c.Box(0xd9b066, end, new(.24f, .09f, .13f), turn);
        };
        p.Aim.Reach = .55f;
        while (true)
        {
            var heap = _heaps.OrderByDescending(h => h.Amount).ElementAt(_s.Dice.Next(2));
            yield return _s.Walk(p, Beside(heap.At, 1.35f));
            yield return _s.Face(p, heap.At);
            p.Aim.Lean = .25f;
            while (heap.Amount > .06f) { yield return null; p.Sweep += _s.Step * 5; heap.Amount = Math.Max(0, heap.Amount - _s.Step * .14f); }
            p.Aim.Lean = 0;
            yield return _s.Wait(_s.Span(2, 6));
            if (_s.Chance(.4f)) yield return Greet(p);
            yield return Indoors(p, .2f);
        }
    }

    IEnumerator Innkeeper(Walker p)
    {
        while (true)
        {
            yield return _s.Walk(p, At(3, 7.42f));
            yield return _s.Face(p, At(3, 9));
            yield return _s.Handle(p, false, () => p.Holds = Thing.Mug);
            var seats = _tables.SelectMany(t => ((int[])[0, 1]).Select(i => (T: t, I: i))).Where(s => !s.T.Mugs[s.I]).ToList();
            var (table, seat) = seats.Count > 0 ? _s.Pick(seats) : (_s.Pick(_tables), 0);
            yield return _s.Walk(p, Stool(table, seat));
            yield return _s.Face(p, table.At);
            yield return _s.Handle(p, false, () => { p.Holds = Thing.None; table.Mugs[seat] = true; });
            yield return _s.Wait(.4f);
            if (_s.Chance(.5f)) yield return Greet(p);
            // On the way back a log for the fire.
            if (Heat < .55f)
            {
                yield return _s.Walk(p, At(3, 7.42f));
                yield return _s.Face(p, At(3, 9));
                yield return _s.Handle(p, true, () => p.Holds = Thing.Log);
                yield return _s.Walk(p, At(5, 7.42f));
                yield return _s.Face(p, At(5, 8));
                yield return _s.Handle(p, true, () => { p.Holds = Thing.None; Heat = 1; });
            }
            yield return _s.Wait(_s.Span(1, 5));
        }
    }

    IEnumerator Keeper(Walker p, Stall s)
    {
        while (true)
        {
            yield return _s.Face(p, s.At + new Vector2(MathF.Sin(s.Turn), -MathF.Cos(s.Turn)) * 2 + Way(s.Turn) * .9f * s.End);
            yield return _s.Wait(_s.Span(2, 6));
            var r = _s.Dice.NextSingle();
            if (r < .35f) yield return Greet(p, 2);
            else if (r < .8f) yield return _s.Handle(p, false, () => { });
            else yield return _s.Face(p, p.At + new Vector2(_s.Span(-2, 2), -1));
        }
    }

    IEnumerator Child(Walker p, Func<Walker?> friend)
    {
        while (true)
        {
            var o = friend();
            yield return _s.Walk(p, o is { Gone: false } && _s.Chance(.6f) ? Strand(Street.Near(o.At) + _s.Span(1, 3)) : Spot(), _s.Span(1, 1.35f));
            if (_s.Chance(.5f)) { if (friend() is { Gone: false } f) yield return _s.Face(p, f.At); yield return Greet(p, _s.Span(.8f, 2)); }
            else yield return _s.Wait(_s.Span(.3f, 2.4f));
            yield return Indoors(p, .14f);
        }
    }

    // The wizard strolls. Where a lamp is out, a wave of the staff is enough.
    readonly List<(Vector3 At, float Since, float Seed)> _magic = [];
    IEnumerator Wizard(Walker p)
    {
        p.Tool = (w, hand) =>
        {
            var tip = hand + new Vector3(0, 0, .85f);
            _c.Rod(0x382623, new(hand.X, hand.Y, Ground), hand + new Vector3(0, 0, .81f), .023f);
            var k = 1 + w.Now.Wave + .12f * MathF.Sin(_clock * 2.3f);
            _c.Glow(0x7be8ee, tip, new Vector3(.062f, .062f, .11f) * k);
            // Small lights go round the tip, wider while it is at work.
            for (var i = 0; i < 3; i++) { var a = _clock * 1.9f + i * MathF.Tau / 3; var r = .13f + .2f * w.Now.Wave; _c.Glow(0xc9fbff, tip + new Vector3(r * MathF.Cos(a), r * MathF.Sin(a), .06f * MathF.Sin(a * 2 + i)), new(.018f, .018f, .018f)); }
        };
        p.Aim.Reach = .4f;
        while (true)
        {
            yield return _s.Walk(p, Spot(), .42f);
            if (Lamps.Find(l => l.Goal < .5f && l.At.DistanceTo(p.At) < 3.4f) is { } lamp)
            {
                yield return _s.Face(p, lamp.At);
                p.Aim.Wave = 1;
                yield return _s.Wait(.5f);
                for (var i = 0; i < 12; i++) _magic.Add((new Vector3(lamp.At.X, lamp.At.Y, Ground + 1.85f), _clock + i * .03f, i));
                yield return _s.Wait(.4f);
                lamp.Goal = 1;
                yield return _s.Wait(.8f);
                p.Aim.Wave = 0;
            }
            else yield return _s.Wait(_s.Span(2, 7));
        }
    }

    // Passers-by: in by one lane, perhaps an errand, out by another.
    void PullsCart(Walker p, Vector3 hand)
    {
        var f = new Vector2(MathF.Sin(p.Yaw), -MathF.Cos(p.Yaw));
        var c = p.Cart ?? p.At - f * .9f;
        var to = p.At - c;
        var l = to.Length();
        if (l > .86f) c += to * ((l - .86f) / l);
        p.Cart = c;
        var yaw = MathF.Atan2(to.X, -to.Y);
        var q = new Basis(new Vector3(0, 0, 1), yaw);
        Vector3 B(float x, float y, float z) => q * new Vector3(x, y, z) + new Vector3(c.X, c.Y, Ground);
        _c.Shade(B(0, .05f, .012f), .85f, .95f);
        _c.Box(0x8a5a34, B(0, 0, .27f), new(.5f, .66f, .07f), q);
        foreach (var s in (int[])[-1, 1])
        {
            _c.Box(0x6d4226, B(s * .25f, 0, .37f), new(.04f, .66f, .16f), q);
            _c.Rod(0x4a2d1c, B(s * .29f, .05f, .2f), B(s * .34f, .05f, .2f), .2f); _c.Rod(0xb47c39, B(s * .3f, .05f, .2f), B(s * .35f, .05f, .2f), .06f);
            _c.Rod(0x6d4226, B(s * .2f, -.3f, .3f), B(s * .15f, -.78f, .42f), .02f);
        }
        for (var i = 0; i < p.Load.Count; i++) _c.Thing(p.Load[i], B((i % 2 - .5f) * .24f, (i / 2 - .6f) * .26f, .3f), yaw + i);
    }

    IEnumerator Visitor(Walker p, object from, object leave)
    {
        if (from is Gate g) yield return Leave(p, g); else if (from is Alley way) yield return In(p, way);
        if (p.Tool is not null)
        {
            // A trader with a cart sets goods down where there is room, or takes some along. Beside the table the street is too narrow for it.
            foreach (var o in _piles.Where(o => o.At.Y < -4).OrderBy(_ => _s.Dice.Next()).Take(2).ToList())
            {
                yield return _s.Walk(p, Beside(o.At, .7f), .46f);
                yield return _s.Face(p, o.At);
                if (p.Load.Count > 0 && o.Items.Count < 3) yield return _s.Handle(p, true, () => { o.Items.Add(p.Load[^1]); p.Load.RemoveAt(p.Load.Count - 1); });
                else if (o.Items.Count > 0 && p.Load.Count < 5) yield return _s.Handle(p, true, () => { if (o.Items.Count > 0) { p.Load.Add(o.Items[^1]); o.Items.RemoveAt(o.Items.Count - 1); } });
            }
            yield return _s.Walk(p, (Vector2)leave, .46f);
            yield break;
        }
        var errand = _s.Dice.NextSingle();
        if (errand < .42f)
        {
            var s = _s.Pick(_stalls);
            yield return _s.Walk(p, Front(s));
            yield return _s.Face(p, s.At);
            yield return _s.Wait(_s.Span(1, 3));
            if (s.Count > 2) yield return _s.Handle(p, false, () => { s.Count = Math.Max(0, s.Count - _s.Dice.Next(1, 4)); p.Holds = Thing.Basket; });
            yield return Greet(p, .9f);
        }
        else if (errand < .66f)
        {
            var t = _s.Pick(_tables);
            var i = Array.IndexOf(t.Mugs, true);
            yield return _s.Walk(p, Stool(t, i));
            yield return _s.Face(p, t.At);
            if (i >= 0)
            {
                yield return _s.Handle(p, false, () => { t.Mugs[i] = false; p.Holds = Thing.Mug; });
                for (var k = 0; k < 3; k++) { p.Aim.Reach = 1; yield return _s.Wait(.9f); p.Aim.Reach = .5f; yield return _s.Wait(_s.Span(.8f, 2)); }
                yield return _s.Handle(p, false, () => p.Holds = Thing.None);
            }
            else yield return _s.Wait(2);
        }
        else if (errand < .8f)
        {
            if (_s.All.Find(o => o != p && !o.Gone && o.Speed < .1f) is { } o)
            {
                yield return _s.Walk(p, Strand(Street.Near(o.At) + .6f));
                yield return _s.Face(p, o.At);
                yield return Greet(p, _s.Span(1.5f, 3));
                yield return _s.Wait(_s.Span(1, 4));
            }
        }
        else if (errand < .9f)
        {
            yield return _s.Walk(p, At(4.2f, 7.42f));
            yield return _s.Face(p, _fire);
            p.Aim.Both = .8f;
            yield return _s.Wait(_s.Span(4, 8));
            p.Aim.Both = 0;
        }
        // With something in the hand it is too narrow between the houses.
        if (leave is Alley && p.Holds != Thing.None) leave = _s.Pick(_lanes);
        if (leave is Gate home) yield return Enter(p, home); else if (leave is Alley away) yield return Out(p, away); else yield return _s.Walk(p, (Vector2)leave);
    }

    static readonly uint[] Coats = [0x864345, 0x416b89, 0x4d7956, 0xb36d32, 0x685283, 0x426d6a, 0x9e4638, 0x365977, 0x814e93, 0x2e7781, 0x7a6a3c],
        Hairs = [0x5f3724, 0xd39654, 0x392935, 0xd7c6ad, 0x723a28, 0x30272d, 0xa27b52], Skins = [0xf5bb84, 0xebb186, 0xbc7342, 0x965437, 0xe6a571, 0x7d4a30];
    static readonly Hat[] Hats = [Hat.None, Hat.None, Hat.Cap, Hat.Pack, Hat.Brim, Hat.Bun];

    void Arrive()
    {
        // By a lane or out of a house. Carts keep to the lanes.
        var trader = _s.Chance(.25f) && !_s.All.Exists(p => p.Tool == PullsCart);
        object End() => !trader && _gates.Count > 0 && _s.Chance(.65f) ? _s.Pick(_gates) : trader || _s.Chance(.4f) ? _s.Pick(_lanes) : _s.Pick(_alleys);
        static Vector2 Of(object e) => e is Gate g ? g.Out : e is Alley a ? a.Mouth : (Vector2)e;
        object from = End(), to = End();
        // Not where somebody is just leaving.
        for (var i = 0; i < 9 && _s.All.Exists(o => !o.Gone && o.At.DistanceTo(Of(from)) < 1.6f); i++) from = End();
        if (_s.All.Exists(o => !o.Gone && o.At.DistanceTo(Of(from)) < 1.1f)) return;
        for (var i = 0; i < 9 && Of(to).DistanceTo(Of(from)) < 3; i++) to = End();
        var look = new Looks(_s.Pick(Coats), _s.Pick(Hairs), _s.Pick(Skins), _s.Span(.9f, 1.08f), trader ? Hat.Brim : _s.Pick(Hats), _s.Chance(.2f) ? 0xe5c9a6u : 0, _s.Chance(.2f));
        var p = _s.Add(look, Of(from), w => Visitor(w, from, to));
        p.Pace = _s.Span(.5f, .8f);
        if (from is Gate or Alley) p.Gone = p.Still = true;
        if (trader) { for (var i = _s.Dice.Next(2, 5); i > 0; i--) p.Load.Add(_s.Pick(Goods)); p.Tool = PullsCart; p.Aim.Both = .4f; }
    }

    // A dog that follows one of the children, and three hens that make way for everyone.
    static bool Chase(Hen o, Vector2 to, float speed, float dt)
    {
        var d = to - o.At;
        var l = d.Length();
        if (l < .04f) return false;
        o.Yaw += Mathf.AngleDifference(o.Yaw, MathF.Atan2(d.X, -d.Y)) * Math.Min(1, dt * 7);
        o.At += d / l * Math.Min(l, speed * dt);
        return true;
    }

    void Animals(float dt)
    {
        // The dog runs on the same track as everyone, so it never cuts across the table.
        float me = Street.Near(_dog.At), gap = _master.Gone ? 0 : (Street.Near(_master.At) - me + Street.Length * 1.5f) % Street.Length - Street.Length / 2;
        _dog.Walks = Math.Abs(gap) > .75f;
        var on = Street.At(me + Math.Sign(gap) * .3f);
        // It waits for whoever is before it.
        bool Before(Vector2 o, float r) => o.DistanceTo(_dog.At) < r && o.DistanceTo(on) < o.DistanceTo(_dog.At);
        if (_dog.Walks && _s.All.Exists(p => !p.Gone && (Before(p.At, .7f) || p.Cart is { } c && Before(c, .85f)))) _dog.Walks = false;
        if (_dog.Walks) { Chase(_dog, on, Math.Min(1.7f, .5f + Math.Abs(gap)), dt); _dog.Peck += dt * 13; }
        void Yield(Hen a, Vector2 to, float k) { var d = a.At - to; var l = d.Length(); if (l < k && l > .001f) a.At = to + d / l * k; }
        // Out of everybody's way, and out of everything that stands there.
        void Clear(Hen a, float r, float walker, float cart)
        {
            for (var i = 0; i < 4; i++)
            {
                foreach (var p in _s.All) if (!p.Gone) { Yield(a, p.At, walker + (p.Look.Hat == Hat.Wizard ? .08f : 0)); if (p.Cart is { } c) Yield(a, c, cart); }
                if (a != _dog) foreach (var o in _hens) if (o != a) Yield(a, o.At, .28f);
                foreach (var t in _s.Things) Yield(a, new(t.X, t.Y), t.Z + r);
                a.At += _s.Walls.Out(a.At, r);
            }
        }
        foreach (var h in _hens)
        {
            var near = _s.All.Find(p => !p.Gone && p.At.DistanceTo(h.At) < .6f);
            if (near is not null && h.Flee <= 0) h.Flee = 1;
            if (h.Flee > 0)
            {
                h.Flee -= dt;
                var w = near is null ? new Vector2(MathF.Sin(h.Yaw), -MathF.Cos(h.Yaw)) : (h.At - near.At).Normalized();
                var to = h.At + w * .5f;
                Chase(h, new(Math.Max(Street.X + .57f, to.X), to.Y), 1.3f, dt);
                h.Hop = Math.Abs(MathF.Sin(h.Flee * 20)) * .09f;
            }
            else
            {
                h.Hop = 0;
                if ((h.Go -= dt) < 0) { h.Go = _s.Span(1, 5); h.To = h.Home + new Vector2(_s.Span(-.35f, .35f), _s.Span(-.8f, .8f)); }
                h.Walks = Chase(h, h.To, .28f, dt);
                h.Peck += dt;
            }
            Clear(h, .24f, .4f, .62f);
        }
        Clear(_dog, .3f, .6f, .8f);
    }

    void DrawAnimals()
    {
        Func<float, float, float, Vector3> Frame(Hen o, out Basis q) { var b = q = new Basis(new Vector3(0, 0, 1), o.Yaw); var at = new Vector3(o.At.X, o.At.Y, Ground + o.Hop); return (x, y, z) => b * new Vector3(x, y, z) + at; }
        {
            var P = Frame(_dog, out var q);
            const uint fur = 0xb9783f;
            var s = _dog.Walks ? MathF.Sin(_dog.Peck) : 0;
            _c.Shade(P(0, 0, .012f), .5f, .7f);
            _c.Round(fur, P(0, 0, .27f), new Vector3(.12f, .23f, .12f), q); _c.Round(fur, P(0, -.25f, .4f), new Vector3(.1f, .12f, .1f), q);
            _c.Round(0xf0dcc0, P(0, -.35f, .37f), new Vector3(.05f, .08f, .05f), q); _c.Round(0x2a1d18, P(0, -.42f, .39f), .025f);
            foreach (var x in (int[])[-1, 1])
            {
                _c.Round(0x7d4a28, P(x * .09f, -.22f, .44f), new Vector3(.035f, .05f, .08f), q);
                _c.Rod(fur, P(x * .07f, -.13f, .2f), P(x * .07f, -.13f + .09f * s * x, .03f), .03f); _c.Rod(fur, P(x * .07f, .14f, .2f), P(x * .07f, .14f - .09f * s * x, .03f), .03f);
            }
            _c.Rod(fur, P(0, .2f, .32f), P(.09f * MathF.Sin(_clock * 9), .33f, .46f), .03f);
        }
        for (var i = 0; i < _hens.Count; i++)
        {
            var h = _hens[i];
            var P = Frame(h, out var q);
            float dip = !h.Walks && h.Flee <= 0 && MathF.Sin(h.Peck * 2.2f + i * 2) > .55f ? 1 : 0;
            uint c = i switch { 0 => 0xf3ead8, 1 => 0xb5622e, _ => 0xe8d3b0 };
            _c.Shade(P(0, 0, .012f - h.Hop), .3f, .36f);
            _c.Round(c, P(0, 0, .14f), new Vector3(.085f, .12f, .09f), q); _c.Round(c, P(0, .1f, .2f), new Vector3(.04f, .06f, .07f), q); _c.Round(c, P(0, -.1f - .05f * dip, .24f - .16f * dip), .045f);
            _c.Round(0xd23a2a, P(0, -.1f - .05f * dip, .29f - .16f * dip), new Vector3(.02f, .035f, .025f), q); _c.Round(0xf0a030, P(0, -.155f - .05f * dip, .235f - .17f * dip), new Vector3(.018f, .03f, .015f), q);
        }
    }

    void Live(float dt)
    {
        _clock += dt;
        foreach (var p in _s.All) if (p.Now.Wave > .2f) p.Sweep += dt * 9;
        _s.Pets.Clear(); _s.Pets.Add(new(_dog.At.X, _dog.At.Y, .22f));
        _s.Tick(dt);
        foreach (var g in Gates) g.Open += (g.Goal - g.Open) * Math.Min(1, dt * 5.5f);
        Animals(dt);
        Heat = Math.Max(0, Heat - dt * .009f);
        foreach (var h in _heaps) h.Amount = Math.Min(1, h.Amount + dt * .008f);
        foreach (var l in Lamps) l.Level += (l.Goal - l.Level) * Math.Min(1, dt * 3);
        if ((_next -= dt) < 0) { _next = _s.Span(3, 11); if (_s.All.Count < _most) Arrive(); }
    }

    static readonly uint[] Fruit = [0xc33b22, 0xca8b1c, 0x799739], Fallen = [0xe08a2c, 0xc2542a, 0xf0b44a];

    /// <summary>The next moment of the square; `dt` 0 only draws it.</summary>
    public void Tick(float dt)
    {
        if (dt > 0) Live(Math.Min(dt, .1f));
        _c.Begin();
        foreach (var p in _s.All) if (!p.Gone) _c.Person(p, Ground, _cheer);
        DrawAnimals();
        foreach (var o in _piles)
        {
            if (o.Items.Count > 0) _c.Shade(new(o.At.X, o.At.Y + .05f, Ground + .012f), 1.1f, .8f, .8f);
            for (var i = 0; i < o.Items.Count; i++) _c.Thing(o.Items[i], new Vector3(o.At.X, o.At.Y, Ground) + Slots[i % 4], o.At.X + i);
        }
        foreach (var t in _tables) for (var i = 0; i < 2; i++) if (t.Mugs[i]) _c.Thing(Thing.Mug, new(t.At.X + (i > 0 ? .1f : -.12f), t.At.Y + (i > 0 ? .28f : -.26f), Ground + .632f));
        foreach (var s in _stalls)
            for (var i = 0; i < s.Count; i++)
            {
                float x = i % 4 * .29f - .46f, y = -.23f + i / 4 * .15f;
                var w = Way(s.Turn);
                _c.Round(Fruit[(i % 4 + s.Kind) % 3], new Vector3(s.At.X + w.X * x - w.Y * y, s.At.Y + w.Y * x + w.X * y, Ground + .74f), new Vector3(.088f, .092f, .084f));
            }
        foreach (var h in _heaps)
        {
            var o = Beside(h.At, .86f);
            for (var i = 0; i < h.Amount * 16; i++)
            {
                float r = .112f * MathF.Sqrt(i), a = i * 2.4f;
                _c.Round(Fallen[i % 3], new(o.X + MathF.Cos(a) * r, o.Y + MathF.Sin(a) * r, Ground + .03f + .05f * Math.Max(0, .7f - r * 4)), new Vector3(.07f, .045f, .014f), new Basis(new Vector3(0, 0, 1), i * 1.7f));
            }
        }
        foreach (var l in Lamps) _c.Glow(0xffd38a, new(l.At.X, l.At.Y, Ground + 1.85f), new(.13f, .13f, .2f), .1f + .9f * l.Level);
        _magic.RemoveAll(m => _clock - m.Since > 1.3f);
        foreach (var (at, since, seed) in _magic)
        {
            var u = (_clock - since) / 1.3f;
            if (u < 0) continue;
            var a = seed * 2.4f + u * 5;
            _c.Glow(0x9df3f7, at + new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * (.5f * (1 - u) + .08f) + new Vector3(0, 0, .5f * u - .2f), Vector3.One * (.035f * (1 - u)));
        }
        _c.End();
    }
}
