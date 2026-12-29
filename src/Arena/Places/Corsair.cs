using Godot;

namespace Omnigrave.Arenas;

/// <summary>Corsair's Wake: the deck of a ship under way on a rough, bright sea. The canvas, the sea, the kraken's arms, gulls and dolphins; as a miniature she lies in a bay.</summary>
public sealed class Corsair : Place
{
    public override Dictionary<string, string> Surfaces { get; } = new() { ["cloth"] = "arenas/corsair_mat", ["deck"] = "arenas/corsair_deck" };
    public override HashSet<string> Leaves => ["sails", "sky", "crags", "spray", "kraken", "suckers", "gull", "wash", "flag"];

    const float Sea = -32, Bow = -262, Every = 4.2f;
    const int Points = 28;

    // Where an arm comes up, how long it is, which way it bends, and its phase.
    readonly record struct Arm(float X, float Y, float Long, float Way, float Phase);
    static readonly Arm[] Beside = [new(-92, 52, 112, .35f, 0), new(-138, 120, 150, -.2f, 2.1f), new(104, 86, 124, 2.75f, 4.2f), new(-100, -96, 108, .2f, 1.2f), new(98, -70, 116, 3.05f, 5.4f)];
    static readonly Arm[] InTheBay = [new(1196, -420, 150, 2.5f, 0), new(1300, -300, 190, 3.3f, 2.1f), new(1110, -330, 120, 1.6f, 4.2f), new(-60, 760, 170, 4.4f, 1.2f)];
    // Place, phase and length.
    static readonly Color[] Pod = [new(236, 176, 0, 27), new(262, 214, .9f, 24), new(222, 240, 1.7f, 22), new(-226, 168, 2.6f, 26), new(-250, 206, 3.3f, 23)];
    static readonly Color[] BayPod = [new(400, 410, 0, 58), new(240, 410, .7f, 50), new(300, 410, 1.5f, 53), new(900, 430, 2.4f, 53), new(980, 490, 3.1f, 48)];
    const float BayWay = 1.2f, Fast = 85;

    // Each gull's own round: its middle, how wide, how high, its pace and phase. All paths are clear of canvas, masts, palms and the lighthouse
    // (godot/arenas/clip_corsair.py follows them); measure again after a change.
    readonly record struct Round(float X, float Y, float Wide, float High, float Pace, float Phase);
    static readonly Round[] Flock =
    [
        new(-203, 105, 37, 66, .227f, 0), new(123, 123, 46, 95, -.261f, 6.6f), new(-118, 247, 62, 83, .296f, 11), new(109, 204, 51, 71, -.18f, 8.8f), new(-194, -68, 51, 74, .22f, 2.2f),
        new(202, -90, 50, 33, -.187f, 13.2f), new(142, 19, 55, 34, .237f, 15.4f), new(195, 240, 72, 96, -.274f, 17.6f), new(-106, 211, 74, 116, .179f, 26.4f), new(226, 0, 47, 110, .242f, 4.4f),
        new(174, -71, 53, 62, .259f, 19.8f), new(-171, 247, 32, 57, .268f, 24.2f), new(221, -63, 52, 88, -.284f, 22)
    ];
    static readonly Round[] BayFlock =
    [
        new(560, 692, 132, 142, -.188f, 4.4f), new(885, 807, 89, 99, -.159f, 19.8f), new(983, 511, 77, 45, .159f, 22), new(230, 582, 100, 147, -.14f, 8.8f), new(396, 851, 122, 59, .178f, 0),
        new(1027, 792, 80, 165, .202f, 2.2f), new(576, 932, 100, 96, .168f, 6.6f), new(706, 865, 79, 172, -.181f, 15.4f), new(887, 447, 63, 190, .15f, 24.2f), new(1298, 562, 109, 84, -.195f, 17.6f),
        new(1165, 991, 82, 84, .152f, 13.2f), new(1256, 327, 71, 50, .185f, 26.4f), new(1060, 953, 117, 46, .137f, 11)
    ];

    Node3D? _offing, _vessel;
    ShaderMaterial _sea = null!;
    readonly List<(Arm Arm, ShaderMaterial Look)> _arms = [];
    readonly Vector3[] _rings = new Vector3[5];
    readonly Vector4[] _spine = new Vector4[Points];
    Transform3D[] _rocks = [];
    float _fps;

