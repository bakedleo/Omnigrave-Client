using Godot;

namespace Omnigrave.Arenas;

/// <summary>Cinder Sanctum: the slab over fire the cards lie on, the lake of lava with its falls, and the mountain that feeds it.</summary>
public sealed class Cinder : Place
{
    const string Rock = "arenas/cinder_rock";
    public override Dictionary<string, string> Surfaces => new() { ["cloth"] = "arenas/cinder_mat", ["rock0-rock"] = Rock, ["rock1-rock"] = Rock, ["rock2-rock"] = Rock, ["rock3-rock"] = Rock, ["rock4-rock"] = Rock };
    public override HashSet<string> Leaves => ["sparks"];

    public override void Build(ArenaView v)
    {
        new Reach().Embers(0x8a2a08).Fire(-6.6f, 5.6f, 0x5a1c06, 2.6f).Fire(6.6f, 5.6f, 0x5a1c06, 2.6f).Sparks(8, -1, 3.6f).Sparks(8, 1, 3.6f).Show(v);

        var site = new Site(v);
        site.Lake(new ShaderMaterial { Shader = Shaders.Get("arenas/cinder_lava", "unshaded,shadows_disabled", v.Quality > 0 ? ["DEEP"] : []) });
        var falls = new ShaderMaterial { Shader = Shaders.File("falls") };
        falls.SetShaderParameter("light", Color.FromHtml("ffc452")); falls.SetShaderParameter("mid", Color.FromHtml("f4681c")); falls.SetShaderParameter("dark", Color.FromHtml("a8301a"));
        falls.SetShaderParameter("pace", .2f); falls.SetShaderParameter("drawn_out", 1.9f); falls.SetShaderParameter("bright", .6f);
        site.Falls(falls);
        if (!v.Data.Mini)
            // Fire shows through the joints of the paving, here and there.
            site.Put(new MeshInstance3D { Mesh = Disc(27, -6.7f), MaterialOverride = new ShaderMaterial { Shader = Shaders.Get("arenas/cinder_fire", "unshaded,shadows_disabled", ["FLOOR"]) } });
        Mountain(v, site);
        Air(v, site);
    }

    static float Mix(int i, float k) => i * k % 1;

    static ArrayMesh Disc(float r, float z)
    {
        const int N = 48;
        var at = new Vector3[N]; var index = new List<int>();
        for (var i = 0; i < N; i++) at[i] = new(MathF.Cos(i * MathF.Tau / N) * r, MathF.Sin(i * MathF.Tau / N) * r, z);
        for (var i = 1; i < N - 1; i++) index.AddRange([0, i + 1, i]);
        return Site.Made(at, null, null, [.. index]);
    }

    static ShaderMaterial Of(string kind, string tone, bool light, float power = 1)
    {
        var m = new ShaderMaterial { Shader = Shaders.Get("arenas/air", "unshaded,cull_disabled,shadows_disabled,depth_draw_never" + (light ? ",blend_add" : ""), [kind]) };
        m.SetShaderParameter("tone", Color.FromHtml(tone)); m.SetShaderParameter("power", power);
        return m;
    }

    static void Mountain(ArenaView v, Site site)
    {
        const float H = 345;
        J info = site.Info["volcano"];
        var at = Site.V(info["at"]);
        var scale = info["scale"].F;
        var place = new Transform3D(new Basis(new Vector3(0, 0, 1), info["turn"].F).Scaled(Vector3.One * scale), info.Has("move") ? Site.V(info["move"]) : Vector3.Zero) * new Transform3D(Basis.Identity, at);

        // Streams, each a ribbon that lies on the slope and narrows on its way down.
        var p = new List<Vector3>(); var on = new List<Vector2>(); var own = new List<Vector2>(); var index = new List<int>();
        static float Radius(float u) => 62 + 520 * MathF.Pow(1 - u, 1.7f);
        ReadOnlySpan<(float Turn, float Wide, float Long, float Seed)> all = [(-MathF.PI / 2, 17, .86f, 1), (-MathF.PI / 2 - .5f, 10, .6f, 2), (-MathF.PI / 2 + .42f, 11, .7f, 3), (-MathF.PI / 2 + .85f, 7, .42f, 4)];
        const int K = 40;
        foreach (var (turn, wide, length, seed) in all)
        {
            var first = p.Count;
            for (var i = 0; i <= K; i++)
            {
                float k = i / (float)K, u = 1 - k * length, t = turn + .13f * MathF.Sin(k * 7 + seed) + .05f * MathF.Sin(k * 17 + seed * 3), r = Radius(u) * 1.075f + 5;
                var half = wide * (1 - .75f * k) * (1 + .3f * MathF.Sin(k * 13 + seed)) / r;
                for (var e = -1; e < 2; e += 2) { p.Add(new(MathF.Cos(t + e * half) * r, MathF.Sin(t + e * half) * r, H * u - 16 * (1 - k))); on.Add(new(e, k)); own.Add(new(seed, 0)); }
            }
            for (var i = 0; i < K; i++) { var q = first + i * 2; index.AddRange([q, q + 1, q + 2, q + 1, q + 3, q + 2]); }
        }
        site.Put(new MeshInstance3D { Mesh = Site.Made([.. p], [.. on], [.. own], [.. index]), Transform = place, MaterialOverride = new ShaderMaterial { Shader = Shaders.Get("arenas/cinder_fire", "unshaded,cull_disabled,shadows_disabled", ["STREAM"]) } });

        // Its mouth glows into the smoke, and throws up fire.
        var mouth = place * new Vector3(0, 0, H - 6);
        var glare = Of("GLARE", "ff6a24", true);
        glare.SetShaderParameter("hazy", 0f);
        site.Specks(glare, [(mouth + new Vector3(0, 0, 26 * scale), new(420 * scale, 1.7f, 0, .75f)), (mouth, new(210 * scale, 2.9f, .4f, .8f))], 2);
        if (v.Quality == 0) return;
        var thrown = new List<(Vector3, Vector4)>();
        for (var i = 0; i < v.Quality switch { 1 => 22, 2 => 46, _ => 80 }; i++)
            thrown.Add((mouth + new Vector3((Mix(i, .618f) - .5f) * 40, (Mix(i, .381f) - .5f) * 40, 0) * scale, new(Mix(i, .7549f), Mix(i, .5698f), 150 * scale, (7 + 9 * Mix(i, .3247f)) * scale)));
        var spew = Of("SPEW", "ff4a10", true);
        spew.SetShaderParameter("hazy", 0f);
        site.Specks(spew, thrown, 3);
    }

