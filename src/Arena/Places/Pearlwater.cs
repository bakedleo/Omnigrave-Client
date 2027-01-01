using Godot;

namespace Omnigrave.Arenas;

/// <summary>Pearlwater: a hollow in a coral reef. The sea all round, its light on everything, shafts of sun, and all that swims.</summary>
public sealed class Pearlwater : Place
{
    const string Sunk = "arenas/pearlwater_sunk", Sand = "arenas/pearlwater_sand", Maze = "arenas/pearlwater_maze";
    static readonly Dictionary<string, string> Wet = new()
    {
        ["cloth"] = "arenas/pearlwater_mat", ["land"] = Sand, ["head-maze"] = Maze,
        ["rock0-rock"] = Sunk, ["rock1-rock"] = Sunk, ["rock2-rock"] = Sunk, ["rock3-rock"] = Sunk, ["rock4-rock"] = Sunk, ["tooth-rock"] = Sunk, ["box-rock"] = Sunk,
        ["plate-paint"] = Sunk, ["drum-paint"] = Sunk, ["box-paint"] = Sunk, ["ball-paint"] = Sunk, ["scallop-paint"] = Sunk, ["head-paint"] = Sunk, ["tube-paint"] = Sunk
    };
    ShaderMaterial? _cloth;
    bool _upright;
    public override Dictionary<string, string> Surfaces => Wet;
    public override HashSet<string> Leaves => ["whale", "manta", "jelly", "bubbles"];

    sealed record School(int N, float Size, uint Body, uint Trim, int Mark, Vector3 At, Vector2 Round, float Pace, float Phase = 0, float Spread = 1.1f, float Loose = 1, float Own = .618f, int Level = 0, bool Small = false);
    sealed record Giant(Node3D Node, Func<float, Vector3> Way);

    readonly List<Giant> _giants = [];
    static readonly Vector3 Sun = new(-.28f, .34f, .9f);
    static readonly Vector2 Hole = new(250, -14);

    // The full reef.
    static readonly School[] Reef =
    [
        new(26, 2.1f, 0xff9a3c, 0xfff2dc, 1, new(0, 9, 10), new(27, 30), .09f, 0, 2.2f, .65f, .7858f),
        new(30, 1.7f, 0x4a86f0, 0xffd84a, 2, new(-5, 7.5f, 17.7f), new(22.6f, 26.6f), -.07f, 2, 2.6f, .52f, .365f),
        new(34, 1.5f, 0xffd65a, 0xff9a4a, 0, new(5.5f, 49.5f, 16), new(20, 10.5f), .12f, 1, 3.4f, .48f, .3942f),
        new(40, 2.4f, 0x9fd0dc, 0x5f9ab4, 0, new(-10, 150, 8), new(76.5f, 33.5f), .05f, 4, 2.1f, .71f, .3859f, Small: true),
        new(14, 1.9f, 0xf07ab0, 0xb060e0, 2, new(-2.5f, 43, 1.5f), new(8.2f, 9.4f), .2f, 0, 5, .56f, .3556f),
        // A cloud of silver ones in the open water behind the arch, that turns and glitters.
        new(240, 1.9f, 0xb8dce4, 0x4a86a0, 3, new(-20, 118, 13), new(17, 11), .26f, 0, 6.28f, 1.25f, .1254f, 2, true),
    ];
    static readonly Vector3[] ReefPosts = [new(29, 36, 5.4f), new(36, 51, 5.4f), new(-33, -26, 5.4f), new(31, -36, 5.4f), new(-34, 20, 6.5f), new(37, -8, 7.5f), new(-30, -40, 6.5f), new(-24, 38, 11)];
    static readonly (Vector3 Foot, float Wide, float Tall)[] ReefShafts = [(new(-22, 30, -6), 5, 80), (new(12, 44, -6), 7, 84), (new(30, 20, -6), 4, 76), (new(-34, -4, -5), 5, 78), (new(2, 96, -30), 9, 120), (new(-40, 110, -50), 12, 140), (new(44, 120, -50), 11, 140), (new(8, -34, -5), 6, 80)];
    static readonly (Vector3 At, float Size, uint Dye)[] ReefJellies = [(new(-24, 50.3f, 29), 2.8f, 0xf5a8d0), (new(-12, 48, 30), 2, 0xc8b0f8), (new(22.4f, 53.3f, 32), 2.4f, 0xa8dcf8), (new(25.7f, 7.6f, 29), 2, 0xf5b8d8), (new(-24, -6, 31), 2.2f, 0xb8d0ff), (new(4, 118, 34), 3.6f, 0xf5a8d0), (new(-34, 131.4f, 35.5f), 3.4f, 0xb8d0ff), (new(38, 126, 22), 3, 0xf8c8c0)];
    static readonly Vector2[] ReefSprings = [new(-22.5f, 27), new(30.3f, 26), new(-26.5f, -25.5f), new(20, -30), new(-16, 49.7f)];

