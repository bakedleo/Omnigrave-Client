using Godot;

namespace Omnigrave.Arenas;

/// <summary>Lanternwick Inn: a market square at dusk whose people live their day round the table, under strings of lights and paper lanterns that rise over the roofs.</summary>
public sealed class Lanternwick : Place
{
    const float K = 1.07f;
    static readonly Vector2[] Poles = [new(-6.28f, .33f), new(-2.9f, .67f), new(1.1f, .41f), new(4.42f, .96f), new(6.55f, .56f)];
    static readonly string[] Own = ["doors", "door-glass", "door-light"];
    public override HashSet<string> Leaves => [.. Own];

    Town _town = null!;
    Crowd _crowd = null!;
    Flicker _flicker = null!;
    double _last = -1;
    MultiMesh[] _doors = [];
    MultiMesh _lamps = null!;
    readonly float[] _lampRows = new float[12 * 20];
    float[] _opened = [];
    readonly Vector3[] _warmAt = new Vector3[8], _warm = new Vector3[8];
    readonly float[] _warmReach = new float[8];

    public override void Build(ArenaView v)
    {
        var q = v.Quality;
        var square = v.Put(new Node3D { Scale = new(K, K, K) });
        _flicker = new Flicker(v);
        _crowd = new Crowd(v, square);
        var gates = Doors(v, square);
        _town = new Town(_crowd, gates, q switch { 0 => 12, 1 => 14, 2 => 17, _ => 20 }, new Walls());
        Strings(v, square);
        LampGlow(v, square);

        // Candles in the far corners, on what is there of the data.
        var candles = new Candles();
        foreach (var s in (int[])[-1, 1])
            for (var j = 0; j < 3; j++)
                candles.Add(new Vector3(s * 7.24f + (j - 1) * .18f, 5.33f + (j == 1 ? .125f : -.04f), new[] { .36f, .61f, .255f }[j] + .075f) * K, .235f);
        candles.Show(v, .9f);

        var reach = new Reach().Lamp(-7.4f, 5.4f, 0xa8601c, 4.2f).Lamp(7.4f, 5.4f, 0xa8601c, 4.2f)
            .Motes(9, Reach.Down(), .045f, 0xb8562a, 0xe59a3c, 2.4f, Reach.Shape.Leaf, true)
            .Motes(34, Reach.Around(-3), .04f, 0xb8562a, 0xf0b44a, 1.5f, Reach.Shape.Leaf, true, 1)
            // Sparks go up from the hearth.
            .Motes(10, "q = vec3(6.13 + (r.y - .5) * .9 + .25 * sin(f * 7. + r.x * 30.) * f, 8.7 - .5 * f, -.5 + 3.2 * f);", .22f, 0xff4a0d, 0xffcc66, .8f, Reach.Shape.Dot, false, 1);
        reach.Show(v);
        if (q > 0) Wishes(v);
        if (q > 0) Birds(v);
        Tick(v.Time);
    }

