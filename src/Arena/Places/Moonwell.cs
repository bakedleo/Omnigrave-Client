using Godot;

namespace Omnigrave.Arenas;

/// <summary>Moonwell Shrine: the pond the cards lie on, the lake with its falls, and what lives in the wood at night.</summary>
public sealed class Moonwell : Place
{
    public override Dictionary<string, string> Surfaces => new() { ["cloth"] = "arenas/moonwell_mat", ["fern-frond"] = "arenas/moonwell_fern", ["rock0-rock"] = Rock, ["rock1-rock"] = Rock, ["rock2-rock"] = Rock, ["rock3-rock"] = Rock, ["rock4-rock"] = Rock };
    const string Rock = "arenas/moonwell_rock";
    public override HashSet<string> Leaves => ["fireflies"];
    // They took five sixths of every picture; the trunks and the crowns close by still throw theirs, and it looks the same.
    public override bool CrownsCast => false;
    public override bool WholeShade => true;

    public override void Build(ArenaView v)
    {
        new Reach().Leaves(-6.4f, 5.2f, 0x35607a, 6).Leaves(7.6f, 2.6f, 0x274e66, 4)
            .Motes(9, Reach.Down(), .05f, 0xf3b4c6, 0xfbd9e2, 2.1f, Reach.Shape.Leaf, true).Motes(5, Reach.Up(1.6f), .07f, 0x9fd86a, 0xeaffb0, .9f).Show(v);

        var site = new Site(v);
        var lake = new ShaderMaterial { Shader = Shaders.Get("arenas/moonwell_lake", "unshaded,shadows_disabled", v.Quality > 1 ? ["MIRROR"] : []) };
        site.Heaven(lake);
        if (v.Data.Mini) { lake.SetShaderParameter("deep", Color.FromHtml("0d4560")); lake.SetShaderParameter("shoal", Color.FromHtml("3a97a0")); }
        // The lanterns afloat are the halos of the data that move.
        var lamps = new Vector3[8];
        var n = 0;
        foreach (var p in v.Data.Info["parts"])
            if (n < 8 && p["kind"].Str == "sprite" && p["track"] is { None: false } t)
            {
                var at = v.Data.Read<float>(t["at"].Int, 3);
                lamps[n++] = new Vector3(at[0], at[1], at[2] - site.Info["lift"].F) / site.Scale;
            }
        lake.SetShaderParameter("lamps", lamps);
        site.Lake(lake);
        site.Falls(new ShaderMaterial { Shader = Shaders.File("falls") });
        Night(v, site);
    }

    static float Mix(int i, float k) => i * k % 1;

    static void Night(ArenaView v, Site site)
    {
        int q = v.Quality;
        var mini = v.Data.Mini;
        ShaderMaterial Of(string kind, string tone, bool light, float power = 1)
        {
            var m = new ShaderMaterial { Shader = Shaders.Get("arenas/air", "unshaded,cull_disabled,shadows_disabled,depth_draw_never" + (light ? ",blend_add" : ""), [kind]) };
            m.SetShaderParameter("tone", Color.FromHtml(tone)); m.SetShaderParameter("power", power);
            return m;
        }
        // Fireflies: at home where the wood is dark, over the ground and the shore.
        var flies = new List<(Vector3, Vector4)>();
        foreach (var p in v.Data.Info["parts"])
            if (p["name"].Str == "fireflies")
            {
                var i = 0;
                var each = q switch { 0 => 1, 1 => 1, 2 => 2, _ => 4 };
                foreach (var at in p["at"])
                {
                    if (q == 0 && i++ % 4 > 0) continue;
                    for (var k = 0; k < each; k++, i++)
                        flies.Add((new(at[0].F + 13 * MathF.Sin(k * 2.4f + i), at[1].F + 13 * MathF.Cos(k * 2.4f + i), at[2].F + k * 1.5f), new(Mix(i, .618f), Mix(i, .381f), mini ? 4.6f : 2.6f, 0)));
                }
            }
        site.Specks(Of("FIREFLY", "c8f05a", true, .9f), flies, 4);

        // The moon's own air, and now and then a star that falls.
        Vector3 moon = default;
        foreach (var m in v.Data.Info["materials"]) if (m["shader"].Str == "sky") moon = Site.V(m["sun"]).Normalized();
        var halo = Of("HALO", "a9ccf2", true, .5f);
        halo.SetShaderParameter("hazy", 0f);
        site.Specks(halo, [(moon * 2280, new(1150, 0, 0, 0))], -6);
        if (q == 0) return;
        var star = Of("STAR", "dcecff", true, 1.1f);
        star.SetShaderParameter("hazy", 0f);
        site.Specks(star, [(new Vector3(moon.X, moon.Y, 0) * 2250, new(.62f, 0, 0, 0))], -5);

        // Paper lanterns that someone lets go behind the gate.
        var sky = new List<(Vector3, Vector4)>();
        float gate = mini ? 262 : 318;
        for (var i = 0; i < (q == 1 ? 6 : 12); i++) sky.Add((new((Mix(i, .618f) - .5f) * (mini ? 66 : 110), gate + (Mix(i, .381f) - .5f) * 110, 4), new(Mix(i, .7549f), Mix(i, .5698f), 15 + 5 * Mix(i, .3f), 0)));
        site.Specks(Of("LANTERN", "ff9a3c", false), sky, 3);

        // Moonlight between the crowns: the way it comes is the way of the light that throws the shadows.
        var beams = new List<(Vector3, Vector4)>();
        (float X, float Y, float W)[] place = mini
            ? [(-20, 205, 26), (34, 236, 34), (-150, 190, 24), (150, 170, 22), (-60, 300, 40), (70, 320, 36)]
            : [(-14, 58, 13), (19, 92, 17), (-27, 118, 15), (8, 150, 20), (-60, 62, 14), (58, 40, 14), (30, 230, 34), (-44, 262, 40)];
        for (var i = 0; i < (q == 1 ? 4 : place.Length); i++) beams.Add((new(place[i].X, place[i].Y, -9), new(mini ? 88 : 118, place[i].W, Mix(i, .618f), .2f + .08f * Mix(i, .381f))));
        var ray = Of("BEAM", "a8d2ff", true);
        ray.SetShaderParameter("toward", new Vector3(60, 130, 235).Normalized());
        site.Specks(ray, beams, 3);

        // Mist over the lake and in the clearing.
        var mist = new List<(Vector3, Vector4)>();
        J lake = site.Info["water"];
        float lx = lake["mid"][0].F, ly = lake["mid"][1].F, lr = lake["size"].F / 1.514f, z = lake["level"].F;
        for (var i = 0; i < (q == 1 ? 5 : 11); i++) { var a = i * 2.4f; var r = lr * (.25f + .6f * Mix(i, .618f)); mist.Add((new(lx + MathF.Cos(a) * r, ly + MathF.Sin(a) * r, z - .5f), new(lr * (.9f + .5f * Mix(i, .381f)), lr * .14f, Mix(i, .7549f), .34f))); }
        for (var i = 0; i < (q == 1 ? 3 : 7); i++) mist.Add((new((Mix(i, .618f) - .5f) * 200, gate - 60 + 24 * i, -8), new(150, 17, Mix(i, .381f), .3f)));
        site.Specks(Of("MIST", "9cc6dc", false), mist, 3);
    }
}
