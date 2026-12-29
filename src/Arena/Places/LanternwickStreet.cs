using System.Collections;
using Godot;

namespace Omnigrave.Arenas;

/// <summary>
/// How people share the street round the table. They keep to their right, step round whoever stands or walks before them and make room; after every
/// step they are set apart again, so that nobody is ever in anybody, or in anything. A person's day is a routine that yields once a frame (null),
/// or yields another routine to do first.
/// </summary>
sealed class Street
{
    /// <summary>The lane's inner edge: half its width, and how far it runs on the far and on the near side.</summary>
    public const float X = 9.55f, N = 7.7f, S = 7.2f;
    const float Body = .25f, W = 2 * X, H = N + S, Edge = X + 1.52f, End = N + 1.62f, Away = X + 2.47f;
    public const float Length = 2 * (W + H);
    static readonly float[] Corners = [0, W, W + H, 2 * W + H];

    public readonly List<Walker> All = [];
    public readonly List<Vector3> Things = [];
    /// <summary>Animals that people step round, while they look after themselves too.</summary>
    public readonly List<Vector3> Pets = [];
    /// <summary>What is built of the square itself.</summary>
    public required Walls Walls;
    public readonly Random Dice = new();
    /// <summary>Seconds since the last step.</summary>
    public float Step;

    public float Span(float a, float b) => a + (b - a) * Dice.NextSingle();
    public bool Chance(float p) => Dice.NextSingle() < p;
    public T Pick<T>(IReadOnlyList<T> l) => l[Dice.Next(l.Count)];

    /// <summary>The town was laid out for a small table: this moves a place out to where it stands round the real one.</summary>
    public static Vector2 Spread(float x, float y) => new(x + (X - 8.43f) * Math.Clamp(x / 7, -1, 1), y + (y > 0 ? N - 6.78f : S - 6.78f) * Math.Clamp(y / 5, -1, 1));

    // Along the lane.
    static float Wrap(float s) => (s % Length + Length) % Length;
    static Vector2 Side(float s) => s < W ? new(0, 1) : s < W + H ? new(1, 0) : s < 2 * W + H ? new(0, -1) : new(-1, 0);
    /// <summary>How far it is from one place along the lane to another, the short way: below 0 is back.</summary>
    static float Ahead(float a, float b) => Wrap(b - a + Length / 2) - Length / 2;

    public static Vector2 At(float s, float off = 0)
    {
        s = Wrap(s);
        var p = s < W ? new Vector2(s - X, N) : s < W + H ? new(X, N - (s - W)) : s < 2 * W + H ? new(X - (s - W - H), -S) : new(-X, -S + (s - 2 * W - H));
        if (off == 0) return p;
        // The way out turns gently where the lane turns.
        var o = Side(s);
        foreach (var c in Corners)
        {
            var d = Ahead(c, s);
            if (Math.Abs(d) >= .6f) continue;
            o = Side(Wrap(c - .01f)).Lerp(Side(Wrap(c + .01f)), (d + .6f) / 1.2f);
            break;
        }
        return p + o / Math.Max(Math.Abs(o.X), Math.Abs(o.Y)) * off;
    }

    public static float Near(Vector2 p)
    {
        float x = Math.Clamp(p.X, -X, X), y = Math.Clamp(p.Y, -S, N), best = float.MaxValue, at = 0;
        void Try(float s, float d) { if (d < best) (best, at) = (d, s); }
        Try(x + X, p.DistanceTo(new(x, N))); Try(W + N - y, p.DistanceTo(new(X, y)));
        Try(W + H + X - x, p.DistanceTo(new(x, -S))); Try(2 * W + H + y + S, p.DistanceTo(new(-X, y)));
        return at;
    }

    /// <summary>Where people stand: beyond both lanes, but on the long sides, where there is less room, in the outer one.</summary>
    public static float Stand(float s) { s = Wrap(s); return s < W || s >= W + H && s < 2 * W + H ? .62f : 1.05f; }
    /// <summary>On the long sides there is room to step toward the table, though nobody walks there without need.</summary>
    const float Spare = .6f;
    static float Inner(Vector2 p) => Math.Abs(p.Y) > S - Spare - .1f && Math.Abs(p.X) < X - 1.3f ? -Spare : -.06f;
    static float Lateral(Vector2 p) { var s = Near(p); Vector2 a = At(s), o = At(s, 1) - a; return (p - a).Dot(o) / o.LengthSquared(); }

    static float Turn(float a, float b, float k) => a + Mathf.AngleDifference(a, b) * Math.Min(1, k);
    static float Facing(Vector2 d) => MathF.Atan2(d.X, -d.Y);
    static float Wide(Walker p) => Body * p.Look.Size * (p.Look.Hat == Hat.Wizard ? 1.25f : 1);