    public override void Build(ArenaView v)
    {
        var mini = v.Data.Mini;
        var q = v.Quality;
        _arms.Clear();
        Array.Clear(_rings);
        _rocks = [];
        // Everything of hers is in the ship's own measure.
        var bay = v.Put(new Node3D { Name = "Bay" });
        if (mini) (bay.Scale, bay.Position) = (Vector3.One * .0216f, new(-11.82f, .72f, -.8488f));
        bay.AddChild(_offing = new Node3D { Name = "Offing" });
        _vessel = v.Put(new Node3D { Name = "Vessel" });
        if (mini) Rocks(v);
        Tide.Dress(bay.GetParent(), m => m.SetShaderParameter("deck_grain", q > 0 ? 1f : 0f));

        var sky = v.Data.Info["materials"][Tide.Part(v, "sky")["material"].Int];
        Sky(v, sky, mini);
        _sea = new ShaderMaterial { Shader = Shaders.Get("arenas/corsair_sea", "unshaded,cull_disabled,shadows_disabled,fog_disabled", q == 0 ? ["LOW"] : []), RenderPriority = -10 };
        Tide.Wet(_sea);
        ArenaBuilder.Heaven(_sea, sky);
        _sea.SetShaderParameter("still", mini ? 1f : 0f);
        if (mini)
        {
            Vector4 Isle(float x, float y, float a, float b) => new((x + 197) / .36f, (y - 12) / .36f, a / .36f, b / .36f);
            _sea.SetShaderParameter("isles", new Vector4[] { Isle(243, 48, 58, 74), Isle(16, 232, 84, 44), Isle(-130, 300, 60, 40), Isle(300, -170, 40, 34) });
            _sea.SetShaderParameter("isle_count", 4);
        }
        var water = Tide.One(Water(q switch { 0 => 96, 1 => 144, 2 => 208, _ => 256 }, q switch { 0 => 56, 1 => 78, 2 => 100, _ => 120 }), _sea, 4200);
        water.Position = new(0, 0, Sea);
        _offing.AddChild(water);

        var n = 0;
        foreach (var arm in mini ? InTheBay : Beside)
        {
            if (q == 0 && n > 2) break;
            var look = Tide.Material("corsair_arm");
            look.SetShaderParameter("wide", 5.4f * arm.Long / 90);
            _offing.AddChild(Tide.One(ArmShape(q), look, arm.Long * 1.6f + 1600));
            _arms.Add((arm, look));
            n++;
        }

        _vessel.AddChild(Tide.One(SailGrid(q switch { 0 => 10, 1 => 18, _ => 30 }, q switch { 0 => 9, 1 => 15, _ => 24 }), Canvas(v, q), 300));
        Cloth(v, "wash", q);
        Cloth(v, "flag", q);
        Gulls(mini, q);
        var pod = (mini ? BayPod : Pod).Take(q == 0 ? 2 : 5).ToArray();
        var turn = mini ? BayWay : 0;
        if (q > 0 || !mini)
        {
            var hide = Tide.Material("corsair_dolphin");
            hide.SetShaderParameter("turn", turn); hide.SetShaderParameter("every", Every); hide.SetShaderParameter("high", mini ? 60f : 46f); hide.SetShaderParameter("go", mini ? 1f : 0f);
            _offing.AddChild(Tide.Swarm(Dolphin(q > 1 ? 1 : .6f), hide, [.. pod.Select(d => (Vector3.Zero, 1f, Colors.White, d))], 1600));
        }
        else pod = [];
        if (q > 0) Spray(v, mini, pod);

        new Reach().Rigging(-3, 5.6f, 0x6b4a22, 8.5f)
            .Show(v);
        // The cabin lies far aft, and is dark only if the sun's shadows reach it.
        if (q == 1 && !mini) foreach (var sun in bay.GetParent().GetChildren().OfType<DirectionalLight3D>()) sun.DirectionalShadowMaxDistance = 115;
        Tide.Soften(bay.GetParent(), q);
        Tick(v.Time);
    }

