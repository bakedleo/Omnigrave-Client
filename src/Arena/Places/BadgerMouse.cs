using Godot;

namespace Omnigrave.Arenas;

/// <summary>The mouse of the Drowsy Badger: now at the cheese on the bar, now along the far rim of the table, never on the cards.</summary>
sealed class Mouse
{
    // What it does, one after the other: where it goes (x, y, z), how long it takes, and what it does there.
    enum Act { Run, Look, Eat, Hide }
    readonly record struct Step(Act Act, Vector3 To, float Takes);

    static readonly Vector3 Bar = new(0, 0, 2.67f), Rim = new(0, 0, .17f);
    static readonly (float Size, Step[] Way)[] Outings =
    [
        (.95f,
        [
            new(Act.Hide, Bar + new Vector3(20.4f, 28.9f, -1.3f), 7), new(Act.Run, Bar + new Vector3(20.7f, 27.9f, 0), .7f), new(Act.Look, default, 1.6f), new(Act.Run, Bar + new Vector3(21.45f, 26.36f, 0), .5f),
            new(Act.Eat, new(23.5f, 26.4f, 0), 6.5f), new(Act.Look, default, 1.4f), new(Act.Eat, new(23.5f, 26.4f, 0), 4), new(Act.Look, default, .7f), new(Act.Run, Bar + new Vector3(20.6f, 28, 0), .45f), new(Act.Run, Bar + new Vector3(20.4f, 28.9f, -1.3f), .5f)
        ]),
        (.44f,
        [
            new(Act.Hide, Rim + new Vector3(-6.4f, 7.4f, -.9f), 9), new(Act.Run, Rim + new Vector3(-6.2f, 6.4f, 0), .6f), new(Act.Look, default, 1.5f), new(Act.Run, Rim + new Vector3(-2.6f, 6.38f, 0), 1.3f), new(Act.Look, default, 1.8f),
            new(Act.Run, Rim + new Vector3(2.9f, 6.4f, 0), 1.6f), new(Act.Eat, new(3.5f, 6, 0), 3.4f), new(Act.Look, default, 1.1f), new(Act.Run, Rim + new Vector3(6.3f, 6.38f, 0), 1.1f), new(Act.Look, default, 1.2f), new(Act.Run, Rim + new Vector3(6.7f, 7.5f, -1.1f), .5f)
        ])
    ];

    readonly Crowd _crowd;
    readonly Node3D _hide;
    readonly float _round;
    public Mouse(ArenaView v)
    {
        _hide = v.Put(new Node3D());
        _crowd = new Crowd(v, _hide, true);
        foreach (var c in _hide.GetChildren()) if (c is GeometryInstance3D g) g.CustomAabb = new Aabb(new(-12, 0, -3), new(40, 34, 8));
        var m = _crowd.Look;
        m.SetShaderParameter("key", new Vector3(-.62f, -.25f, .74f).Normalized());
        m.SetShaderParameter("lit", new Vector3(1.05f, .82f, .6f));
        m.SetShaderParameter("shade", new Vector3(.45f, .31f, .29f));
        foreach (var (_, way) in Outings) foreach (var s in way) _round += s.Takes;
    }

    public void Tick(double time)
    {
        var t = (float)((time + 5) % _round);
        foreach (var (size, way) in Outings)
        {
            Vector3 from = way[^1].To, ahead = new(1, 0, 0);
            foreach (var s in way)
            {
                if (s.Act != Act.Run) { if (s.Act == Act.Hide) from = s.To; else if (s.Act == Act.Eat) ahead = s.To - from; }
                if (t < s.Takes)
                {
                    _hide.Visible = s.Act != Act.Hide;
                    if (!_hide.Visible) return;
                    var k = t / s.Takes;
                    if (s.Act == Act.Run) { var u = k * k * (3 - 2 * k); Draw(Over(from, s.To, u), s.To - from, size, (float)time, s.Act, (s.To - from).Length() * u / size, k); }
                    else Draw(from, ahead, size, (float)time, s.Act, 0, k);
                    return;
                }
                t -= s.Takes;
                if (s.Act == Act.Run) { ahead = s.To - from; from = s.To; }
            }
        }
    }

    // Over an edge, not through it: up first and then onward, or onward first and then down.
    static Vector3 Over(Vector3 a, Vector3 b, float u)
    {
        if (Math.Abs(b.Z - a.Z) < .5f) return a.Lerp(b, u);
        float soon = Math.Min(1, u * 1.8f), late = Math.Max(0, (u - .45f) / .55f), on = b.Z > a.Z ? late : soon;
        return new(Mathf.Lerp(a.X, b.X, on), Mathf.Lerp(a.Y, b.Y, on), Mathf.Lerp(a.Z, b.Z, b.Z > a.Z ? soon : late));
    }

    const uint Coat = 0x9a7e68, Dark = 0x7a6152, Pale = 0xf1e6da, Pink = 0xe0a096, Black = 0x1d1418;