    bool Clear(Walker p, Vector2 at)
    {
        if (Walls.Room(at) < Wide(p) + .01f) return false;
        foreach (var t in Things) if (at.DistanceTo(new(t.X, t.Y)) < t.Z + Body - .03f) return false;
        foreach (var o in All) if (o != p && !o.Gone && (o.At.DistanceTo(at) < .56f || o.Goal is { } g && g.DistanceTo(at) < .56f)) return false;
        return true;
    }

    public Walker Add(Looks look, Vector2 at, Func<Walker, IEnumerator> day)
    {
        var p = new Walker { Look = look, At = at };
        p.Doing.Push(day(p));
        All.Add(p);
        return p;
    }

    // What a day is made of.

    public IEnumerator Wait(float seconds) { for (var t = 0f; t < seconds; t += Step) yield return null; }

    public IEnumerator Face(Walker p, Vector2 to)
    {
        var want = Facing(to - p.At);
        for (var t = 0f; t < .45f; t += Step) { yield return null; p.Yaw = Turn(p.Yaw, want, Step * 9); }
    }

    /// <summary>A free place to stand, near a place along the street.</summary>
    Vector2? Free(Walker p, float s, float off)
    {
        for (var i = 0; i < 14; i++) { var q = At(s + (i % 2 == 1 ? -1 : 1) * ((i + 1) / 2) * .42f, off); if (Clear(p, q)) return q; }
        return null;
    }

    public IEnumerator Walk(Walker p, Vector2 to, float pace = 0)
    {
        if (pace == 0) pace = p.Pace;
        // Somebody is there already: stand next to them.
        if (to.Length() < Away && !Clear(p, to)) to = Free(p, Near(to), Math.Max(.6f, Lateral(to))) ?? to;
        p.Goal = to; p.Walks = true;
        var leaves = to.Length() > Away;
        if (p.At.Length() > Away) p.Outside = true;
        float end = Near(to), close = 0, still = 0, lean = 0, shy = 0;
        var mark = p.At;
        p.Way = Ahead(Near(p.At), end) < 0 ? -1 : 1;
        while (true)
        {
            yield return null;
            float s = Near(p.At), left = Ahead(s, end) * p.Way, far = to.DistanceTo(p.At);
            var last = left < .3f;
            if (last && (far < .05f || far < .75f && (close += Step) > 2.2f)) break;
            p.Outside = leaves && last || p.Outside && (Math.Abs(p.At.X) > Edge - .15f || Math.Abs(p.At.Y) > End - .1f);
            var inner = Inner(p.At);
            float room = Stand(s) > .9f ? .95f : .6f, mine = Lateral(p.At), aim = p.Way > 0 ? .04f : Math.Min(room, .62f), go = pace;
            foreach (var o in All)
            {
                if (o == p || o.Gone) continue;
                float gap = Ahead(s, Near(o.At)) * p.Way, lat = Lateral(o.At), cart = o.Cart is null ? 0 : .9f;
                var meets = o.Walks && o.Way == -p.Way;
                if (gap < -.2f || gap > (meets ? 2 : 1.05f + cart) || Math.Abs(lat - mine) > .56f) continue;
                // Round them: to the right of those who come, and on the roomier side of the others.
                float side = meets ? Math.Abs(lat - mine) < .12f ? -p.Way : Math.Sign(mine - lat) : lat > room / 2 ? -1 : 1;
                bool Fits(float v) => v >= inner && v <= room + .1f;
                if (Fits(lat + side * .58f)) aim = lat + side * .58f;
                else if (Fits(lat - side * .58f)) aim = lat - side * .58f;
                else if (!meets && gap < .75f + cart) go = Math.Min(go, .06f);
                if (!meets && o.Walks && gap < .7f + cart && Math.Abs(lat - mine) < .4f) go = Math.Min(go, .1f);
            }
            // No way through for a while: a step back and to one side, and after that the other way round the table.
            if (p.At.DistanceTo(mark) > .4f) { mark = p.At; still = 0; }
            else if ((still += Step) > 3 + shy * 2 && !(last && far < .75f))
            {
                still = 0; lean = 1.1f; p.Shift = Span(inner, room);
                if (++shy % 4 == 0 && Math.Abs(left) > 1) p.Way = -p.Way;
            }
            if (lean > 0) { lean -= Step; aim = p.Shift; go = pace * .8f; }
            var back = lean > .3f ? -1 : 1;
            // Where a tree or a barrel narrows the street, further in.
            for (var i = 0; i < 4 && aim > .05f && Walls.Room(At(s + p.Way * back * .3f, aim)) < Wide(p) + .03f; i++) aim *= .7f;
            var d = (last && back > 0 ? to : At(s + p.Way * back * Math.Clamp(Math.Abs(left), .12f, .5f), aim)) - p.At;
            var l = d.Length();
            if (l > 1e-4f)
            {
                // Never into somebody: only past them.
                var step = d / l * Math.Min(l, go * Step);
                foreach (var o in All)
                {
                    if (o == p || o.Gone) continue;
                    void Past(Vector2 at, float r) { var t = at - p.At; var far = t.Length(); if (far < r && far > .001f && step.Dot(t) is > 0 and var k) step -= t * (k / (far * far)); }
                    Past(o.At, Wide(p) + Wide(o) + .03f);
                    if (o.Cart is { } c) Past(c, Wide(p) + .47f);
                }
                p.At += step;
            }
            if (l > .06f) p.Yaw = Turn(p.Yaw, Facing(d), Step * 7);
        }
        p.Walks = false; p.Goal = null;
    }