    public override void Tick(double time)
    {
        var t = (float)time;
        if (_offing is null) return;
        // The table is part of the ship: from there it is the sea and the sky that move.
        if (_rocks.Length == 0) _offing.Basis = Basis.FromEuler(new(.011f * MathF.Sin(t * .43f) + .004f * MathF.Sin(t * .97f), .03f * MathF.Sin(t * .5f + 1) + .007f * MathF.Sin(t * 1.2f), 0));
        else
        {
            float f = t * _fps % _rocks.Length, k = f % 1;
            Transform3D a = _rocks[(int)f], b = _rocks[((int)f + 1) % _rocks.Length];
            _vessel!.Transform = new(new Basis(a.Basis.X.Lerp(b.Basis.X, k), a.Basis.Y.Lerp(b.Basis.Y, k), a.Basis.Z.Lerp(b.Basis.Z, k)), a.Origin.Lerp(b.Origin, k));
        }
        for (var i = 0; i < _arms.Count; i++) _rings[i] = Bend(_arms[i].Arm, _arms[i].Look, t);
        _sea.SetShaderParameter("arms", _rings);
    }

    /// <summary>In the miniature she rocks at her moorings, as her masts and decks do in the data.</summary>
    void Rocks(ArenaView v)
    {
        var track = Tide.Part(v, "sails")["track"];
        int n = track["frames"].Int;
        _fps = track["fps"].F;
        var all = v.Data.Read<float>(track["at"].Int, n * 10);
        _rocks = new Transform3D[n];
        for (var i = 0; i < n; i++) { var f = all.Slice(i * 10, 10); _rocks[i] = new(new Basis(new Quaternion(f[3], f[4], f[5], f[6]).Normalized()) * Basis.FromScale(new(f[7], f[8], f[9])), new(f[0], f[1], f[2])); }
    }