    // Doors that swing, warm light behind them.
    List<Gate> Doors(ArenaView v, Node3D square)
    {
        var parts = Own.Select(n => v.Data.Info["parts"].First(p => p["name"].Str == n)).ToArray();
        // The light on the step never turns: it tells where each house stands.
        var at = parts[2]["many"][0].Int;
        var n = parts[2]["many"][1].Int;
        var rows = v.Data.Read<float>(at, n * 16);
        var gates = new List<Gate>();
        for (var i = 0; i < n; i++)
        {
            var r = rows.Slice(i * 16, 16);
            var across = new Vector3(r[0], r[4], r[8]).Normalized();
            var back = new Vector3(r[1], r[5], r[9]).Normalized();
            var o = new Vector3(r[3], r[7], r[11]) - back * .1f - new Vector3(0, 0, .045f);
            Vector2 Flat(float y) => new(o.X + back.X * y, o.Y + back.Y * y);
            gates.Add(new Gate { Out = Flat(-.85f), Inside = Flat(.62f), Frame = new Transform3D(new Basis(across, back, new Vector3(0, 0, 1)), o) });
        }
        var paint = new ShaderMaterial { Shader = Shaders.Get("paint", "unshaded,cull_back", "MANY") };
        v.Light(paint, false);
        var glass = new ShaderMaterial { Shader = Shaders.Get("bare", "unshaded,shadows_disabled,cull_disabled") };
        var glow = new ShaderMaterial { Shader = Shaders.File("arenas/lanternwick_glow"), RenderPriority = 3 };
        MultiMesh Make(Mesh mesh, Material m)
        {
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = n };
            square.AddChild(new MultiMeshInstance3D { Multimesh = many, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            return many;
        }
        _doors = [Make(Shape(v.Data.Meshes[parts[0]["mesh"].Int]), paint), Make(Shape(v.Data.Meshes[parts[1]["mesh"].Int]), glass), Make(new QuadMesh(), glow)];
        for (var i = 0; i < n; i++)
        {
            _doors[0].SetInstanceColor(i, new(1, 1, 1, .8f)); _doors[0].SetInstanceCustomData(i, new(0, 0, 0, 1));
            _doors[1].SetInstanceColor(i, new(1, .671f, .305f, 1));
            var f = gates[i].Frame;
            _doors[2].SetInstanceTransform(i, new Transform3D(Basis.FromScale(new(1.9f, 1.9f, 1)), f * new Vector3(0, -.75f, .06f)));
            _doors[2].SetInstanceCustomData(i, new(i, 0, 1, 0));
        }
        _opened = [.. Enumerable.Repeat(-1f, n)];
        return gates;
    }

    static ArrayMesh Shape(MeshData g)
    {
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = g.At; a[(int)Mesh.ArrayType.Normal] = g.Way; a[(int)Mesh.ArrayType.Index] = g.Index;
        if (g.Tint is { } t) a[(int)Mesh.ArrayType.Color] = t;
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return m;
    }

    static float Hang(int i, float f) => Poles[i].Y + (Poles[i + 1].Y - Poles[i].Y) * f - .32f * MathF.Sin(f * MathF.PI);

    /// <summary>Strings of lights between the poles beside the table, their glow, and what they throw on the cobbles.</summary>
    void Strings(ArenaView v, Node3D square)
    {
        List<Vector3> at = []; List<Vector2> on = []; List<int> index = [];
        List<(Vector3 At, float F)> bulbs = [];
        foreach (var s in (int[])[-1, 1])
            for (var i = 0; i + 1 < Poles.Length; i++)
            {
                const int Steps = 14;
                for (var k = 0; k <= Steps; k++)
                {
                    var f = k / (float)Steps;
                    var p = new Vector3(s * 8.88f, Mathf.Lerp(Poles[i].X, Poles[i + 1].X, f), Hang(i, f));
                    // Three edges are enough for a wire.
                    for (var e = 0; e < 3; e++) { var a = e * MathF.Tau / 3 + .5f; at.Add(p + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * .013f); on.Add(new(f, 0)); }
                    if (k == Steps) continue;
                    var o = at.Count - 3;
                    for (var e = 0; e < 3; e++) { var g = (e + 1) % 3; index.AddRange([o + e, o + g, o + e + 3, o + g, o + g + 3, o + e + 3]); }
                }
                for (var k = 0; k < 4; k++) { var f = (k * 4 + 2) / 16f; bulbs.Add((new(s * 8.88f, Mathf.Lerp(Poles[i].X, Poles[i + 1].X, f), Hang(i, f) - .074f), f)); }
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = at.ToArray(); arrays[(int)Mesh.ArrayType.TexUV] = on.ToArray(); arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var wire = new ArrayMesh();
        wire.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        square.AddChild(new MeshInstance3D { Mesh = wire, MaterialOverride = new ShaderMaterial { Shader = Shaders.File("arenas/lanternwick_wire") }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        Color warm = new(1, .72f, .24f), rose = new(1, .5f, .2f);
        var lights = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 8, Rings = 5 }, InstanceCount = bulbs.Count };
        var glow = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new QuadMesh(), InstanceCount = bulbs.Count * (v.Quality > 0 ? 2 : 1) };
        for (var i = 0; i < bulbs.Count; i++)
        {
            var (p, f) = bulbs[i];
            var c = i % 5 == 3 ? rose : warm;
            lights.SetInstanceTransform(i, new Transform3D(Basis.FromScale(new(.07f, .07f, .1f)), p)); lights.SetInstanceColor(i, c); lights.SetInstanceCustomData(i, new(i, f, 0, 0));
            glow.SetInstanceTransform(i, new Transform3D(Basis.FromScale(new(.95f, .95f, 1)), p)); glow.SetInstanceColor(i, new Color(1, .34f, .04f) * .62f); glow.SetInstanceCustomData(i, new(i, f, 0, .22f));
            if (v.Quality == 0) continue;
            var o = bulbs.Count + i;
            glow.SetInstanceTransform(o, new Transform3D(Basis.FromScale(new(1.9f, 1.5f, 1)), new(p.X + Math.Sign(p.X) * .12f, p.Y, Town.Ground + .05f))); glow.SetInstanceColor(o, new Color(1, .36f, .08f) * .15f); glow.SetInstanceCustomData(o, new(i, 0, 1, .22f));
        }
        square.AddChild(new MultiMeshInstance3D { Multimesh = lights, MaterialOverride = new ShaderMaterial { Shader = Shaders.File("arenas/lanternwick_bulb") }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        square.AddChild(new MultiMeshInstance3D { Multimesh = glow, MaterialOverride = new ShaderMaterial { Shader = Shaders.File("arenas/lanternwick_glow"), RenderPriority = 3 }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    void LampGlow(ArenaView v, Node3D square)
    {
        _lamps = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new QuadMesh(), InstanceCount = 12 };
        square.AddChild(new MultiMeshInstance3D { Multimesh = _lamps, MaterialOverride = new ShaderMaterial { Shader = Shaders.File("arenas/lanternwick_glow"), RenderPriority = 3 }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new(-13, -8, -1), new(26, 18, 4)) });
    }

    void Wishes(ArenaView v)
    {
        var n = v.Quality switch { 1 => 26, 2 => 60, _ => 90 };
        var to = new float[n * 16];
        for (var i = 0; i < n; i++)
        {
            float a = i * .618034f % 1, b = i * .754878f % 1, c = i * .569840f % 1;
            // Most of them ahead, over the far roofs; some all round for whoever looks about.
            var way = i % 4 == 3 ? a * MathF.Tau : (a - .5f) * 2.3f;
            ReadOnlySpan<float> row = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, way, 20 + 42 * b * b + 6 * c, (i + .5f) / n, c];
            row.CopyTo(to.AsSpan(i * 16));
        }
        MultiMeshInstance3D Make(Mesh mesh, string shader, int order) => new()
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = n, Buffer = to },
            MaterialOverride = new ShaderMaterial { Shader = Shaders.File(shader), RenderPriority = order }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new(-90, -90, -2), new(180, 180, 90))
        };
        v.Put(Make(new CylinderMesh { TopRadius = .46f, BottomRadius = .34f, Height = 1.05f, RadialSegments = 8, Rings = 1, CapBottom = false }, "arenas/lanternwick_wish", 0));
        v.Put(Make(new QuadMesh(), "arenas/lanternwick_wish_glow", 3));
    }