    /// <summary>Straight through a door or past it; the others make way. `rise` is the height of the ground.</summary>
    public IEnumerator Through(Walker p, Vector2 to, Func<float, float>? rise = null, float pace = .62f)
    {
        p.Still = true;
        var from = p.At;
        float l = Math.Max(.001f, from.DistanceTo(to)), held = 0;
        for (var d = 0f; d < l;)
        {
            yield return null;
            var e = Math.Min(l, d + pace * Step);
            var next = from.Lerp(to, e / l);
            // Wait while somebody who will not budge is in the way.
            if (held < 4 && All.Exists(o => o != p && o.Still && !o.Gone && o.At.DistanceTo(next) < Wide(o) + Wide(p) && o.At.DistanceTo(next) < o.At.DistanceTo(p.At))) { held += Step; continue; }
            d = e; p.At = next; p.Z = rise?.Invoke(d / l) ?? 0; p.Yaw = Turn(p.Yaw, Facing(to - from), Step * 7);
        }
        p.Still = false;
    }

    /// <summary>Bends down or reaches out, does it at the deepest point, and comes back.</summary>
    public IEnumerator Handle(Walker p, bool low, Action then)
    {
        p.Aim.Both = 1; p.Aim.Lean = low ? .95f : .3f;
        yield return Wait(.55f);
        then();
        p.Aim.Lean = 0; p.Aim.Both = p.Holds is not Thing.None and not Thing.Mug and not Thing.Basket ? 1 : 0; p.Aim.Reach = p.Holds is Thing.Mug or Thing.Basket ? .6f : 0;
        yield return Wait(.45f);
    }

    public void Tick(float dt)
    {
        Step = dt;
        foreach (var p in All) p.Was = p.At;
        for (var i = All.Count; i-- > 0;) if (!Run(All[i].Doing)) All.RemoveAt(i);
        Apart();
        foreach (var p in All)
        {
            // The legs follow the way that was really made.
            var m = Math.Min(p.At.DistanceTo(p.Was), dt * 2);
            var speed = dt > 0 ? m / dt : 0;
            p.Moving = speed > .05f;
            if (p.Moving) p.Stride += m * 7.2f / p.Look.Size;
            var k = Math.Min(1, dt * 7);
            p.Speed += ((p.Moving ? Math.Min(1, speed / .42f) : 0) - p.Speed) * k;
            p.Now = p.Now.Toward(p.Aim, k);
        }
    }

    /// <summary>One frame of a day: false when it is over.</summary>
    static bool Run(Stack<IEnumerator> doing)
    {
        while (doing.TryPeek(out var now))
        {
            if (!now.MoveNext()) doing.Pop();
            else if (now.Current is IEnumerator first) doing.Push(first);
            else return true;
        }
        return false;
    }

    // The rounds a person takes up: the body, what is carried in front, and a cart behind.
    struct Round { public Walker P; public Vector2 At; public float R, Weight; public bool Cart; }
    readonly List<Round> _rounds = [];

    readonly List<Vector3> _stand = [];