    void Sky(ArenaView v, J m, bool mini)
    {
        static Vector3 V(J c) => new(c[0].F, c[1].F, c[2].F);
        var r = new ShaderMaterial { Shader = Shaders.File("sky"), RenderPriority = -20 };
        ArenaBuilder.Heaven(r, m);
        if (m.Has("cloudLight")) { r.SetShaderParameter("cloud_light", V(m["cloudLight"])); r.SetShaderParameter("cloud_shade", V(m["cloudShade"])); }
        r.SetShaderParameter("amount", m["amount"].FOr(1)); r.SetShaderParameter("stars", m["stars"].F); r.SetShaderParameter("disc", m["disc"].F);
        if (m.Has("land")) { r.SetShaderParameter("land", V(m["land"])); r.SetShaderParameter("far_land", 1f); }
        // About the miniature the dome is as near as the edge of its sea, so that the two meet.
        var far = v.Data.Info["far"].FOr(120) * .7f;
        var dome = new MeshInstance3D { Mesh = new SphereMesh { Radius = far, Height = far * 2, RadialSegments = 48, Rings = 24 }, MaterialOverride = r, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _offing!.AddChild(dome);

        // The sea stacks in the haze.
        var part = Tide.Part(v, "crags");
        var g = Tide.Shape(v, "crags");
        var stone = new ShaderMaterial { Shader = Shaders.Get("bare", "unshaded,shadows_disabled,cull_disabled") };
        stone.SetShaderParameter("hazy", 0f);
        var crags = Tide.One(Tide.Mesh(g, g.Tint), stone);
        if (!mini) { _offing!.AddChild(crags); return; }
        var w = part["world"].Floats;
        crags.Transform = new(new Basis(new(w[0], w[1], w[2]), new(w[4], w[5], w[6]), new(w[8], w[9], w[10])), new(w[12], w[13], w[14]));
        v.Put(crags);
    }

    /// <summary>Rings of water about the ship, wider and wider apart, as far as the eye goes.</summary>
    static ArrayMesh Water(int round, int rings)
    {
        var at = new Vector3[round * (rings + 1)];
        var index = new List<int>();
        for (var j = 0; j <= rings; j++)
        {
            var r = 20 * MathF.Pow(161, j / (float)rings) - 2;
            for (var i = 0; i < round; i++)
            {
                var a = i * MathF.Tau / round;
                at[j * round + i] = new(MathF.Cos(a) * r, MathF.Sin(a) * r - 10, 0);
                if (j == rings) continue;
                int c = j * round + i, d = j * round + (i + 1) % round;
                index.AddRange([c, d, c + round, d, d + round, c + round]);
            }
        }
        return Tide.Mesh(at, null, [.. index]);
    }

    static ShaderMaterial Canvas(ArenaView v, int q)
    {
        var m = Tide.Material("corsair_sails");
        var all = v.Data.Info["sails"].ToList();
        foreach (var k in new[] { "ca", "cb", "cc", "cd", "belly" }) m.SetShaderParameter(k, all.Select(s => new Vector3(s[k][0].F, s[k][1].F, s[k][2].F)).ToArray());
        m.SetShaderParameter("look", all.Select(s => new Vector4(s["look"][0].F, s["look"][1].F, s["look"][2].F, s["look"][3].F)).ToArray());
        m.SetShaderParameter("fine", q > 1 ? 1f : 0f);
        return m;
    }

    static ArrayMesh SailGrid(int wide, int tall)
    {
        var at = new List<Vector3>(); var on = new List<Vector2>(); var which = new List<Vector2>(); var index = new List<int>();
        for (var s = 0; s < 12; s++)
        {
            var b = at.Count;
            for (var j = 0; j <= tall; j++) for (var i = 0; i <= wide; i++)
            {
                at.Add(new(i, j, s)); on.Add(new(i / (float)wide, j / (float)tall)); which.Add(new(s, 0));
                if (i == wide || j == tall) continue;
                var k = b + j * (wide + 1) + i;
                index.AddRange([k, k + 1, k + wide + 1, k + 1, k + wide + 2, k + wide + 1]);
            }
        }
        return Tide.Mesh([.. at], null, [.. index], [.. on], [.. which]);
    }

    /// <summary>The washing and the flag keep their shapes and pictures from the data; what they need to swing is worked out here.</summary>
    void Cloth(ArenaView v, string name, int q)
    {
        var part = Tide.Part(v, name);
        var g = Tide.Shape(v, name);
        var own = new Vector2[g.Count];
        var tint = new Color[g.Count];
        var m = new ShaderMaterial { Shader = Shaders.File("arenas/corsair_cloth") };
        Tide.Wet(m);
        m.SetShaderParameter("map", v.Data.Images[v.Data.Info["materials"][part["material"].Int]["map"].Int]!);
        if (name == "wash")
        {
            const int Side = 15;
            for (var i = 0; i < g.Count; i++)
            {
                int cloth = i / (Side * Side), k = i % (Side * Side);
                own[i] = new(k % Side / (Side - 1f), k / Side / (Side - 1f));
                tint[i] = new((cloth * 2.1f + 1) / 20, (g.At[cloth * Side * Side].Z - g.At[cloth * Side * Side + Side * (Side - 1)].Z) / 10, 0);
            }
            var way = g.At[Side - 1] - g.At[0];
            m.SetShaderParameter("line", new Vector2(way.X, way.Y).Normalized());
        }
        else
        {
            m.SetShaderParameter("kind", 1);
            for (var i = 0; i < g.Count; i++) own[i] = new((g.At[i].Y + 7.8f) / 24, (g.At[i].Z + 10.8f) / 18);
        }
        var o = Tide.One(Tide.Mesh(g.At, g.Way, g.Index, Flip(g.On!), own, tint), m, 200);
        if (name == "flag") o.Position = new(0, 187, 124);
        _vessel!.AddChild(o);
    }
    static Vector2[] Flip(Vector2[] on) => [.. on.Select(u => new Vector2(u.X, 1 - u.Y))];

    static ArrayMesh ArmShape(int q)
    {
        int rings = q switch { 0 => 27, 1 => 36, _ => 54 }, sides = q switch { 0 => 8, 1 => 12, _ => 18 };
        var at = new List<Vector3>(); var way = new List<Vector3>(); var on = new List<Vector2>(); var cup = new List<Vector2>(); var index = new List<int>();
        for (var i = 0; i <= rings; i++) for (var j = 0; j <= sides; j++)
        {
            at.Add(new(i, j, 0)); way.Add(Vector3.Back); on.Add(new(i / (float)rings, j * MathF.Tau / sides - MathF.PI)); cup.Add(default);
            if (i == rings || j == sides) continue;
            var k = i * (sides + 1) + j;
            index.AddRange([k, k + 1, k + sides + 1, k + 1, k + sides + 2, k + sides + 1]);
        }
        // Two rows of suckers, each a small bowl.
        (float R, float Z)[] bowl = [(0, .04f), (.45f, .12f), (.78f, .42f), (1, .2f), (.6f, -.25f)];
        if (q > 0) for (var l = 5f; l < 53; l += q > 1 ? 1.85f : 3) foreach (var side in new[] { -.46f, .46f })
        {
            const int N = 9;
            var b = at.Count;
            for (var i = 0; i < bowl.Length; i++) for (var j = 0; j <= N; j++)
            {
                var a = j * MathF.Tau / N;
                var (r, z) = bowl[i];
                var slope = i switch { 0 => 0, 1 => -.4f, 2 => -.2f, 3 => .8f, _ => .9f };
                at.Add(new(MathF.Cos(a) * r, MathF.Sin(a) * r, z)); way.Add(new Vector3(MathF.Cos(a) * slope, MathF.Sin(a) * slope, 1 - Math.Abs(slope)).Normalized()); on.Add(new(l / 54, side)); cup.Add(new(1, 0));
                if (i == bowl.Length - 1 || j == N) continue;
                var k = b + i * (N + 1) + j;
                index.AddRange([k, k + 1, k + N + 1, k + 1, k + N + 2, k + N + 1]);
            }
        }
        return Tide.Mesh([.. at], [.. way], [.. index], [.. on], [.. cup]);
    }

    /// <summary>Up for most of the time, under for a while. The arm bends more and more to its tip and feels about.</summary>
    Vector3 Bend(Arm a, ShaderMaterial look, float t)
    {
        const int Steps = (Points - 1) * 2;
        float p = a.Phase, life = (t * .021f + p * .37f) % 1, up = Math.Min(1, life * 7) * Math.Min(1, (1 - life) * 7), rise = up * up * (3 - 2 * up), way = a.Way + .32f * MathF.Sin(t * .23f + p) + .1f * MathF.Sin(t * .7f + p);
        float dx = MathF.Cos(way), dy = MathF.Sin(way), curl = 3.5f + 1.5f * MathF.Sin(t * .31f + p) + .5f * MathF.Sin(t * .83f + p * 2), lean = .13f * MathF.Sin(t * .4f + p), bend = lean;
        float x = a.X, y = a.Y, z = Sea - 20 - (1 - rise) * a.Long * 1.02f, step = a.Long / Steps;
        for (var i = 0; i <= Steps; i++)
        {
            var l = i / (float)Steps;
            bend += (lean * .4f + curl * MathF.Pow(l, 2.6f) * 3.1f + .55f * MathF.Sin(t * .62f + p - l * 7) * l) / Steps;
            if (i % 2 == 0) _spine[i / 2] = new(x, y, z, bend);
            float s = MathF.Sin(bend), side = .09f * MathF.Sin(t * .9f + p - l * 5) * l;
            x += (s * dx - dy * side) * step; y += (s * dy + dx * side) * step; z += MathF.Cos(bend) * step;
        }
        look.SetShaderParameter("spine", _spine);
        look.SetShaderParameter("ahead", new Vector2(dx, dy));
        return new(a.X, a.Y, rise * 5.4f * a.Long / 90);
    }

    /// <summary>Where the seas meet her side, about her bow, and where dolphins come down.</summary>
    void Spray(ArenaView v, bool mini, Color[] pod)
    {
        static float Half(float y) => y > 84 ? 38 - 9 * MathF.Pow((y - 84) / 112, 1.7f) : y > -96 ? 38 : 38 * MathF.Max(0, 1 - MathF.Pow((-96 - y) / 168, 2.1f));
        var all = new List<(Vector3 At, float R, Vector3 Go, float Arc, float Life, float Wait, float Phase)>();
        if (!mini)
        {
            for (var i = 0; i < 46; i++)
            {
                int s = i % 2 == 1 ? 1 : -1, g = i / 6, o = i * 7 % 5;
                float y = -190 + g * 52 + i * 13 % 17 - 8;
                all.Add((new(s * (Half(y) + 3 + o * .8f), y, Sea + 6), 1.1f + i * 3 % 4 * .42f, new(s * (2 + o), -4 + o * 1.5f, 17 + i * 11 % 9), 14, 1.5f, 5.5f, g * 1.9f + o * .09f));
            }
            for (var i = 0; i < 26; i++)
            {
                int s = i % 2 == 1 ? 1 : -1, o = i % 5;
                all.Add((new(s * (3 + o), Bow + 10 - o * 2, Sea + 8), 1.8f + i % 4 * .6f, new(s * (16 + o * 3), 16, 20 + i * 7 % 11), 20, 1.7f, 3.1f, o * .12f));
            }
        }
        float k = mini ? 1.9f : 1;
        foreach (var d in pod)
            for (var i = 0; i < 12; i++)
            {
                // Little as they leave the water, more as they dive.
                var down = i > 3;
                float a = i * 2.4f, wide = down ? 7 : 4;
                // The bay's leap forward: out here, in there.
                float on = mini ? (down ? .2f : -.2f) * Every * Fast : 0, x = d.R + on * MathF.Sin(BayWay), y = d.G - on * MathF.Cos(BayWay);
                all.Add((new(x + MathF.Cos(a) * 2, y + MathF.Sin(a) * 2, Sea - 1), (down ? 1.5f : .9f) * k * (.7f + i % 3 * .25f), new Vector3(MathF.Cos(a) * wide, MathF.Sin(a) * wide, down ? 9 + i % 4 * 2.5f : 6) * k, 13 * k, 1, Every - 1, d.B - (down ? .715f : .3f) * Every + Every * 2 - i % 3 * .05f));
            }
        if (all.Count == 0) return;
        var from = v.Data.Info["materials"].FirstOrDefault(m => m["shader"].Str == "puffs");
        var look = new ShaderMaterial { Shader = Shaders.File("puffs") };
        look.SetShaderParameter("light", new Vector3(.96f, .98f, 1)); look.SetShaderParameter("shade", Tide.C(0xbfe0e4)); look.SetShaderParameter("hazy", 0f);
        var to = new float[all.Count * 20];
        // This shader wants arena measures.
        var unit = mini ? .0216f : 1;
        for (var i = 0; i < all.Count; i++)
        {
            var (at, r, go, arc, life, wait, phase) = all[i];
            go *= unit;
            ReadOnlySpan<float> row = [r, 0, 0, at.X, 0, r, 0, at.Y, 0, 0, r, at.Z, go.X, go.Y, go.Z, arc * unit, life, wait, phase, 0];
            row.CopyTo(to.AsSpan(i * 20));
        }
        _offing!.AddChild(new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new QuadMesh { Size = new(2, 2) }, InstanceCount = all.Count, Buffer = to },
            MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new(-1500, -1500, -100), new(3000, 3000, 300))
        });
    }

    void Gulls(bool mini, int q)
    {
        var m = Tide.Material("corsair_gull");
        if (mini) m.SetShaderParameter("big", 3f);
        var n = q switch { 0 => 4, 1 => 7, 2 => 9, _ => 13 };
        _offing!.AddChild(Tide.Swarm(Gull(), m, [.. (mini ? BayFlock : Flock).Take(n).Select(g => (new Vector3(g.X, g.Y, 0), 1f, Colors.White, new Color(g.Wide, g.High, g.Pace, g.Phase)))], 1400));
    }

    static ArrayMesh Gull()
    {
        var at = new List<Vector3>(); var wing = new List<Vector2>(); var tint = new List<Color>(); var index = new List<int>();
        Color white = new(.96f, .95f, .92f), grey = new(.6f, .64f, .71f), dark = new(.17f, .18f, .21f), horn = new(.94f, .66f, .18f);
        // Rings from the tip of the beak to the tail: place, half width, half height, middle, colour.
        (float Y, float X, float Z, float Mid, Color C)[] rings =
        [
            (-2.12f, .01f, .01f, .05f, horn), (-2, .055f, .06f, .13f, horn), (-1.72f, .085f, .1f, .2f, horn), (-1.7f, .15f, .16f, .21f, white), (-1.5f, .26f, .27f, .25f, white), (-1.2f, .25f, .27f, .2f, white),
            (-.8f, .32f, .3f, .08f, white), (-.2f, .42f, .37f, 0, white), (.4f, .36f, .32f, 0, white), (1, .22f, .2f, .02f, white), (1.4f, .2f, .06f, .05f, white), (2.05f, .4f, .02f, .06f, white)
        ];
        const int S = 9;
        for (var i = 0; i < rings.Length; i++) for (var j = 0; j <= S; j++)
        {
            var (y, x, z, mid, c) = rings[i];
            var a = j * MathF.Tau / S;
            at.Add(new(MathF.Cos(a) * x, y, mid + MathF.Sin(a) * z)); wing.Add(default); tint.Add(c);
            if (i == rings.Length - 1 || j == S) continue;
            var k = i * (S + 1) + j;
            index.AddRange([k, k + 1, k + S + 1, k + 1, k + S + 2, k + S + 1]);
        }
        foreach (var s in new[] { -1f, 1f }) { var b = at.Count; foreach (var (y, z) in new[] { (-1.6f, .3f), (-1.5f, .38f), (-1.4f, .3f), (-1.5f, .24f) }) { at.Add(new(s * (y is -1.5f ? .27f : .255f), y, z)); wing.Add(default); tint.Add(dark); } index.AddRange([b, b + 1, b + 2, b, b + 2, b + 3]); }
        // Leading and trailing edge along each wing, grey above and white below.
        (float X, float F, float B)[] cut = [(0, -.5f, .72f), (.7f, -.66f, .56f), (1.4f, -.78f, .4f), (2.05f, -.82f, .28f), (2.8f, -.68f, .36f), (3.6f, -.38f, .42f), (4.4f, .1f, .55f), (5, .62f, .78f)];
        foreach (var s in new[] { -1f, 1f }) foreach (var top in new[] { true, false })
        {
            var b = at.Count;
            for (var i = 0; i < cut.Length; i++)
            {
                var (x, f, e) = cut[i];
                for (var j = 0; j < 3; j++)
                {
                    at.Add(new(x, Mathf.Lerp(f, e, j / 2f), (top ? .05f : -.02f) + (j == 1 ? .05f : 0) * (1 - x / 6))); wing.Add(new(x, s)); tint.Add(x > 4.3f ? dark : top && j < 2 ? grey : white);
                    if (i == cut.Length - 1 || j == 2) continue;
                    var k = b + i * 3 + j;
                    index.AddRange([k, k + 3, k + 1, k + 1, k + 3, k + 4]);
                }
            }
        }
        return Tide.Mesh([.. at], Tide.Ways([.. at], [.. index]), [.. index], null, [.. wing], [.. tint]);
    }

    static ArrayMesh Dolphin(float fine)
    {
        var at = new List<Vector3>(); var index = new List<int>();
        // Place, half width, half height, middle.
        (float X, float Y, float Z, float Mid)[] rings =
        [
            (.5f, .004f, .004f, -.022f), (.485f, .013f, .011f, -.021f), (.43f, .017f, .014f, -.018f), (.4f, .028f, .03f, -.008f), (.36f, .047f, .052f, 0), (.29f, .066f, .072f, .002f), (.18f, .084f, .092f, 0),
            (.05f, .09f, .1f, 0), (-.1f, .078f, .088f, 0), (-.24f, .05f, .06f, .003f), (-.36f, .024f, .036f, .005f), (-.44f, .01f, .02f, .005f), (-.47f, .004f, .006f, .005f)
        ];
        var n = Math.Max(8, (int)(14 * fine));
        for (var i = 0; i < rings.Length; i++) for (var j = 0; j <= n; j++)
        {
            var (x, y, z, mid) = rings[i];
            var a = j * MathF.Tau / n;
            at.Add(new(x, MathF.Cos(a) * y, mid + MathF.Sin(a) * z));
            if (i == rings.Length - 1 || j == n) continue;
            var k = i * (n + 1) + j;
            index.AddRange([k, k + 1, k + n + 1, k + 1, k + n + 2, k + n + 1]);
        }
        void Fin(params Vector3[] p) { var b = at.Count; at.AddRange(p); for (var i = 1; i + 1 < p.Length; i++) index.AddRange([b, b + i, b + i + 1]); }
        Fin(new(.05f, 0, .085f), new(-.03f, 0, .15f), new(-.085f, 0, .18f), new(-.075f, 0, .13f), new(-.08f, 0, .08f));
        foreach (var s in new[] { -1f, 1f })
        {
            Fin(new(.24f, s * .055f, -.045f), new(.18f, s * .13f, -.09f), new(.09f, s * .175f, -.115f), new(.12f, s * .11f, -.085f), new(.15f, s * .06f, -.055f));
            Fin(new(-.43f, 0, .005f), new(-.47f, s * .07f, .005f), new(-.55f, s * .14f, .005f), new(-.52f, s * .06f, .005f), new(-.49f, 0, .005f));
        }
        return Tide.Mesh([.. at], Tide.Ways([.. at], [.. index]), [.. index]);
    }
}
