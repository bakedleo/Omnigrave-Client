using Godot;

namespace Omnigrave.Arenas;

// Who else is out there: a hauler that takes its time, two shuttles that don't, a ring station in orbit, a comet, and what burns up over the planet.
public sealed partial class Astral
{
    sealed class Ship { public ShaderMaterial Body = null!; public ShaderMaterial? Trail; public float Size, Round, Phase, Share; public Vector3 From, By, To; }
    readonly List<Ship> _ships = [];
    ShaderMaterial? _ring;
    static readonly Vector3 Station = (Planet * 1.0f + At(-.52f, .16f) * 1.35f).Normalized();

    void Traffic()
    {
        var q = _v.Quality;
        if (q == 0) return;
        MeshInstance3D Show(Mesh mesh, ShaderMaterial m) => _v.Put(new MeshInstance3D { Mesh = mesh, MaterialOverride = m, CustomAabb = Everywhere, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        ShaderMaterial Body(int order, float layer = 0)
        {
            var m = new ShaderMaterial { Shader = Shaders.File("arenas/astral_ship"), RenderPriority = order };
            m.SetShaderParameter("layer", layer);
            return m;
        }
        ShaderMaterial Streak(string kind, int order) => new() { Shader = Shaders.Get("arenas/astral_streak", "unshaded,blend_add,cull_disabled,depth_draw_never,shadows_disabled,fog_disabled", [kind]), RenderPriority = order };

        _ring = Body(-31);
        Show(StationMesh(q > 1 ? 36 : 20), _ring);
        var hauler = new Ship { Body = Body(-29, 1), Size = .062f, Round = 150, Phase = .82f, Share = .62f, From = new(-8, 7.5f, -.7f), By = new(0, 7.2f, .3f), To = new(9, 6.5f, 1.1f) };
        Show(Hauler(), hauler.Body);
        _ships.Add(hauler);
        (Vector3, Vector3, Vector3, float, float)[] ways = [(new(6, 6, 1.4f), new(1, 8, -.7f), new(-7, 5, .5f), 37, .1f), (new(-3, 9, -2.4f), new(-1, 7.5f, 1.2f), new(8, 5, .4f), 53, .55f), (new(-9, -3, 2), new(-7, 2, 2.6f), new(-4, 9, .2f), 61, .3f)];
        var shuttle = Shuttle();
        var trail = new ArrayMesh();
        {
            // Two crossed bands behind it, so that it has a width from every side.
            const float L = 1.5f, W = .035f;
            trail = Site.Made([new(-L, -W, 0), new(0, -W, 0), new(0, W, 0), new(-L, W, 0), new(-L, 0, -W), new(0, 0, -W), new(0, 0, W), new(-L, 0, W)],
                [new(0, 0), new(1, 0), new(1, 1), new(0, 1), new(0, 0), new(1, 0), new(1, 1), new(0, 1)], null, [0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7]);
        }
        for (var i = 0; i < (q == 1 ? 1 : 3); i++)
        {
            var (a, b, c, round, phase) = ways[i];
            var s = new Ship { Body = Body(-27, 2 + i), Trail = Streak("TRAIL", -28), Size = .026f, Round = round, Phase = phase, Share = .34f, From = a, By = b, To = c };
            Show(shuttle, s.Body); Show(trail, s.Trail);
            _ships.Add(s);
        }

        var quad = Site.Made([new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0)], [new(0, 0), new(1, 0), new(1, 1), new(0, 1)], null, [0, 1, 2, 0, 2, 3]);
        var comet = Streak("COMET", -37);
        comet.SetShaderParameter("sun", Sun); comet.SetShaderParameter("place", At(.62f, .40f));
        _sky.Add(comet);
        Show(quad, comet);
        var burn = Streak("METEOR", -32);
        burn.SetShaderParameter("globe_at", Planet);
        _sky.Add(burn);
        var n = q == 1 ? 3 : 7;
        var to = new float[n * 16];
        for (var i = 0; i < n; i++) { to[i * 16] = to[i * 16 + 5] = to[i * 16 + 10] = 1; to[i * 16 + 12] = i; }
        _v.Put(new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = quad, InstanceCount = n, Buffer = to }, MaterialOverride = burn, CustomAabb = Everywhere, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    void Fly(double time, Basis turn)
    {
        Vector3 sun = turn * Sun, planet = turn * Planet;
        void Set(ShaderMaterial m, Vector3 place, Basis axes, float there)
        {
            m.SetShaderParameter("place", place); m.SetShaderParameter("axes", axes); m.SetShaderParameter("there", there);
        }
        if (_ring is { } ring)
        {
            ring.SetShaderParameter("sun_here", sun); ring.SetShaderParameter("planet", planet); ring.SetShaderParameter("size", .055f);
            Set(ring, turn * Station * 7, turn * Upright(new Vector3(.5f, -.62f, .6f).Normalized()) * new Basis(new Vector3(0, 0, 1), (float)(time % 90 / 90 * Math.Tau)), 1);
        }
        foreach (var s in _ships)
        {
            var u = (float)((time / s.Round + s.Phase) % 1) / s.Share;
            var here = u < 1 ? Math.Clamp(MathF.Min(u, 1 - u) * 14, 0, 1) : 0;
            Vector3 P(float x) => s.From.Lerp(s.By, x).Lerp(s.By.Lerp(s.To, x), x);
            var p = P(MathF.Min(u, 1));
            var x = (s.By - s.From).Lerp(s.To - s.By, MathF.Min(u, 1)).Normalized();
            var y = new Vector3(0, 0, 1).Cross(x).Normalized();
            // Shuttles bank into the curve.
            var axes = new Basis(x, y, x.Cross(y)) * new Basis(new Vector3(1, 0, 0), s.Trail is null ? .22f : .9f * MathF.Sin(u * 3));
            Set(s.Body, p, axes, here);
            s.Body.SetShaderParameter("sun_here", sun); s.Body.SetShaderParameter("planet", planet); s.Body.SetShaderParameter("size", s.Size);
            if (s.Trail is { } t) Set(t, p - x * s.Size * 2.2f, axes, here);
        }
    }

    static Color T(int hex, float what = 0) => Carving.Tone(hex, what);

    /// <summary>A long spine with two rows of boxes, a house in front and four engines behind; it looks along +x and is some 30 long.</summary>
    static ArrayMesh Hauler()
    {
        var c = new Carving();
        Color grey = T(0xb9c0cc), dark = T(0x59627a);
        c.Box(dark, new(0, 0, 0), new(28, .9f, .9f));
        int[] tones = [0xd9803a, 0x4f86c6, 0xc9cbd2, 0xe0b64a, 0x5aa58c, 0xb8514a];
        for (var i = 0; i < 7; i++)
        {
            float x = -9.4f + i * 2.9f;
            c.Box(grey, new(x + 1.45f, 0, 0), new(.25f, 4.6f, 3.4f));
            foreach (var y in (ReadOnlySpan<float>)[-1.45f, 1.45f]) foreach (var z in (ReadOnlySpan<float>)[-.95f, .95f])
                if ((i * 5 + (y > 0 ? 2 : 0) + (z > 0 ? 3 : 0)) % 9 != 0) c.Box(T(tones[(i * 2 + (y > 0 ? 1 : 0) + (z > 0 ? 3 : 0)) % 6]), new(x, y, z), new(2.5f, 1.7f, 1.7f));
        }
        c.Box(grey, new(13.4f, 0, .3f), new(4.4f, 3, 2.6f), .55f).Box(T(0xffdf9a, .5f), new(14.3f, 0, 1.15f), new(1.6f, 2.5f, .4f), .8f).Box(dark, new(12, 0, 2.2f), new(1.2f, 1.6f, 1.4f)).Box(dark, new(12, 0, 3.6f), new(.12f, .12f, 1.8f));
        c.Box(grey, new(-13, 0, 0), new(3, 4, 3.4f));
        foreach (var y in (ReadOnlySpan<float>)[-1.2f, 1.2f]) foreach (var z in (ReadOnlySpan<float>)[-1, 1]) { c.Where = new(Basis.Identity, new(-14.4f, y, z)); c.Turned(dark, 8, new(0, .5f), new(-1.5f, .85f)); c.Turned(T(0x8fd0ff, 1), 8, new(-1.2f, .75f), new(-1.21f, 0)); c.Turned(T(0x5aa8ff, 1), 8, new(-1.3f, .6f), new(-3.6f, 0)); }
        c.Where = Transform3D.Identity;
        c.Box(T(0xff4a3a, .2f), new(12, 0, 4.6f), new(.4f, .4f, .4f)).Box(T(0xff4a3a, .3f), new(-11, 2.5f, 0), new(.4f, .4f, .4f)).Box(T(0x5aff8a, .4f), new(-11, -2.5f, 0), new(.4f, .4f, .4f));
        return c.Mesh();
    }

    static ArrayMesh Shuttle()
    {
        var c = new Carving();
        Color white = T(0xe8ebf2), blue = T(0x4a74b8), dark = T(0x4a5268);
        c.Box(white, new(-.2f, 0, 0), new(3.2f, 1.5f, 1.1f)).Box(white, new(2.2f, 0, -.05f), new(1.6f, 1.5f, 1), .35f).Box(T(0xffdf9a, .5f), new(1.7f, 0, .42f), new(.9f, 1.1f, .35f), .7f);
        foreach (var s in (ReadOnlySpan<float>)[-1, 1])
        {
            c.Face(blue, new(.8f, s * .7f, -.1f), new(-1.2f, s * 2.6f, -.3f), new(-1.9f, s * 2.6f, -.3f), new(-1.7f, s * .7f, -.1f));
            c.Face(blue, new(-.8f, s * .55f, .5f), new(-1.7f, s * .8f, 1.7f), new(-2.1f, s * .8f, 1.7f), new(-1.8f, s * .55f, .5f));
            c.Box(dark, new(-1.9f, s * .45f, 0), new(.7f, .6f, .7f)).Box(T(0xbfe6ff, 1), new(-2.35f, s * .45f, 0), new(.3f, .45f, .5f));
        }
        c.Box(T(0xff5040, .2f), new(-1.6f, 2.65f, -.3f), new(.3f, .3f, .3f)).Box(T(0x60ff90, .3f), new(-1.6f, -2.65f, -.3f), new(.3f, .3f, .3f));
        return c.Mesh();
    }

    /// <summary>A wheel that turns for weight, with lit windows, spokes, a hub and two sails for the sun.</summary>
    static ArrayMesh StationMesh(int n)
    {
        var c = new Carving();
        Color pale = T(0xd5d9e2), grey = T(0x8d95a8), blue = T(0x2f4f9a);
        for (var i = 0; i < n; i++)
        {
            float a = i * MathF.Tau / n, b = a + MathF.Tau / n;
            Vector3 P(float w, float r, float z) => new(MathF.Cos(w) * r, MathF.Sin(w) * r, z);
            var tone = i % 6 == 0 ? grey : pale;
            c.Face(tone, P(a, 11, -1.2f), P(b, 11, -1.2f), P(b, 11, 1.2f), P(a, 11, 1.2f));
            c.Face(tone, P(a, 11, 1.2f), P(b, 11, 1.2f), P(b, 9, 1), P(a, 9, 1));
            c.Face(tone, P(a, 11, -1.2f), P(b, 11, -1.2f), P(b, 9, -1), P(a, 9, -1));
            c.Face(T(0xffd58a, .5f), P(a, 9, -1), P(b, 9, -1), P(b, 9, 1), P(a, 9, 1));
            c.Face(T(0xffd58a, .5f), P(a, 11.05f, -.25f), P(b, 11.05f, -.25f), P(b, 11.05f, .25f), P(a, 11.05f, .25f));
        }
        for (var i = 0; i < 6; i++) { c.Where = new(new Basis(new Vector3(0, 0, 1), i * MathF.Tau / 6), Vector3.Zero); c.Box(grey, new(5.4f, 0, 0), new(8, .5f, .5f)); }
        c.Where = new(new Basis(new Vector3(0, 1, 0), -MathF.PI / 2), Vector3.Zero);
        c.Turned(pale, 10, new(-5.5f, .3f), new(-5, 1.3f), new(-2, 1.4f), new(-1.6f, 2.2f), new(1.6f, 2.2f), new(2, 1.4f), new(4, 1.2f), new(9, .4f));
        c.Where = Transform3D.Identity;
        foreach (var s in (ReadOnlySpan<float>)[-1, 1]) c.Box(blue, new(s * 5.4f, 0, 7.5f), new(8.6f, .1f, 2.6f));
        c.Box(grey, new(0, 0, 7.5f), new(4, .3f, .3f)).Box(T(0xff4a3a, .2f), new(0, 0, 9.4f), new(.6f, .6f, .6f)).Box(T(0xff4a3a, .3f), new(0, 0, -5.7f), new(.6f, .6f, .6f));
        return c.Mesh();
    }

    /// <summary>Dust that the sun finds in the cabin, and the two lamps on the rim.</summary>
    void Dust()
    {
        var q = _v.Quality;
        var rand = new Random(3);
        float R() => rand.NextSingle();
        var to = new List<float>();
        foreach (var l in _v.Data.Info["own"]["lamps"]) Row(to, new(Basis.Identity, V(l) + new Vector3(0, 0, .12f)), null, new(l[0].F < 0 ? 0 : .5f, 0, 0, l[0].F < 0 ? 1 : 2));
        if (!_mini && q > 1) for (var i = 0; i < (q == 2 ? 240 : 520); i++)
        {
            // Not over the table: nothing may dance before the cards.
            Vector3 p;
            do { p = new((R() - .5f) * 56, -28 + R() * 58, -4 + R() * 18); } while (MathF.Abs(p.X) < 11 && p.Y is > -20 and < 9);
            Row(to, new(Basis.Identity, p), null, new(R(), R(), R(), 0));
        }
        var m = new ShaderMaterial { Shader = Shaders.File("arenas/astral_dust"), RenderPriority = 4 };
        _room.Add(m);
        _v.Put(Set(new QuadMesh(), m, to, false, to.Count / 16));
    }
}