    // It stands on `at` and faces `ahead`; `gone` is how far it has run, in its own lengths.
    void Draw(Vector3 at, Vector3 ahead, float size, float t, Act act, float gone, float k)
    {
        var c = _crowd;
        c.Begin();
        var turn = new Basis(new Vector3(0, 0, 1), MathF.Atan2(ahead.Y, ahead.X)).Scaled(Vector3.One);
        // It sits up to eat and to look.
        float up = act switch { Act.Eat => .95f, Act.Look => .5f, _ => 0 } * Mathf.SmoothStep(0, 1, Math.Min(1, Math.Min(k, 1 - k) * 5)), hop = act == Act.Run ? MathF.Abs(MathF.Sin(gone * 3.4f)) * .09f : 0;
        var nose = MathF.Sin(t * 26) * (MathF.Sin(t * .9f) > -.3f ? 1 : 0);
        Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z) * size;
        // The front half rises round the hips.
        float ca = MathF.Cos(up), sa = MathF.Sin(up);
        Vector3 F(float x, float y, float z) { float a = x + .25f, b = z - .3f; return P(-.25f + a * ca - b * sa, y, .3f + a * sa + b * ca + hop); }
        void Ball(uint col, Vector3 p, float a, float b, float h, float tilt = 0) => c.Round(col, p, new Vector3(a, b, h) * size, turn * new Basis(new Vector3(0, 1, 0), -tilt));
        c.Shade(P(0, 0, .02f), 1.9f * size, 1.1f * size, .8f);
        Ball(Coat, P(-.2f, 0, .4f + hop), .5f, .37f, .4f); Ball(Coat, F(.24f, 0, .42f), .4f, .29f, .31f, up); Ball(Pale, F(.2f, 0, .3f), .36f, .23f, .22f, up);
        foreach (var s in (int[])[-1, 1])
        {
            Ball(Coat, P(-.24f, .27f * s, .27f + hop), .3f, .14f, .27f);
            var step = act == Act.Run ? MathF.Sin(gone * 6.8f + s) : 0;
            Ball(Pink, P(.02f + step * .2f, .29f * s, .045f), .17f, .07f, .05f);
            // Paws: on the ground, or up at its mouth.
            var paw = act == Act.Eat ? F(.72f, .07f * s, .22f + .02f * MathF.Sin(t * 17)) : up > .1f ? F(.56f, .1f * s, .16f) : P(.46f - step * .22f, .13f * s, .05f);
            c.Rod(Coat, F(.4f, .13f * s, .3f), paw, .065f * size); Ball(Pink, paw, .085f, .055f, .05f);
        }
        // The head looks round while the rest keeps still.
        float look = act == Act.Look ? .7f * MathF.Sin(t * 1.9f) * MathF.Sin(t * .7f + 1) : 0, nod = act == Act.Eat ? .05f * MathF.Sin(t * 17) : 0;
        var neck = F(.58f, 0, .55f);
        var head = turn * new Basis(new Vector3(0, 0, 1), look) * new Basis(new Vector3(0, 1, 0), up * -.15f + .1f + nod);
        Vector3 H(float x, float y, float z) => neck + head * new Vector3(x, y, z) * size;
        void Bit(uint col, float x, float y, float z, float a, float b, float h) => c.Round(col, H(x, y, z), new Vector3(a, b, h) * size, head);
        Bit(Coat, 0, 0, .02f, .28f, .22f, .22f); Bit(Coat, .2f, 0, -.03f, .24f, .13f, .12f); Bit(Pale, .16f, 0, -.09f, .22f, .13f, .08f); Bit(Pink, .44f, 0, -.05f, .05f + .006f * nose, .05f, .045f);
        foreach (var s in (int[])[-1, 1])
        {
            var flick = .22f * MathF.Pow(Math.Max(0, MathF.Sin(t * 1.3f + s)), 8);
            var ear = head * new Basis(new Vector3(0, 0, 1), s * (.5f + flick)) * new Basis(new Vector3(1, 0, 0), -s * .42f);
            c.Round(Dark, H(-.08f, .18f * s, .26f), new Vector3(.05f, .19f, .21f) * size, ear); c.Round(Pink, H(-.045f, .185f * s, .26f), new Vector3(.04f, .14f, .155f) * size, ear);
            Bit(Black, .17f, .155f * s, .06f, .055f, .04f, t % 3.7f < .13f ? .01f : .06f); Bit(0xffffff, .2f, .185f * s, .085f, .014f, .01f, .014f);
            foreach (var e in (int[])[-1, 1]) c.Rod(0xf6efe6, H(.36f, .06f * s, -.05f), H(.32f, .36f * s, -.05f + e * .08f + .01f * nose), .008f * size);
        }
        if (act == Act.Eat) Ball(0xf0c257, F(.8f, 0, .24f), .1f, .13f, .1f);
        var last = P(-.6f, 0, .24f + hop);
        for (var i = 1; i <= 6; i++)
        {
            var p = P(-.6f - i * .21f, .13f * MathF.Sin(i * 1.15f + (act == Act.Run ? -gone * 5 : t * 1.4f)) * i * .28f, Math.Max(.045f, .24f - i * .08f));
            c.Rod(Pink, last, p, (.056f - i * .006f) * size); last = p;
        }
        c.End();
    }
}