    // The miniature, in its own measures.
    static readonly School[] Atoll =
    [
        new(30, 3.8f, 0xff9a3c, 0xfff2dc, 1, new(-184.5f, -18, 32), new(15, 71.5f), .1f, 0, 4.6f, 1.18f, .3361f),
        new(26, 3.1f, 0x4a86f0, 0xffd84a, 2, new(194.5f, 66.5f, 24.5f), new(16, 45), -.12f, 2, 4.4f, 1.05f, .1875f),
        new(40, 3.2f, 0xffd65a, 0xff9a4a, 0, new(-8, 138, 38.5f), new(105, 14.5f), .09f, 1, 3.4f, 1.23f, .3968f),
        new(24, 3.6f, 0xf07ab0, 0xb060e0, 2, new(247.5f, -20, 1.5f), new(39, 41), .16f, 0, 6, .82f, .0137f),
        new(30, 3.4f, 0x9fd0dc, 0x5f9ab4, 0, new(-3, -152.5f, 20), new(144, 13.5f), -.07f, 4, 2.8f, .83f, .6017f, Small: true),
        new(150, 2.8f, 0xb8dce4, 0x4a86a0, 3, new(-110, 230, 64), new(34, 22), .24f, 0, 6.28f, 2.2f, .5049f, 2, true),
    ];
    static readonly Vector3[] AtollPosts = [new(-226, -34, 20), new(-236, -6, 17), new(-214, -74, 15), new(192, 62, 7), new(196, 88, 7), new(186, 112, 6)];
    static readonly (Vector3 Foot, float Wide, float Tall)[] AtollShafts = [(new(-204, 16, -6), 17, 150), (new(206, 100, -6), 15, 150), (new(250, -14, -50), 24, 190), (new(-70, 196, -6), 18, 160), (new(84, 204, -6), 16, 160)];
    static readonly (Vector3 At, float Size, uint Dye)[] AtollJellies = [(new(242, -4, 2), 4.6f, 0xf5a8d0), (new(266, -28, -10), 4, 0xc8b0f8), (new(230, -36, 14), 3.6f, 0xa8dcf8), (new(-222, -50, 66), 4, 0xf5b8d8), (new(-114, 159.3f, 41), 3.8f, 0xb8d0ff), (new(135.5f, 169, 38.7f), 4.2f, 0xf8c8c0)];
    static readonly Vector2[] AtollSprings = [new(-180, 30), new(-196, -41), new(186, 40), new(-70, 140), new(60, 136), new(190, -80)];

