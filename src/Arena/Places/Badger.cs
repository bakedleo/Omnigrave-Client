using Godot;

namespace Omnigrave.Arenas;

/// <summary>The Drowsy Badger: a wet evening outside, a fire inside, a roof that leaks, and a mouse who has noticed the cheese.</summary>
public sealed partial class Badger : Place
{
    const float Floor = -6, X = 44, Far = 46, Aft = -38, Middle = 4;
    ArenaView _v = null!;
    Flicker? _flicker;
    Mouse? _mouse;

    public override void Build(ArenaView v)
    {
        _v = v;
        new Reach().Fire(-6.2f, 5.7f, 0xf0661a, 3.9f).Pane(5.2f, 5.2f, 0x2c4068).Sparks(9, -1, 5.7f).Show(v);
        if (v.Data.Mini) { Wood(); return; }
        _flicker = new Flicker(v);
        // The dark between the slabs of the floor.
        _v.Put(new MeshInstance3D { Mesh = Sheet([new(-X, Aft, Floor - .5f), new(X, Aft, Floor - .5f), new(X, Far, Floor - .5f), new(-X, Far, Floor - .5f)], [default, default, default, default], [default, default, default, default], [0, 1, 2, 0, 2, 3]), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled, AlbedoColor = Color.Color8(92, 74, 80) } });
        Tapers(); Hearth(); Windows(); Leaks();
        _mouse = new Mouse(v);
    }

    public override void Tick(double time)
    {
        if (_v.Data.Mini) { Outside(time); return; }
        if (_flicker is null) return;
        float t = (float)time;
        _flicker.Set(2, Flicker.Fire(time));
        _flicker.Set(3, 1 + .015f * MathF.Sin(t * 2.3f) + .012f * MathF.Sin(t * 5.1f));
        _flicker.Set(4, 1 + .03f * MathF.Sin(t * 3.4f) + .02f * MathF.Sin(t * 7.7f));
        _flicker.Show();
        _mouse?.Tick(time);
    }

    static float Mix(int i, float k) => i * k % 1;

    // Many small pictures of one kind of shaders/arenas/badger_air: a place and four numbers each.
    ShaderMaterial? Air(string kind, uint tone, List<(Vector3 At, Vector4 Own)> list, float power = 1, bool light = true, int order = 3, float grow = 30)
    {
        if (list.Count == 0) return null;
        var m = new ShaderMaterial { Shader = Shaders.Get("arenas/badger_air", "unshaded,cull_disabled,shadows_disabled,depth_draw_never" + (light ? ",blend_add" : ""), [kind]), RenderPriority = order };
        m.SetShaderParameter("tone", Color.Color8((byte)(tone >> 16), (byte)(tone >> 8), (byte)tone));
        m.SetShaderParameter("power", power);
        var to = new float[list.Count * 16];
        for (var i = 0; i < list.Count; i++)
        {
            var (p, k) = list[i];
            ReadOnlySpan<float> row = [1, 0, 0, p.X, 0, 1, 0, p.Y, 0, 0, 1, p.Z, k.X, k.Y, k.Z, k.W];
            row.CopyTo(to.AsSpan(i * 16));
        }
        _v.Put(new MultiMeshInstance3D
        {
            Name = kind, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = m, ExtraCullMargin = grow,
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh(), InstanceCount = list.Count, Buffer = to }
        });
        return m;
    }

    // The wicks, with the size of each flame and the top of what the candle stands on.
    static readonly (float X, float Y, float Z, float Size, float Foot)[] Wicks =
    [
        (9.33f, 5.3f, .75f, .62f, .18f), (-39, .6f, 10.8f, 1, 0), (-39, 2.4f, 9.7f, 1, 0), (-39, 19.6f, 10.2f, 1, 0), (19, 25.6f, 4.45f, 1, 2.72f), (-8.8f, 26.2f, 4.05f, 1, 2.72f),
        (-31.3f, -22, 1.7f, 1, .2f), (26.96f, -12.7f, 1.7f, 1, .2f), (2, -30.7f, 1.7f, 1, .2f)
    ];

    void Tapers()
    {
        var candles = new Candles();
        var pools = new List<(Vector3, Vector4)>();
        foreach (var (x, y, z, k, foot) in Wicks)
        {
            candles.Add(new(x, y, z - .1f * k), 1.2f * k);
            if (foot > 0) pools.Add((new(x, y, foot), new(3.4f * k, x * .7f, 0, 0)));
        }
        candles.Show(_v);
        Air("POOL", 0xff8a2e, pools, .3f, order: 2);
        var lamps = new List<(Vector3, Vector4)>();
        foreach (var (x, y, z) in ((float, float, float)[])[(-20, 2, 19.86f), (20, 2, 19.86f), (-20, -22, 18.96f), (20, -22, 18.96f), (-22, 27, 21.15f), (-7, 33, 10.9f), (8.4f, 33, 10.9f), (24, 33, 10.9f)])
            lamps.Add((new(x, y, z), new(4.6f, x, 0, 0)));
        Air("HALO", 0xff9a40, lamps, .22f, order: 4);
    }

    void Hearth()
    {
        int q = _v.Quality;
        var fire = new Vector3(-40.8f, 10, -4.6f);
        Air("HALO", 0xff6a1c, [(fire + new Vector3(2.6f, 0, 3), new(12, 0, 1, 0))], .15f, order: 4);
        Air("POOL", 0xff5a14, [(new(-36, 10, Floor + .12f), new(9, 0, 1, 0))], .34f, order: 1);
        var embers = new List<(Vector3, Vector4)>();
        for (var i = 0; i < q switch { 0 => 10, 1 => 20, _ => 36 }; i++) embers.Add((fire + new Vector3(.6f, 0, .8f), new(Mix(i, .618f), 7 + 4 * Mix(i, .381f), .1f + .07f * Mix(i, .7f), .16f + .16f * Mix(i, .29f))));
        Air("EMBER", 0xff7a1e, embers, order: 4);
        // The stew.
        if (q > 0) Air("STEAM", 0xd8c8bc, [(new(-39.4f, 6.4f, 1.2f), new(.1f, 6.5f, 1.5f, .5f)), (new(-39.2f, 7.1f, 1.2f), new(.6f, 5.4f, 1.1f, .45f))], light: false, order: 5);
    }

    // Each window: its middle along the wall, half its width, its foot and its top; which wall: left, right, ahead, back.
    static readonly (int Wall, float U, float Half, float Low, float High)[] Panes =
        [(0, -19, 5.4f, 1, 14), (0, 31, 4.6f, 1, 14), (1, 16, 5.4f, 2, 14), (2, -27, 5.4f, 1.5f, 13), (2, 0, 3.4f, 34, 41), (3, -24, 5.4f, 1, 13), (3, 24, 5.4f, 1, 13), (3, 0, 4, 25, 34)];

    static Vector3 On(int wall, float u, float inside, float z) => wall switch { 0 => new(-X + inside, Middle + u, z), 1 => new(X - inside, Middle - u, z), 2 => new(u, Far - inside, z), _ => new(-u, Aft + inside, z) };

    void Windows()
    {
        int q = _v.Quality;
        var at = new List<Vector3>(); var on = new List<Vector2>(); var size = new List<Vector2>(); var index = new List<int>();
        var rain = new List<(Vector3, Vector4)>(); var shafts = new List<(Vector3, Vector4)>(); var dust = new List<(Vector3, Vector4)>();
        var n = 0;
        foreach (var (wall, u, half, low, high) in Panes)
        {
            var first = at.Count;
            foreach (var (a, b) in ((float, float)[])[(-1, 0), (1, 0), (1, 1), (-1, 1)])
            {
                at.Add(On(wall, u + a * half, -1.6f, Mathf.Lerp(low, high, b)));
                on.Add(new((a + 1) * half, b * (high - low))); size.Add(new(half * 2, high - low));
            }
            index.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
            // Rain where the window shows it, near and far.
            for (var i = 0; i < q switch { 0 => 12, 1 => 26, _ => 60 }; i++, n++)
            {
                float away = 3 + 34 * Mix(n, .618f) * Mix(n, .618f), side = (Mix(n, .381f) - .5f) * 2 * (half + away * .55f);
                rain.Add((On(wall, u + side, -away, Math.Max(low - 9, -9)), new(Mix(n, .7549f), high + 14 - Math.Max(low - 9, -9), 1.6f + 1.4f * Mix(n, .5698f), 1.1f + .5f * Mix(n, .29f))));
            }
            // Evening light falls in from the left and from ahead.
            if (q == 0 || wall is not (0 or 2) || low > 20) continue;
            for (var i = -1; i <= 1; i++) shafts.Add((On(wall, u + i * half * .62f, .4f, (low + high) / 2 + 2), new(13.5f, half * .5f, .6f + .2f * (i + 1) / 2, i * 3.3f + u)));
            if (q > 1) for (var i = 0; i < 26; i++, n++) dust.Add((On(wall, u + (Mix(n, .618f) - .5f) * half * 1.8f, .4f, (low + high) / 2 + 2), new(Mix(n, .381f), Mix(n, .7549f), Mix(n, .5698f), .05f + .05f * Mix(n, .29f))));
        }
        var glass = new ShaderMaterial { Shader = Shaders.Get("arenas/badger_glass", "unshaded,cull_disabled,shadows_disabled,depth_draw_never", q > 1 ? ["LENS"] : []), RenderPriority = 1 };
        _v.Put(new MeshInstance3D { Name = "Glass", Mesh = Sheet(at, on, size, index), MaterialOverride = glass, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Air("RAIN", 0xb4cdea, rain, .5f, light: false, order: -1);
        Air("SHAFT", 0x7f9ede, shafts, .16f, order: 5);
        Air("DUST", 0xc8d6ff, dust, .55f, order: 6);
    }

    static ArrayMesh Sheet(List<Vector3> at, List<Vector2> on, List<Vector2> size, List<int> index, List<Color>? tint = null)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        var face = new Vector3[at.Count];
        for (var i = 0; i < index.Count; i += 3)
        {
            var n = (at[index[i + 2]] - at[index[i]]).Cross(at[index[i + 1]] - at[index[i]]).Normalized();
            face[index[i]] = face[index[i + 1]] = face[index[i + 2]] = n;
        }
        arrays[(int)Mesh.ArrayType.Vertex] = at.ToArray(); arrays[(int)Mesh.ArrayType.Normal] = face;
        arrays[(int)Mesh.ArrayType.TexUV] = on.ToArray(); arrays[(int)Mesh.ArrayType.TexUV2] = size.ToArray(); arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        if (tint is not null) arrays[(int)Mesh.ArrayType.Color] = tint.ToArray();
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return m;
    }

    // The roof leaks into a bucket. It has for years; by now also beside it.
    void Leaks()
    {
        (Vector3 At, float R, float Flat, float High, float Every, float Phase)[] all =
        [
            (new(16.4f, 11.6f, Floor + 2.76f), 1.3f, 1, 38, 2.6f, 0), (new(19, 10.7f, Floor + .13f), 1.05f, .75f, 40, 4.1f, 1.3f),
            (new(14.1f, 13.2f, Floor + .13f), .8f, .75f, 40, 7.3f, 4.4f), (new(17.6f, 14.5f, Floor + .13f), .6f, .75f, 0, 60, 30)
        ];
        var at = new List<Vector3>(); var on = new List<Vector2>(); var size = new List<Vector2>(); var tint = new List<Color>(); var index = new List<int>();
        var drops = new List<(Vector3, Vector4)>();
        foreach (var (p, r, flat, high, every, phase) in all)
        {
            var first = at.Count;
            foreach (var (a, b) in ((float, float)[])[(-1, -1), (1, -1), (1, 1), (-1, 1)])
            { at.Add(p + new Vector3(a * r, b * r * flat, 0)); on.Add(new(a, b)); size.Add(new(r, every)); tint.Add(new Color(phase / 10, high / 60, 0)); }
            index.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
            if (high > 0) for (var i = 0; i < 6; i++) drops.Add((p, new(high, every, phase, .17f)));
        }
        var wet = new ShaderMaterial { Shader = Shaders.Get("arenas/badger_wet", "unshaded,cull_disabled,shadows_disabled,depth_draw_never"), RenderPriority = 1 };
        _v.Put(new MeshInstance3D { Name = "Wet", Mesh = Sheet(at, on, size, index, tint), MaterialOverride = wet, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Air("DROP", 0xbfe0ef, drops, light: false, order: 2);
    }
}