    void Apart()
    {
        _stand.Clear(); _stand.AddRange(Things); _stand.AddRange(Pets);
        for (var turn = 0; turn < 12; turn++)
        {
            _rounds.Clear();
            foreach (var p in All)
            {
                if (p.Gone) continue;
                var w = p.Still ? 0 : p.Walks ? 1 : .3f;
                _rounds.Add(new Round { P = p, At = p.At, R = Wide(p), Weight = w });
                if (p.Holds is not Thing.None and not Thing.Mug || p.Now.Both > .5f && p.Moving) _rounds.Add(new Round { P = p, At = p.At + .34f * new Vector2(MathF.Sin(p.Yaw), -MathF.Cos(p.Yaw)), R = .19f, Weight = w });
                if (p.Cart is { } c) _rounds.Add(new Round { P = p, At = c, R = .46f, Weight = .3f, Cart = true });
            }
            var any = false;
            void Push(Round o, Vector2 by)
            {
                if (o.Cart) o.P.Cart += by; else o.P.At += by;
                for (var i = 0; i < _rounds.Count; i++) if (_rounds[i].P == o.P && _rounds[i].Cart == o.Cart) { var q = _rounds[i]; q.At += by; _rounds[i] = q; }
            }
            for (var i = 0; i < _rounds.Count; i++)
            {
                for (var j = 0; j < i; j++)
                {
                    Round a = _rounds[i], b = _rounds[j];
                    if (a.P == b.P) continue;
                    var d = a.At - b.At; var l = Math.Max(.001f, d.Length()); var e = a.R + b.R + .012f - l;
                    if (e <= 0) continue;
                    any = true;
                    var q = a.Weight + b.Weight; if (q == 0) q = 1;
                    Push(a, d / l * (e * a.Weight / q)); Push(b, -d / l * (e * b.Weight / q));
                }
                if (_rounds[i].P.Still) continue;
                foreach (var t in _stand)
                {
                    var a = _rounds[i]; var d = a.At - new Vector2(t.X, t.Y); var l = Math.Max(.001f, d.Length()); var e = t.Z + a.R - l;
                    if (e > 0) { any = true; Push(a, d / l * e); }
                }
                var wall = Walls.Out(_rounds[i].At, _rounds[i].R);
                if (wall != default) { any = true; Push(_rounds[i], wall); }
                // Never under the table, nor in a house.
                var me = _rounds[i];
                if (!me.P.Outside && Math.Abs(me.At.X) > Edge && Math.Abs(me.At.Y) < End) { any = true; Push(me, new(Math.Sign(me.At.X) * (Edge - .05f - Math.Abs(me.At.X)), 0)); me = _rounds[i]; }
                var deep = (me.At.Y > 0 ? N : S) + 1.05f;
                if (!me.P.Outside && Math.Abs(me.At.Y) > deep) { any = true; Push(me, new(0, Math.Sign(me.At.Y) * (deep - Math.Abs(me.At.Y)))); me = _rounds[i]; }
                float inX = X - .002f - Math.Abs(me.At.X), inY = (me.At.Y > 0 ? N : S) - Spare - .002f - Math.Abs(me.At.Y), over = me.R - Body;
                // Round the table's corners.
                if (inX < .6f && inY < .6f && inX > -over && inY > -over)
                {
                    float c = .6f - inX, e = .6f - inY, far = MathF.Sqrt(c * c + e * e), want = .6f + over;
                    if (far < want && far > .001f) { any = true; Push(me, new Vector2(Math.Sign(me.At.X) * c, Math.Sign(me.At.Y) * e) * ((want - far) / far)); }
                }
                else if (inX > -over && inY > -over) { any = true; Push(me, inX < inY ? new(Math.Sign(me.At.X) * (inX + over), 0) : new(0, Math.Sign(me.At.Y) * (inY + over))); }
            }
            if (!any) break;
        }
    }
}

enum Thing { None, Crate, Barrel, Sack, Pumpkin, Mug, Log, Basket }
enum Hat { None, Cap, Wizard, Cook, Pack, Brim, Bun }
sealed record Looks(uint Coat, uint Hair, uint Skin, float Size = 1, Hat Hat = Hat.None, uint Apron = 0, bool Beard = false);

/// <summary>How somebody holds themselves: an arm out, both out, bent, waving.</summary>
struct Pose
{
    public float Reach, Both, Lean, Wave;
    public readonly Pose Toward(Pose o, float k) => new() { Reach = Reach + (o.Reach - Reach) * k, Both = Both + (o.Both - Both) * k, Lean = Lean + (o.Lean - Lean) * k, Wave = Wave + (o.Wave - Wave) * k };
}

sealed class Walker
{
    public required Looks Look;
    public Vector2 At, Was;
    public Vector2? Goal, Cart;
    public float Z, Yaw, Stride, Speed, Pace = .62f, Shift, Sweep;
    public int Way = 1;
    public bool Walks, Moving, Still, Gone, Outside;
    public Pose Now, Aim;
    public Thing Holds;
    public Action<Walker, Vector3>? Tool;
    public readonly List<Thing> Load = [];
    public readonly Stack<IEnumerator> Doing = new();
}