    public override void Build(ArenaView v)
    {
        _giants.Clear();
        var mini = v.Data.Mini;
        var q = v.Quality;
        float k = mini ? .06f : 1, lift = mini ? -.64f : 0;
        var home = v.Put(new Node3D { Name = "Sea", Scale = Vector3.One * k, Position = new(0, 0, lift) });
        Tide.Dress(home.GetParent(), m =>
        {
            if (m.Shader.Code.Contains("pearlwater_mat")) _cloth = m;
            m.SetShaderParameter("own_scale", k); m.SetShaderParameter("own_lift", lift); m.SetShaderParameter("net_power", mini ? .34f : .42f); m.SetShaderParameter("sea_level_of_care", (float)q);
        });

        var fog = v.Data.Info["fog"];
        ShaderMaterial Sea(string name, float near = 40, float far = 330, int order = 0)
        {
            var m = Tide.Material("pearlwater_" + name, order);
            m.SetShaderParameter("sea_haze", new Vector3(fog["color"][0].F, fog["color"][1].F, fog["color"][2].F));
            m.SetShaderParameter("sea_way", mini ? new Vector2(30, 62) : new Vector2(near, far));
            m.SetShaderParameter("fine", q > 1 ? 1f : 0f);
            return m;
        }

        home.AddChild(Tide.One(new SphereMesh { Radius = 1, Height = 2, RadialSegments = 32, Rings = 16 }, Sea("water", order: -20), 5000));
        home.AddChild(Shafts(mini ? AtollShafts : ReefShafts, mini, q, Sea("shafts", order: 6)));
        home.AddChild(Fish(mini ? Atoll : Reef, mini ? AtollPosts : ReefPosts, q, Sea("fish")));

        ShaderMaterial Skin(int kind, uint top, uint belly, float phase, float far)
        {
            var m = Sea("giant", 40, far);
            m.SetShaderParameter("kind", kind); m.SetShaderParameter("top", Tide.C(top)); m.SetShaderParameter("belly", Tide.C(belly)); m.SetShaderParameter("phase", phase);
            return m;
        }
        void Swim(Mesh mesh, ShaderMaterial skin, float size, Func<float, Vector3> way)
        {
            var o = Tide.One(mesh, skin, 1.2f);
            o.Scale = Vector3.One * size;
            home.AddChild(o);
            _giants.Add(new(o, way));
        }
        var whale = Tide.Mesh(Tide.Shape(v, "whale"));
        Vector3 Whale(float t) { var a = t * (mini ? .03f : .02f) + 1.1f; return mini ? new(MathF.Cos(a) * 300, 250 + MathF.Sin(a) * 60, 92 + 8 * MathF.Sin(t * .09f)) : new(46 + MathF.Cos(a) * 182, 271.5f + MathF.Sin(a) * 110, 84.4f + 10 * MathF.Sin(t * .1f)); }
        Swim(whale, Skin(0, 0x3f6f92, 0xc6dcdc, 0, 640), mini ? 70 : 150, Whale);
        // Her calf keeps to her side, a little above.
        if (q > 0) Swim(whale, Skin(0, 0x5686a4, 0xd6e6e4, 2.2f, 640), mini ? 27 : 58, t => Whale(t - (mini ? 1.6f : 5)) + (mini ? new Vector3(0, -32, 21) : new Vector3(0, -52, 30 + 5 * MathF.Sin(t * .23f))));
        if (q > 0)
        {
            var manta = Tide.Mesh(Tide.Shape(v, "manta"));
            for (var i = 0; i < Math.Min(2, q); i++)
            {
                var n = i;
                Swim(manta, Skin(1, 0x4a7690, 0xdce8e0, n * 2, 420), mini ? 26 - 5 * n : 24 - 5 * n, t =>
                {
                    var a = -t * .05f + n * 2.4f + 2;
                    return mini ? new(Hole.X + MathF.Cos(a) * (36 + 16 * n), Hole.Y + MathF.Sin(a) * (40 + 10 * n), 34 + 9 * n + 4 * MathF.Sin(t * .17f + n)) : new(MathF.Cos(a) * (64 - 9 * n), 128 + MathF.Sin(a) * 26, 20 + 9 * n + 4 * MathF.Sin(t * .17f + n));
                });
            }
            var turtle = Turtle(q > 1 ? 1 : .6f);
            Swim(turtle, Skin(2, 0x5a7a3e, 0xe0d6a4, 0, 330), mini ? 15 : 7.5f, t =>
            {
                var a = t * .052f + (mini ? 2.2f : 1.2f);
                return mini ? new(-12 + MathF.Cos(a) * 108, 180 + MathF.Sin(a) * 30, 53 + 6 * MathF.Sin(t * .2f)) : new(-1.7f + MathF.Cos(a) * 21.5f, 35.5f + MathF.Sin(a) * 15.2f, 20 + 3.5f * MathF.Sin(t * .2f) + .5f * MathF.Sin(t * 1.3f));
            });
        }

        var jellies = (mini ? AtollJellies : ReefJellies).Select((j, i) => (j.At, j.Size, Tide.L(j.Dye), new Color(i * 2.1f + .4f, 1 / j.Size, 0, 0))).ToList();
        for (var i = 0; i < 2; i++)
        {
            var m = Sea("jelly", order: 3 - i);
            m.SetShaderParameter("arms", (float)i);
            home.AddChild(Tide.Swarm(Tide.Mesh(Tide.Shape(v, "jelly", i)), m, jellies));
        }

        var strings = new List<(Vector3, float, Color, Color)>();
        foreach (var s in mini ? AtollSprings : ReefSprings)
            for (var i = 0; i < (q == 0 ? 3 : 9); i++)
                strings.Add((new(s.X + i % 3 * .5f, s.Y + i % 2 * .6f, mini ? -4 : -5), (.16f + .09f * (i * 3 % 5)) * (mini ? 2 : 1), new Color(44 + i, 1, 11 + i % 3, i * .137f + s.X * .013f + 9), new Color((i * .37f + s.Y * .01f + 9) % 1, 0, 0)));
        ShaderMaterial Air(float specks) { var m = Sea("bubbles", order: 5); m.SetShaderParameter("specks", specks); m.SetShaderParameter("unit", mini ? .3f : 1f); return m; }
        home.AddChild(Tide.Swarm(new QuadMesh(), Air(0), strings));
        if (q > 0)
        {
            var r = new Random(4);
            float N() => (float)r.NextDouble();
            home.AddChild(Tide.Swarm(new QuadMesh(), Air(1), [.. Enumerable.Range(0, q switch { 1 => 90, 2 => 220, _ => 420 }).Select(_ => (Vector3.Zero, 1f, Colors.White, new Color(N(), N(), N(), N())))]));
        }
        var glow = Tide.One(new QuadMesh(), new ShaderMaterial { Shader = Shaders.File("arenas/pearlwater_glow"), RenderPriority = 4 }, 1);
        (glow.Position, glow.Scale) = (mini ? new(-195.4f, 60.6f, -.8f) : new(-23.3f, 36.8f, -.7f), Vector3.One * 15);
        home.AddChild(glow);

        new Reach().Light($"c += {Reach.C(0x256a72)} * ripples(p) * (VIEWPORT_SIZE.x < VIEWPORT_SIZE.y * .62 ? .22 : 1.);").Motes(12, Reach.Up(3), .09f, 0x3f8f9a, 0x9fe0e4, 1.5f, Reach.Shape.Ring).Show(v);
        Tide.Soften(home.GetParent(), q);
        Tick(v.Time);
        _built = true;
    }
    // While it is built, aside from the main thread, the screen can't be asked for its size.
    bool _built;