    void Birds(ArenaView v)
    {
        // One goose: a body and two wings of two pieces each, in its own axes (x ahead, y aside, z up), turned to Godot's.
        Vector3 G(float x, float y, float z) => new(x, z, -y);
        Vector3[] at = [G(.75f, 0, 0), G(-.5f, .07f, 0), G(-.5f, -.07f, 0), G(.22f, 0, .03f), G(-.12f, 0, .03f), G(.12f, .55f, 0), G(-.16f, .5f, 0), G(-.22f, 1.05f, 0), G(.12f, -.55f, 0), G(-.16f, -.5f, 0), G(-.22f, -1.05f, 0)];
        int[] index = [0, 1, 2, 3, 5, 4, 4, 5, 6, 5, 7, 6, 3, 4, 8, 4, 9, 8, 8, 9, 10];
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = at; arrays[(int)Mesh.ArrayType.Index] = index;
        var bird = new ArrayMesh();
        bird.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        const int N = 11;
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = bird, InstanceCount = N };
        for (var i = 0; i < N; i++)
        {
            var row = (i + 1) / 2;
            many.SetInstanceTransform(i, Transform3D.Identity);
            many.SetInstanceCustomData(i, new(-1.7f * row, (i % 2 == 0 ? 1 : -1) * 1.5f * row, i * .37f % 1, 0));
        }
        v.Put(new MultiMeshInstance3D { Multimesh = many, MaterialOverride = new ShaderMaterial { Shader = Shaders.File("arenas/lanternwick_birds") }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new(-100, 30, 5), new(200, 60, 30)) });
    }

    public override void Tick(double time)
    {
        var dt = _last < 0 ? 0 : (float)Math.Max(0, time - _last);
        if (_last >= 0 && dt == 0) return;
        _last = time;
        _town.Tick(dt);

        for (var i = 0; i < _town.Gates.Count; i++)
        {
            var g = _town.Gates[i];
            if (Math.Abs(g.Open - _opened[i]) < .002f) continue;
            _opened[i] = g.Open;
            var k = g.Open * (2 - g.Open);
            var leaf = g.Frame * new Transform3D(new Basis(new Vector3(0, 0, 1), k * 1.55f), new Vector3(-.32f, 0, .145f));
            _doors[0].SetInstanceTransform(i, leaf); _doors[1].SetInstanceTransform(i, leaf);
            _doors[2].SetInstanceColor(i, new Color(1, .4f, .09f) * (.55f * g.Open));
        }

        for (var i = 0; i < 6; i++)
        {
            var l = _town.Lamps[i];
            var side = Math.Sign(l.At.X);
            void Row(int j, float w, float h, float z, float k, float ground, float x)
            {
                ReadOnlySpan<float> row = [w, 0, 0, x, 0, h, 0, l.At.Y, 0, 0, 1, z, k, k * .36f, k * .06f, 1, i, 0, ground, .05f];
                row.CopyTo(_lampRows.AsSpan(j * 20));
            }
            Row(i, 2.3f, 2.3f, 1, .95f * l.Level, 0, l.At.X);
            Row(6 + i, 4.2f, 4.2f, Town.Ground + .055f, .34f * l.Level, 1, l.At.X - side * .3f);
        }
        RenderingServer.MultimeshSetBuffer(_lamps.GetRid(), _lampRows);

        // The two lamps of the data that light the square follow theirs; the hearth burns as high as its wood.
        float Shivers(int i) => 1 + .09f * (float)Math.Sin(i * 3 + time * 7);
        var heat = (3.5f + 7.5f * _town.Heat) / 11 * Flicker.Fire(time);
        _flicker.Set(2, _town.Lamps[1].Level * Shivers(1)); _flicker.Set(3, _town.Lamps[4].Level * Shivers(2)); _flicker.Set(4, Shivers(3)); _flicker.Set(5, heat);
        _flicker.Show();
        for (var i = 0; i < 6; i++)
        {
            var l = _town.Lamps[i];
            _warmAt[i] = new Vector3(l.At.X, l.At.Y, 1) * K; _warm[i] = new Vector3(1, .46f, .12f) * (1.25f * l.Level); _warmReach[i] = 4;
        }
        _warmAt[6] = new(6.13f, 8.9f, -.2f); _warm[6] = new Vector3(1, .34f, .06f) * (1.7f * heat); _warmReach[6] = 4.6f;
        _crowd.Look.SetShaderParameter("lamps", 7); _crowd.Look.SetShaderParameter("lamp_at", _warmAt); _crowd.Look.SetShaderParameter("lamp_light", _warm); _crowd.Look.SetShaderParameter("lamp_reach", _warmReach);
    }
}
