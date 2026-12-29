using Godot;

namespace Omnigrave.Arenas;

/// <summary>
/// The lie of the land of an open place, from place.json and shore.webp beside its arena.json: where its lake is, how far every point of it is from
/// the shore, and what falls into it. A miniature has its own, in the measures of the full place, drawn `scale` times as big.
/// </summary>
sealed class Site
{
    public readonly J Info;
    public readonly float Scale;
    readonly ArenaView _v;
    readonly Node3D _root;
    readonly ImageTexture? _shore;

    public Site(ArenaView v)
    {
        _v = v;
        var dir = $"res://data/arenas/{v.Data.Id}/{(v.Data.Mini ? "mini/" : "")}";
        Info = J.File(dir + "place.json");
        Scale = Info["scale"].F;
        _root = v.Put(new Node3D { Transform = new Transform3D(Basis.FromScale(Vector3.One * Scale), new Vector3(0, 0, Info["lift"].F)) });
        using var m = new Image();
        if (m.LoadWebpFromBuffer(FileAccess.GetFileAsBytes(dir + "shore.webp")) == Error.Ok) { m.Convert(Image.Format.R8); _shore = ImageTexture.CreateFromImage(m); }
    }

    /// <summary>A node in the place's own measures.</summary>
    public T Put<T>(T node) where T : Node { _root.AddChild(node); if (node is GeometryInstance3D g) g.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; return node; }

    public static Vector3 V(J v) => new(v[0].F, v[1].F, v[2].F);

    /// <summary>The lake's surface. The material gets `shore`, `lake` (middle, half its width) and `feet` (each fall: x, y, reach).</summary>
    public MeshInstance3D Lake(ShaderMaterial m)
    {
        const int N = 64;
        J w = Info["water"];
        float x = w["mid"][0].F, y = w["mid"][1].F, r = w["size"].F, z = w["level"].F;
        var at = new Vector3[N + 1]; var index = new int[N * 3];
        at[N] = new(x, y, z);
        for (var i = 0; i < N; i++)
        {
            at[i] = new(x + MathF.Cos(i * MathF.Tau / N) * r, y + MathF.Sin(i * MathF.Tau / N) * r, z);
            (index[i * 3], index[i * 3 + 1], index[i * 3 + 2]) = (N, (i + 1) % N, i);
        }
        if (_shore is not null) m.SetShaderParameter("shore", _shore);
        m.SetShaderParameter("lake", new Vector3(x, y, r));
        var feet = new Vector3[2];
        var falls = Info["falls"].ToList();
        for (var i = 0; i < 2; i++)
        {
            var f = falls[i]; var turn = f["turn"].F; var wide = f["wide"].F;
            // The water comes down some way out from the rock.
            var out_ = f["high"].F * .1f + 2;
            feet[i] = new(f["at"][0].F + MathF.Sin(turn) * out_, f["at"][1].F - MathF.Cos(turn) * out_, wide);
        }
        m.SetShaderParameter("feet", feet);
        return Put(new MeshInstance3D { Mesh = Made(at, null, null, index), MaterialOverride = m });
    }

    /// <summary>All falls as one shape. UV runs across and up, UV2 is the size of each.</summary>
    public MeshInstance3D Falls(ShaderMaterial m)
    {
        const int A = 12, B = 24;
        var at = new List<Vector3>(); var on = new List<Vector2>(); var size = new List<Vector2>(); var index = new List<int>();
        foreach (var f in Info["falls"])
        {
            float w = f["wide"].F, h = f["high"].F;
            var t = new Transform3D(new Basis(new Vector3(0, 0, 1), f["turn"].F), V(f["at"]));
            var first = at.Count;
            // How far behind it the rock lies, in rows from the foot to the lip: up there it runs down the rock, then it falls free.
            var rock = f["rock"].Select(r => r.Floats).ToArray();
            float Rock(float u, float v)
            {
                if (rock.Length == 0) return 0;
                float y = v * (rock.Length - 1), x = (u + .5f) * (rock[0].Length - 1);
                int r = Math.Min((int)y, rock.Length - 2), c = Math.Min((int)x, rock[0].Length - 2);
                return Mathf.Lerp(Mathf.Lerp(rock[r][c], rock[r][c + 1], x - c), Mathf.Lerp(rock[r + 1][c], rock[r + 1][c + 1], x - c), y - r);
            }
            for (var j = 0; j <= B; j++) for (var i = 0; i <= A; i++)
            {
                float u = i / (float)A - .5f, v = j / (float)B, k = 1 - v;
                // It leaves the lip level, then drops in an arc, and widens on its way.
                float edge = rock.Length > 0 ? .14f : .07f, lip = Math.Max(0, v - 1 + edge) / edge;
                var free = -h * .1f * MathF.Sqrt(k) + u * u * w * .25f;
                var back = rock.Length == 0 ? free + lip * lip * h * .12f : Mathf.Lerp(free, Rock(u, v), Mathf.SmoothStep(.1f, .85f, v)) + lip * lip * 14;
                at.Add(t * new Vector3(u * w * (1 + .16f * k), back, v * h - lip * lip * h * .02f - MathF.Abs(u) * lip * w * .12f));
                on.Add(new(u + .5f, v)); size.Add(new(w, h));
            }
            for (var j = 0; j < B; j++) for (var i = 0; i < A; i++) { var a = first + j * (A + 1) + i; index.AddRange([a, a + A + 1, a + 1, a + 1, a + A + 1, a + A + 2]); }
        }
        return Put(new MeshInstance3D { Mesh = Made([.. at], [.. on], [.. size], [.. index]), MaterialOverride = m });
    }

    public static ArrayMesh Made(Vector3[] at, Vector2[]? on, Vector2[]? more, int[] index)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = at;
        if (on is not null) arrays[(int)Mesh.ArrayType.TexUV] = on;
        if (more is not null) arrays[(int)Mesh.ArrayType.TexUV2] = more;
        arrays[(int)Mesh.ArrayType.Index] = index;
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return m;
    }

    /// <summary>
    /// Many small upright pictures drawn by a shader of their own: each has a place, and four numbers the shader reads as INSTANCE_CUSTOM.
    /// </summary>
    public MultiMeshInstance3D Specks(ShaderMaterial m, IReadOnlyList<(Vector3 At, Vector4 More)> list, int order = 3)
    {
        var to = new float[list.Count * 16];
        for (var i = 0; i < list.Count; i++)
        {
            var (at, k) = list[i];
            ReadOnlySpan<float> row = [1, 0, 0, at.X, 0, 1, 0, at.Y, 0, 0, 1, at.Z, k.X, k.Y, k.Z, k.W];
            row.CopyTo(to.AsSpan(i * 16));
        }
        m.RenderPriority = order;
        return Put(new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh(), InstanceCount = list.Count, Buffer = to },
            MaterialOverride = m, ExtraCullMargin = 60
        });
    }

    /// <summary>The colours of the arena's sky, for water that mirrors it.</summary>
    public void Heaven(ShaderMaterial m)
    {
        foreach (var x in _v.Data.Info["materials"]) if (x["shader"].Str == "sky") { ArenaBuilder.Heaven(m, x); return; }
    }
}