    public override void Tick(double time)
    {
        var t = (float)time;
        if (_built && App.It is not null && _upright != App.Upright) _cloth?.SetShaderParameter("quiet", (_upright = App.Upright) ? 1f : 0f);
        foreach (var g in _giants)
        {
            Vector3 at = g.Way(t), f = (g.Way(t + .4f) - at).Normalized(), later = g.Way(t + 3) - at, e = new Vector3(-f.Y, f.X, 0).Normalized();
            // They lean into their turns.
            e = e.Rotated(f, Math.Clamp(-later.Normalized().Dot(e) * 1.4f, -.45f, .45f));
            var size = g.Node.Scale.X;
            g.Node.Transform = new Transform3D(new Basis(f * size, e * size, f.Cross(e) * size), at);
        }
    }

    static MeshInstance3D Shafts((Vector3 Foot, float Wide, float Tall)[] list, bool mini, int q, ShaderMaterial m)
    {
        var at = new List<Vector3>(); var on = new List<Vector2>(); var own = new List<Vector2>(); var index = new List<int>();
        var lean = mini ? new Vector3(-.3f, .3f, 1) : new Vector3(Sun.X / Sun.Z, Sun.Y / Sun.Z, 1);
        var i = 0;
        foreach (var (foot, wide, tall) in list)
        {
            if (q == 0 && i > 3) break;
            var b = at.Count;
            foreach (var (x, u) in new[] { (-1f, 0f), (1, 0), (1, 1), (-1, 1) }) { at.Add(foot + lean * tall * u); on.Add(new(x, u)); own.Add(new(i, wide * 1.25f)); }
            index.AddRange([b, b + 1, b + 2, b, b + 2, b + 3]);
            i++;
        }
        m.SetShaderParameter("lean", lean); m.SetShaderParameter("ends", mini ? 1f : 0f);
        return Tide.One(Tide.Mesh([.. at], null, [.. index], [.. on], [.. own]), m, 400);
    }