    static void Air(ArenaView v, Site site)
    {
        int q = v.Quality;
        var mini = v.Data.Mini;
        // Embers over the lava, all round the table.
        var embers = new List<(Vector3, Vector4)>();
        for (var i = 0; i < q switch { 0 => 26, 1 => 60, 2 => 130, _ => 240 }; i++)
        {
            float a = i * 2.39996f, d = mini ? 0 : 33 + 17 * Mix(i, .618f), x = MathF.Cos(a) * d, y = MathF.Sin(a) * d;
            if (mini)
            {
                // Outside the table's edge, by as much as the lava lies.
                float s = 26 + 34 * Mix(i, .618f), k = Mix(i, .7549f) * 4;
                (x, y) = k < 1 ? (-150 - s, (k - .5f) * 260) : k < 2 ? (150 + s, (k - 1.5f) * 260) : k < 3 ? ((k - 2.5f) * 330, 100 + s) : ((k - 3.5f) * 330, -100 - s);
            }
            embers.Add((new(x, y, -10.5f), new(Mix(i, .381f), Mix(i, .5698f), (mini ? 46 : 26) * (.6f + .8f * Mix(i, .3247f)), (mini ? 2.6f : 1.25f) * (.6f + .8f * Mix(i, .8191f)))));
        }
        site.Specks(Of("EMBER", "ff7a2c", true, 1.25f), embers, 4);

        // Where the lava comes down, the air glows.
        var glow = new List<(Vector3, Vector4)>();
        var n = 0;
        foreach (var f in site.Info["falls"])
        {
            float w = f["wide"].F, h = f["high"].F, turn = f["turn"].F;
            var foot = Site.V(f["at"]) + new Vector3(MathF.Sin(turn), -MathF.Cos(turn), 0) * h * .12f;
            glow.Add((foot + new Vector3(0, 0, h * .1f), new(w * 4.4f, 2.1f, Mix(++n, .618f), .34f)));
            glow.Add((foot + new Vector3(0, 0, h * .55f), new(h * 1.7f, 1.3f, Mix(n, .381f), .2f)));
        }
        if (!mini) glow.Add((new(0, 66, 5), new(74, 5.3f, .3f, .26f)));
        site.Specks(Of("GLARE", "ff6a24", true), glow, 3);
        if (q == 0) return;

        // The low sun comes in through the fallen roof.
        if (!mini)
        {
            var beams = new List<(Vector3, Vector4)>();
            (float X, float Y, float W)[] place = [(-12, 30, 9), (13, 40, 12), (30, 24, 8), (-34, 44, 12), (4, 56, 15)];
            for (var i = 0; i < (q == 1 ? 3 : place.Length); i++) beams.Add((new(place[i].X, place[i].Y, -8), new(120, place[i].W, Mix(i, .618f), .1f + .05f * Mix(i, .381f))));
            var sun = Of("BEAM", "ffb98a", true);
            sun.SetShaderParameter("toward", new Vector3(-150, 62, 205).Normalized());
            site.Specks(sun, beams, 3);
        }
        if (q < 2) return;
        // Hot air over the lava bends what stands behind it.
        var hot = new List<(Vector3, Vector4)>();
        if (mini) { hot.Add((new(-196, 30, -10), new(170, 46, 0, 0))); hot.Add((new(196, 30, -10), new(170, 46, 0, 0))); hot.Add((new(0, 128, -10), new(330, 34, 0, 0))); }
        else for (var i = 0; i < 9; i++) { var a = -.35f + i * .48f; hot.Add((new(MathF.Cos(a) * 43, MathF.Sin(a) * 43, -11), new(30, 17, 0, 0))); }
        site.Specks(Of("SHIMMER", "ffffff", false), hot, -1);
    }
}
