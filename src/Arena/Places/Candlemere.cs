using Godot;

namespace Omnigrave.Arenas;

/// <summary>
/// Candlemere: the round common room of a tower school, with a window over a lake; as a miniature the castle itself, by moonlight.
/// Here are its candles, the lake and who crosses it, the moonlight that comes in, paper birds, and the northern lights.
/// </summary>
public sealed class Candlemere : Place
{
    public override Dictionary<string, string> Surfaces => new()
    {
        ["cat-body"] = "arenas/candlemere_cat", ["cat-head"] = "arenas/candlemere_cat_head",
        ["owl-body"] = "arenas/candlemere_owl", ["owl-wing"] = "arenas/candlemere_owl", ["owl-head"] = "arenas/candlemere_owl_head"
    };
    public override HashSet<string> Leaves => ["wax", "candle-flame", "candle-halo"];

    ArenaView _v = null!;
    readonly List<(ShaderMaterial M, Vector3[] Light)> _lit = [];
    readonly List<ShaderMaterial> _fleet = [];
    int _hearth = -1;

    public override void Build(ArenaView v)
    {
        _v = v;
        new Reach().Lattice(3.6f, 5.4f, 0x2f3e70, 4.6f).Lamp(-7.6f, 5.4f, 0x7a4a18).Lamp(7.8f, 4.6f, 0x5c3812, 1.8f).Motes(11, Reach.Up(1.8f), .05f, 0x8a5a1c, 0xffdf90, 1.7f, Reach.Shape.Star).Show(v);
        var site = new Site(v);
        Candles();
        Lake(site);
        Lights(site);
        Birds(site);
        if (v.Data.Mini) Water(site); else Hall(site);
        Tick(v.Time);
    }

    public override void Tick(double time)
    {
        var t = (float)(time % 3600);
        if (_hearth >= 0)
        {
            // The fire in the hearth: slow breath, quick shiver.
            var k = 1 + .10f * MathF.Sin(t * 7.1f) * MathF.Sin(t * 1.3f) + .07f * MathF.Sin(t * 12.3f) + .08f * MathF.Sin(t * 3.1f);
            foreach (var (m, light) in _lit)
            {
                var now = (Vector3[])light.Clone();
                now[_hearth] *= k;
                m.SetShaderParameter("lamp_light", now);
            }
        }
        if (_fleet.Count == 0) return;
        var boats = new Vector4[6];
        for (var i = 0; i < 6; i++)
        {
            // From the far mist round the star tower to the landing below the walls.
            var u = (t / 240 + i * .075f) % 1;
            Vector2 p = Way(u), q = Way(u + .002f) - p;
            boats[i] = new(p.X, p.Y, MathF.Atan2(q.Y, q.X), Math.Clamp(MathF.Min(u, 1 - u) * 25, 0, 1));
        }
        foreach (var m in _fleet) m.SetShaderParameter("boats", boats);
    }

    static readonly Vector2[] Stops = [new(-420, 690), new(-230, 560), new(40, 470), new(230, 400), new(330, 230), new(318, 60), new(282, -26)];
    static Vector2 Way(float u)
    {
        var x = Math.Clamp(u, 0, .9999f) * (Stops.Length - 1);
        var i = (int)x;
        Vector2 P(int j) => Stops[Math.Clamp(j, 0, Stops.Length - 1)];
        return P(i).CubicInterpolate(P(i + 1), P(i - 1), P(i + 2), x - i);
    }

    // ---- Candles ----