    static Node3D Fish(School[] schools, Vector3[] posts, int q, ShaderMaterial m)
    {
        var both = new Node3D { Name = "Fish" };
        List<(Vector3, float, Color, Color)> near = [], far = [];
        for (var s = 0; s < schools.Length; s++)
        {
            var k = schools[s];
            if (k.Level > q) continue;
            // The fish follow one another at even steps, and their own numbers form a lattice: so no two swim in the same water. More fish make a longer school,
            // or a denser one where it already goes all the way round.
            var n = q == 0 ? k.N / 2 : q == 3 ? k.N * 5 / 4 : k.N;
            var step = k.Spread / (k.Spread > 5 ? Math.Max(n, k.N) : k.N) * (q == 0 ? 2 : 1);
            for (var i = 0; i < n; i++)
            {
                var j = q == 0 ? i * 2 : i;
                (k.Small || q < 2 ? far : near).Add((Vector3.Zero, 1, Colors.White, new Color(s, k.Phase + i * step, k.Size * (.75f + .5f * (j * .7548777f % 1)), (j * k.Own + .13f) % 1)));
            }
        }
        T[] Eight<T>(Func<School, T> f) => [.. Enumerable.Range(0, 8).Select(i => f(schools[Math.Min(i, schools.Length - 1)]))];
        m.SetShaderParameter("school_at", Eight(k => new Vector4(k.At.X, k.At.Y, k.At.Z, k.Pace)));
        m.SetShaderParameter("school_way", Eight(k => new Vector4(k.Round.X, k.Round.Y, k.Loose, 0)));
        m.SetShaderParameter("school_body", Eight(k => Tide.C(k.Body)));
        m.SetShaderParameter("school_trim", Eight(k => { var c = Tide.C(k.Trim); return new Vector4(c.X, c.Y, c.Z, k.Mark); }));
        m.SetShaderParameter("posts", Enumerable.Range(0, 12).Select(i => i < posts.Length ? posts[i] : Vector3.Zero).ToArray());
        m.SetShaderParameter("post_count", posts.Length);
        if (near.Count > 0) both.AddChild(Tide.Swarm(FishShape(16, 12), m, near));
        if (far.Count > 0) both.AddChild(Tide.Swarm(FishShape(7, 6), m, far));
        return both;
    }