    void Candles()
    {
        var q = _v.Quality;
        var list = _v.Data.Info["own"]["candles"].ToList();
        var to = new float[list.Count * 16];
        for (var i = 0; i < list.Count; i++)
        {
            var c = list[i];
            ReadOnlySpan<float> row = [1, 0, 0, c[0].F, 0, 1, 0, c[1].F, 0, 0, 1, c[2].F, c[3].F, c[4].F, i * .618f % 1, c[5].F];
            row.CopyTo(to.AsSpan(i * 16));
        }
        void Show(Mesh mesh, string shader, int order) => _v.Put(new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = list.Count, Buffer = to },
            MaterialOverride = new ShaderMaterial { Shader = Shaders.File(shader), RenderPriority = order }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 20
        });
        Show(Taper(q switch { 0 => 6, 1 => 8, 2 => 12, _ => 18 }), "arenas/candlemere_candle", 0);
        Show(new QuadMesh(), "arenas/candlemere_glow", 4);
    }

    /// <summary>Wax with a hollow top and runs down its sides, a wick, a flame: turned round z, each in its own measures.</summary>
    static ArrayMesh Taper(int n)
    {
        var at = new List<Vector3>(); var way = new List<Vector3>(); var part = new List<Color>(); var index = new List<int>();
        void Turn(float kind, int sides, params ReadOnlySpan<Vector2> line)
        {
            var first = at.Count;
            for (var j = 0; j < line.Length; j++) for (var i = 0; i <= sides; i++)
            {
                var a = i * MathF.Tau / sides;
                Vector2 d = line[Math.Min(j + 1, line.Length - 1)] - line[Math.Max(j - 1, 0)], p = line[j];
                // Runs of wax: some sides are thicker near the top.
                var run = kind == 0 && p.X > .8f ? .10f * MathF.Max(0, MathF.Sin(a * 3 + 1)) * (1 + p.Y) : 0;
                at.Add(new((p.X + run) * MathF.Cos(a), (p.X + run) * MathF.Sin(a), p.Y));
                way.Add(new Vector3(-d.Y * MathF.Cos(a), -d.Y * MathF.Sin(a), d.X).Normalized());
                part.Add(new(kind, 0, 0));
            }
            for (var j = 0; j + 1 < line.Length; j++) for (var i = 0; i < sides; i++) { var a = first + j * (sides + 1) + i; index.AddRange([a, a + 1, a + sides + 1, a + 1, a + sides + 2, a + sides + 1]); }
        }
        Turn(0, n, new(0, -.10f), new(.72f, -.08f), new(.94f, -.005f), new(1.06f, -.05f), new(1, -.24f), new(1, -1));
        Turn(.5f, 4, new(.09f, .5f), new(.09f, -.3f));
        Turn(1, n, new(0, 2.5f), new(.10f, 2.05f), new(.27f, 1.5f), new(.43f, .95f), new(.40f, .52f), new(.2f, .26f), new(0, .2f));
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = at.ToArray(); arrays[(int)Mesh.ArrayType.Normal] = way.ToArray(); arrays[(int)Mesh.ArrayType.Color] = part.ToArray(); arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return m;
    }

    // ---- Outside ----

    void Lake(Site site)
    {
        var q = _v.Quality;
        var say = new List<string>();
        if (q > 1) say.Add("MIRROR");
        if (_v.Data.Mini && q > 0) say.Add("BOATS");
        var m = new ShaderMaterial { Shader = Shaders.Get("arenas/candlemere_lake", "unshaded,shadows_disabled", [.. say]) };
        site.Heaven(m);
        if (_v.Data.Mini) { m.SetShaderParameter("deep", Color.FromHtml("17386a")); m.SetShaderParameter("shoal", Color.FromHtml("3a719c")); }
        m.SetShaderParameter("lights", q > 0 ? .22f : 0);
        site.Lake(m);
        if (say.Contains("BOATS")) _fleet.Add(m);
        if (q > 0) Aurora(site);
        var star = Magic("STAR", "dfe9ff", true, 1.2f);
        star.SetShaderParameter("hazy", 0f);
        if (q > 0) site.Specks(star, [(new(_v.Data.Mini ? -300 : 0, 2000, 0), new(.4f, 0, 0, 0))], -5);
    }

    void Aurora(Site site)
    {
        const int N = 60, M = 5;
        var at = new List<Vector3>(); var on = new List<Vector2>(); var which = new List<Color>(); var index = new List<int>();
        var curtains = _v.Quality == 1 ? 2 : 3;
        for (var k = 0; k < curtains; k++)
        {
            var first = at.Count;
            float mid = 1.5f + (k - 1) * .34f, wide = 1.5f, foot = 300 + 150 * k, high = 780 + 90 * k;
            for (var j = 0; j <= M; j++) for (var i = 0; i <= N; i++)
            {
                float u = i / (float)N, a = mid + (.5f - u) * wide;
                at.Add(new(MathF.Cos(a) * (1950 - 60 * k), MathF.Sin(a) * (1950 - 60 * k), foot + high * j / M + 120 * MathF.Sin(u * 5 + k * 2)));
                on.Add(new(u, j / (float)M)); which.Add(new(k * .1f, 0, 0));
            }
            for (var j = 0; j < M; j++) for (var i = 0; i < N; i++) { var a = first + j * (N + 1) + i; index.AddRange([a, a + 1, a + N + 1, a + 1, a + N + 2, a + N + 1]); }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = at.ToArray(); arrays[(int)Mesh.ArrayType.TexUV] = on.ToArray(); arrays[(int)Mesh.ArrayType.Color] = which.ToArray(); arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        var m = new ShaderMaterial { Shader = Shaders.File("arenas/candlemere_aurora"), RenderPriority = -15 };
        m.SetShaderParameter("power", .75f);
        site.Put(new MeshInstance3D { Mesh = mesh, MaterialOverride = m, ExtraCullMargin = 500 });
    }

    /// <summary>Boats with lanterns, mist, and what lives below.</summary>
    void Water(Site site)
    {
        var q = _v.Quality;
        if (q == 0) return;
        var level = site.Info["water"]["level"].F;
        var hull = new Carving();
        Color wood = Carving.Tone(0x9a7350), dark = Carving.Tone(0x6b4c38), cloak = Carving.Tone(0x3a3f63), skin = Carving.Tone(0xd9a98a);
        float[] x = [-7, -5, 0, 5, 8.4f], w = [1.6f, 2.5f, 2.9f, 2, .1f], top = [2.6f, 2.1f, 1.8f, 2.4f, 4];
        for (var i = 0; i < 4; i++)
        {
            foreach (var s in (ReadOnlySpan<float>)[-1, 1])
            {
                hull.Face(wood, new(x[i], s * w[i], top[i]), new(x[i + 1], s * w[i + 1], top[i + 1]), new(x[i + 1], s * w[i + 1] * .5f, -1), new(x[i], s * w[i] * .5f, -1));
                hull.Face(dark, new(x[i], s * w[i], top[i]), new(x[i + 1], s * w[i + 1], top[i + 1]), new(x[i + 1], s * w[i + 1] * .72f, top[i + 1]), new(x[i], s * w[i] * .72f, top[i]));
            }
            hull.Face(dark, new(x[i], -w[i] * .6f, .7f), new(x[i + 1], -w[i + 1] * .6f, .7f), new(x[i + 1], w[i + 1] * .6f, .7f), new(x[i], w[i] * .6f, .7f));
        }
        hull.Face(wood, new(x[0], -w[0], top[0]), new(x[0], w[0], top[0]), new(x[0], w[0] * .5f, -1), new(x[0], -w[0] * .5f, -1));
        foreach (var (px, py, h) in (ReadOnlySpan<(float, float, float)>)[(-4.4f, 0, 4.2f), (-1.4f, .8f, 3.6f), (-1.2f, -.9f, 3.4f), (1.7f, 0, 3.7f)])
        {
            for (var i = 0; i < 5; i++) { float a = i * MathF.Tau / 5, b = a + MathF.Tau / 5; hull.Face(cloak, new(px, py, h + 1.2f), new(px + 1.1f * MathF.Cos(a), py + 1.1f * MathF.Sin(a), .8f), new(px + 1.1f * MathF.Cos(b), py + 1.1f * MathF.Sin(b), .8f)); }
            hull.Box(skin, new(px + .2f, py, h + .9f), new(.8f, .8f, .9f));
        }
        hull.Box(dark, new(5.6f, 0, 5), new(.3f, .3f, 7)).Box(dark, new(5.2f, 0, 8.6f), new(1.2f, .25f, .25f)).Box(Carving.Tone(0xffd37a, 1), new(5, 0, 7.3f), new(1.2f, 1.2f, 1.7f)).Box(dark, new(5, 0, 8.3f), new(1.5f, 1.5f, .3f));
        var m = new ShaderMaterial { Shader = Shaders.File("arenas/candlemere_boat") };
        _fleet.Add(m);
        Flock(site, hull.Mesh(), m, 6, level);

        var mist = new List<(Vector3, Vector4)>();
        for (var i = 0; i < (q == 1 ? 6 : 14); i++)
        {
            float a = i * 2.4f, r = 360 + 620 * (i * .618f % 1);
            mist.Add((new(MathF.Cos(a) * r, MathF.Abs(MathF.Sin(a)) * r + 90, level - 1), new(520, 26 + 22 * (i * .381f % 1), i * .7549f % 1, .34f)));
        }
        site.Specks(Magic("MIST", "9fb8dc", false), mist);

        if (q == 1) return;
        const int S = 90, R = 12;
        var on = new Vector2[(S + 1) * (R + 1)]; var index = new List<int>();
        for (var j = 0; j <= S; j++) for (var i = 0; i <= R; i++) on[j * (R + 1) + i] = new(j / (float)S, i / (float)R);
        for (var j = 0; j < S; j++) for (var i = 0; i < R; i++) { var a = j * (R + 1) + i; index.AddRange([a, a + 1, a + R + 1, a + 1, a + R + 2, a + R + 1]); }
        site.Put(new MeshInstance3D { Mesh = Site.Made(new Vector3[on.Length], on, null, [.. index]), MaterialOverride = new ShaderMaterial { Shader = Shaders.File("arenas/candlemere_serpent") }, CustomAabb = new Aabb(new(-600, 300, -100), new(1000, 600, 200)) });
    }

    static void Flock(Site site, Mesh mesh, ShaderMaterial m, int n, float level)
    {
        var to = new float[n * 16];
        for (var i = 0; i < n; i++) { to[i * 16] = to[i * 16 + 5] = to[i * 16 + 10] = 1; to[i * 16 + 12] = i; to[i * 16 + 13] = level; }
        site.Put(new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, UseColors = false, Mesh = mesh, InstanceCount = n, Buffer = to },
            MaterialOverride = m, CustomAabb = new Aabb(new(-900, -900, -120), new(1800, 1900, 400))
        });
    }

    // ---- Inside ----

    static ShaderMaterial Magic(string kind, string tone, bool light, float power = 1)
    {
        var m = new ShaderMaterial { Shader = Shaders.Get("arenas/candlemere_magic", "unshaded,cull_disabled,shadows_disabled,depth_draw_never" + (light ? ",blend_add" : ""), [kind]) };
        m.SetShaderParameter("tone", Color.FromHtml(tone)); m.SetShaderParameter("power", power);
        return m;
    }

    /// <summary>The hearth's light moves with its fire.</summary>
    void Lights(Site site)
    {
        if (_v.Data.Mini || _v.Quality == 0) return;
        var i = 0;
        foreach (var l in _v.Data.Info["lights"]) if (l["kind"].Str == "lamp") { if (l["power"].F > 300 && l["at"][1].F > 20) _hearth = i; i++; }
        foreach (var n in _v.World.FindChildren("*", "GeometryInstance3D", true, false))
        {
            var mesh = n switch { MeshInstance3D a => a.Mesh, MultiMeshInstance3D b => b.Multimesh.Mesh, _ => null };
            if (mesh is ArrayMesh && mesh.GetSurfaceCount() > 0 && mesh.SurfaceGetMaterial(0) is ShaderMaterial m && m.GetShaderParameter("lamp_light") is { VariantType: Variant.Type.PackedVector3Array } light && light.AsVector3Array().Length > _hearth) _lit.Add((m, light.AsVector3Array()));
        }
        if (_hearth < 0) _lit.Clear();
    }

    /// <summary>Moonlight that comes in at the great window, and the dust in it.</summary>
    void Hall(Site site)
    {
        var q = _v.Quality;
        if (q == 0) return;
        var toward = -new Vector3(-26, 210, 98).Normalized();
        var ray = Magic("SHAFT", "8fb4ff", true, .20f);
        ray.SetShaderParameter("toward", toward);
        site.Specks(ray, [(new(0, 47, 16), new(48, 3.3f, 13, .1f)), (new(-8, 47, 13), new(42, 2.3f, 10, .4f)), (new(8, 47, 13), new(42, 2.3f, 10, .7f))], 3);
        // The tea is hot, and so is what cooks by the shelves.
        var tea = new List<(Vector3, Vector4)>(); var brew = new List<(Vector3, Vector4)>();
        for (var i = 0; i < 5; i++) { tea.Add((new(-15, 24.5f, -.9f), new(i / 5f, .55f, 0, 0))); brew.Add((new(45.6f + MathF.Sin(i * 2.4f), -3 + MathF.Cos(i * 2.4f), 4.4f), new(i / 5f, 1.7f, 0, 0))); }
        site.Specks(Magic("STEAM", "ffe9d2", false), tea, 4);
        site.Specks(Magic("STEAM", "8fe07a", false), brew, 4);
        if (q == 1) return;
        var dust = new List<(Vector3, Vector4)>();
        var rand = new Random(5);
        float R() => rand.NextSingle();
        for (var i = 0; i < (q == 2 ? 70 : 160); i++) dust.Add((new Vector3((R() - .5f) * 22, 46, 4 + R() * 22) + toward * R() * 40, new(R(), R(), R(), 0)));
        site.Specks(Magic("DUST", "bcd2ff", true, .8f), dust, 4);
    }

    // Where they fly: each round was searched so that a whole wing's width stays free on every side.
    static readonly Vector3[] Papers = [new(18, 0.5f, 15.2f), new(15.2f, 10.4f, 12), new(10.4f, 19.9f, 11.2f), new(0.1f, 21.3f, 13), new(-9.1f, 15.9f, 14.8f), new(-19.4f, 15.8f, 17.9f), new(-29.6f, 13.6f, 18.3f), new(-33.3f, 4, 17.1f), new(-27.4f, -5.1f, 15.5f), new(-18.2f, -10.5f, 12.6f), new(-8.6f, -15.6f, 11.1f), new(1.2f, -20, 12.1f), new(11.3f, -19.1f, 15.6f), new(16.5f, -10, 18.3f)];
    static readonly Vector3[] Owls = [new(364, -39, 98), new(320, 113, 75), new(205, 225, 68), new(46, 246, 52), new(-106, 245, 107), new(-271, 256, 108), new(-421, 193, 102), new(-476, 52, 106), new(-401, -86, 102), new(-265, -173, 113), new(-146, -271, 68), new(10, -312, 62), new(165, -271, 71), new(301, -187, 102)];

    /// <summary>Birds folded from paper that somebody taught to fly; over the castle, owls with the post.</summary>
    void Birds(Site site)
    {
        var q = _v.Quality;
        if (q == 0) return;
        var mini = _v.Data.Mini;
        var n = q == 1 ? 3 : 5;
        var c = new Carving();
        foreach (var s in (ReadOnlySpan<float>)[-1, 1])
        {
            Color a = Carving.Tone(mini ? 0x8a7060 : 0xfff4dc), b = Carving.Tone(mini ? 0xb59a80 : 0xf2dcc0);
            c.Face(a, new(.45f, 0, 0), new(.25f, s * 1.0f, 0), new(-.35f, s * .9f, 0), new(-.4f, 0, 0));
            c.Face(b, new(.25f, s * 1.0f, 0), new(-.15f, s * 1.9f, 0), new(-.35f, s * .9f, 0));
            c.Face(b, new(.5f, 0, -.05f), new(0, s * .22f, -.18f), new(-.5f, 0, -.42f));
            c.Face(a, new(-.35f, 0, 0), new(-1.05f, s * (mini ? .3f : .12f), .05f), new(-1.1f, 0, mini ? .02f : .3f));
            if (mini) { c.Face(b, new(.95f, 0, .02f), new(.62f, s * .3f, .2f), new(.35f, s * .22f, -.12f)); c.Face(a, new(.35f, 0, .24f), new(.62f, s * .3f, .2f), new(.9f, 0, .12f)); }
            else c.Face(a, new(.35f, s * .08f, 0), new(.95f, 0, .42f), new(.8f, 0, .3f)).Face(b, new(.95f, 0, .42f), new(1.25f, 0, .26f), new(.85f, s * .05f, .32f));
        }
        // The post.
        if (mini) c.Box(Carving.Tone(0xfff1d0), new(.1f, 0, -.42f), new(.5f, .34f, .06f));
        var m = new ShaderMaterial { Shader = Shaders.File("arenas/candlemere_bird") };
        var sparks = Magic("SPARK", mini ? "9fc4ff" : "ffcf6a", true, 1);
        foreach (var x in (ReadOnlySpan<ShaderMaterial>)[m, sparks])
        {
            x.SetShaderParameter("stops_", mini ? Owls : Papers);
            x.SetShaderParameter("round_", mini ? 120f : 50f);
            x.SetShaderParameter("wing_", mini ? 9f : .95f);
        }
        if (mini) { m.SetShaderParameter("lit_", new Color(.86f, .9f, 1)); m.SetShaderParameter("dim_", new Color(.42f, .46f, .68f)); m.SetShaderParameter("beat", 4f); }
        Flock(site, c.Mesh(), m, n, 0);
        if (mini) return;
        var list = new List<(Vector3, Vector4)>();
        var each = q switch { 1 => 8, 2 => 22, _ => 44 };
        for (var i = 0; i < n * each; i++) list.Add((Vector3.Zero, new(i % n, i / (float)(n * each) * 7 % 1, i * .618f % 1, i * .381f % 1)));
        site.Specks(sparks, list, 5).CustomAabb = new Aabb(new(-60, -60, 0), new(120, 120, 60));
    }
}