    /// <summary>A fish one unit long: a blunt body of rings, and fins as thin plates.</summary>
    static ArrayMesh FishShape(int rings, int sides)
    {
        var at = new List<Vector3>(); var on = new List<Vector2>(); var fin = new List<Vector2>(); var index = new List<int>();
        int Put(float x, float y, float z, float f) { at.Add(new(x, y, z)); on.Add(new(.5f - x, z / .32f)); fin.Add(new(f, 0)); return at.Count - 1; }
        for (var i = 0; i <= rings; i++)
        {
            float u = i / (float)rings, x = .5f - .8f * u, tall = .3f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Min(1, .06f + u * .9f)), .68f) * (1 - .25f * u) + .02f, wide = .125f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Min(1, .05f + u * .92f)), .7f) + .008f;
            for (var j = 0; j < sides; j++)
            {
                float a = j * MathF.Tau / sides, s = MathF.Sin(a);
                Put(x, MathF.Cos(a) * wide, s * tall * (s > 0 ? 1.05f : .95f) - .02f * u, 0);
                if (i == 0) continue;
                int c = (i - 1) * sides + j, d = (i - 1) * sides + (j + 1) % sides;
                index.AddRange([c, c + sides, d, d, c + sides, d + sides]);
            }
        }
        void Plate((float X, float Z)[] root, (float X, float Z)[] tip, float side = 0)
        {
            for (var i = 0; i < root.Length; i++)
            {
                var a = Put(root[i].X, side * .115f, root[i].Z, .05f);
                Put(tip[i].X, side * .205f, tip[i].Z, 1);
                if (i > 0) index.AddRange([a - 2, a - 1, a, a, a - 1, a + 1]);
            }
        }
        Plate([(.2f, .24f), (.08f, .27f), (-.04f, .25f), (-.15f, .18f), (-.22f, .1f)], [(.12f, .36f), (-.02f, .45f), (-.14f, .42f), (-.23f, .38f), (-.3f, .24f)]);
        Plate([(.02f, -.27f), (-.08f, -.24f), (-.2f, -.13f)], [(-.06f, -.41f), (-.18f, -.38f), (-.28f, -.22f)]);
        Plate([(-.27f, .05f), (-.28f, .02f), (-.285f, 0), (-.28f, -.03f), (-.27f, -.06f)], [(-.5f, .33f), (-.46f, .16f), (-.4f, 0), (-.46f, -.17f), (-.5f, -.33f)]);
        foreach (var s in new[] { -1f, 1f }) Plate([(.16f, -.02f), (.15f, -.07f), (.13f, -.11f)], [(-.02f, .02f), (-.07f, -.07f), (-.02f, -.16f)], s);
        return Tide.Mesh([.. at], Tide.Ways([.. at], [.. index]), [.. index], [.. on], [.. fin]);
    }

    /// <summary>A sea turtle one unit long: a domed shell (UV.x 0) with head, tail and four flippers (UV.x 1).</summary>
    static ArrayMesh Turtle(float fine)
    {
        var at = new List<Vector3>(); var on = new List<Vector2>(); var index = new List<int>();
        void Ball(Func<float, float, float, Vector3> f, int rings, int sides, float kind)
        {
            rings = Math.Max(4, (int)(rings * fine)); sides = Math.Max(6, (int)(sides * fine));
            var b = at.Count;
            for (var i = 0; i <= rings; i++) for (var j = 0; j <= sides; j++)
            {
                float a = i * MathF.PI / rings, o = j * MathF.Tau / sides;
                at.Add(f(MathF.Cos(a), MathF.Sin(a) * MathF.Cos(o), MathF.Sin(a) * MathF.Sin(o))); on.Add(new(kind, 0));
                if (i == rings || j == sides) continue;
                var c = b + i * (sides + 1) + j;
                index.AddRange([c, c + 1, c + sides + 1, c + 1, c + sides + 2, c + sides + 1]);
            }
        }
        // The shell narrows towards the tail; its belly is flat.
        Ball((x, y, z) => new(x * .35f - .02f, y * (.27f + .05f * x), z > 0 ? z * .15f : z * .06f - .012f), 18, 24, 0);
        Ball((x, y, z) => new(.41f + x * .13f, y * (.062f + .012f * x), .01f + z * .052f + .012f * x), 10, 12, 1);
        Ball((x, y, z) => new(-.37f + x * .07f, y * .025f, -.02f + z * .02f), 5, 6, 1);
        foreach (var s in new[] { -1f, 1f })
        {
            Ball((x, y, z) => { var u = .5f + x * .5f; return new(.2f - .1f * u - .3f * u * u + y * (.075f - .035f * u) * (1 + .4f * MathF.Sin(u * 3)), s * (.2f + .46f * u), -.02f + z * .022f * (1.2f - u)); }, 12, 10, 1);
            Ball((x, y, z) => { var u = .5f + x * .5f; return new(-.24f - .15f * u + y * .05f, s * (.13f + .17f * u), -.025f + z * .016f); }, 8, 8, 1);
        }
        return Tide.Mesh([.. at], Tide.Ways([.. at], [.. index]), [.. index], [.. on]);
    }
}
