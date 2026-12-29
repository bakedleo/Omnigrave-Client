using System.Runtime.InteropServices;
using Godot;

namespace Omnigrave.Arenas;

/// <summary>What Pearlwater and Corsair share: pictures of noise that shaders read instead of working it out, and helpers for meshes and swarms.</summary>
static class Tide
{
    const int Cells = 16, Size = 256;
    static ImageTexture? _noise, _cells;

    /// <summary>Four smooth noises that repeat every 16 cells (shaders/arenas/tide.gdshaderinc).</summary>
    public static ImageTexture Noise => _noise ??= Paint((x, y) => new(Smooth(x, y, 1), Smooth(x, y, 2), Smooth(x, y, 3), Smooth(x, y, 4)));
    /// <summary>Drifting cells: the walls between them, how far the nearest middle is, and the slope of small ripples.</summary>
    public static ImageTexture Walls => _cells ??= Paint((x, y) =>
    {
        float a = 9, b = 9;
        int i = (int)x, j = (int)y;
        for (var u = -1; u < 2; u++) for (var v = -1; v < 2; v++)
        {
            float dx = i + u + .15f + .7f * Hash(i + u, j + v, 5) - x, dy = j + v + .15f + .7f * Hash(i + u, j + v, 6) - y, d = MathF.Sqrt(dx * dx + dy * dy);
            if (d < a) { b = a; a = d; } else if (d < b) b = d;
        }
        const float E = .05f;
        float H(float p, float q) => Smooth(p, q, 7) + .5f * Smooth(p * 2, q * 2, 8, 2) + .25f * Smooth(p * 4, q * 4, 9, 4);
        return new(b - a, a, (H(x + E, y) - H(x - E, y)) / (2 * E), (H(x, y + E) - H(x, y - E)) / (2 * E));
    });

    static float Hash(int x, int y, int seed, int many = 1)
    {
        var n = Cells * many;
        x = (x % n + n) % n; y = (y % n + n) % n;
        var h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
        h = (h ^ (h >> 13)) * 1274126177; h ^= h >> 16;
        return (h & 0xffffff) / 16777215f;
    }

    static float Smooth(float x, float y, int seed, int many = 1)
    {
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y);
        float u = x - i, v = y - j;
        u = u * u * u * (u * (u * 6 - 15) + 10); v = v * v * v * (v * (v * 6 - 15) + 10);
        return Mathf.Lerp(Mathf.Lerp(Hash(i, j, seed, many), Hash(i + 1, j, seed, many), u), Mathf.Lerp(Hash(i, j + 1, seed, many), Hash(i + 1, j + 1, seed, many), u), v);
    }

    static ImageTexture Paint(Func<float, float, Color> at)
    {
        var to = new Half[Size * Size * 4];
        Parallel.For(0, Size, y =>
        {
            for (var x = 0; x < Size; x++)
            {
                var c = at((x + .5f) * Cells / Size, (y + .5f) * Cells / Size);
                var o = (y * Size + x) * 4;
                (to[o], to[o + 1], to[o + 2], to[o + 3]) = ((Half)c.R, (Half)c.G, (Half)c.B, (Half)c.A);
            }
        });
        var m = Image.CreateFromData(Size, Size, false, Image.Format.Rgbah, MemoryMarshal.AsBytes<Half>(to).ToArray());
        m.GenerateMipmaps();
        return ImageTexture.CreateFromImage(m);
    }

    /// <summary>A material from shaders/arenas/NAME.gdshader with both pictures.</summary>
    public static ShaderMaterial Material(string name, int order = 0)
    {
        var m = new ShaderMaterial { Shader = Shaders.File("arenas/" + name), RenderPriority = order };
        Wet(m);
        return m;
    }

    public static void Wet(ShaderMaterial m) { m.SetShaderParameter("tide_noise", Noise); m.SetShaderParameter("tide_cells", Walls); }

    /// <summary>Gives the pictures and other values to what the data built with a surface of ours.</summary>
    public static void Dress(Node scenery, Action<ShaderMaterial> more)
    {
        foreach (var n in scenery.GetChildren())
        {
            var mesh = n is MeshInstance3D o ? o.Mesh : n is MultiMeshInstance3D m ? m.Multimesh.Mesh : null;
            if (mesh is ArrayMesh a && a.GetSurfaceCount() > 0 && a.SurfaceGetMaterial(0) is ShaderMaterial s && s.Shader.Code.Contains("arenas/")) { Wet(s); more(s); }
        }
    }

    /// <summary>Medium has a small picture of the shadows: a wider edge hides its steps.</summary>
    public static void Soften(Node scenery, int quality)
    {
        if (quality == 1) foreach (var sun in scenery.GetChildren().OfType<DirectionalLight3D>()) 
        {
            // The table's own shadow lies near the eye on a phone: finer there, none far off.
            sun.ShadowBlur = 4; sun.DirectionalShadowMaxDistance = 44; sun.DirectionalShadowSplit1 = .5f; sun.DirectionalShadowBlendSplits = false;
        }
    }

    /// <summary>The first part of the data with this name.</summary>
    public static J Part(ArenaView v, string name, int skip = 0) => v.Data.Info["parts"].Where(p => p["name"].Str == name).Skip(skip).First();
    public static MeshData Shape(ArenaView v, string name, int skip = 0) { var p = Part(v, name, skip); return v.Data.Meshes[p[v.Quality < 2 && p.Has("low") ? "low" : "mesh"].Int]; }

    public static ArrayMesh Mesh(MeshData g, Color[]? tint = null) => Mesh(g.At, g.Way, g.Index, g.On, tint: tint);

    public static ArrayMesh Mesh(Vector3[] at, Vector3[]? way, int[] index, Vector2[]? on = null, Vector2[]? more = null, Color[]? tint = null)
    {
        var a = new Godot.Collections.Array();
        a.Resize((int)Godot.Mesh.ArrayType.Max);
        a[(int)Godot.Mesh.ArrayType.Vertex] = at;
        if (way is not null) a[(int)Godot.Mesh.ArrayType.Normal] = way;
        if (on is not null) a[(int)Godot.Mesh.ArrayType.TexUV] = on;
        if (more is not null) a[(int)Godot.Mesh.ArrayType.TexUV2] = more;
        if (tint is not null) a[(int)Godot.Mesh.ArrayType.Color] = tint;
        a[(int)Godot.Mesh.ArrayType.Index] = index;
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, a);
        return m;
    }

    /// <summary>Smooth ways from the shape itself.</summary>
    public static Vector3[] Ways(Vector3[] at, int[] index)
    {
        var way = new Vector3[at.Length];
        for (var i = 0; i + 2 < index.Length; i += 3)
        {
            Vector3 a = at[index[i]], b = at[index[i + 1]], c = at[index[i + 2]], n = (c - a).Cross(b - a);
            way[index[i]] += n; way[index[i + 1]] += n; way[index[i + 2]] += n;
        }
        for (var i = 0; i < way.Length; i++) way[i] = way[i].LengthSquared() > 0 ? way[i].Normalized() : Vector3.Back;
        return way;
    }

    /// <summary>One draw for many. Each has a place (or anything else a shader reads from the last column), a colour and four numbers.</summary>
    public static MultiMeshInstance3D Swarm(Mesh mesh, Material look, IReadOnlyList<(Vector3 At, float Size, Color Tint, Color Own)> all, float reach = 400)
    {
        var to = new float[all.Count * 20];
        for (var i = 0; i < all.Count; i++)
        {
            var (at, s, t, o) = all[i];
            ReadOnlySpan<float> row = [s, 0, 0, at.X, 0, s, 0, at.Y, 0, 0, s, at.Z, t.R, t.G, t.B, t.A, o.R, o.G, o.B, o.A];
            row.CopyTo(to.AsSpan(i * 20));
        }
        return new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = all.Count, Buffer = to },
            MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new(-reach, -reach, -reach), Vector3.One * reach * 2)
        };
    }

    public static MeshInstance3D One(Mesh mesh, Material look, float reach = 0)
    {
        var o = new MeshInstance3D { Mesh = mesh, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        if (reach > 0) o.CustomAabb = new Aabb(new(-reach, -reach, -reach), Vector3.One * reach * 2);
        return o;
    }

    /// <summary>0xrrggbb as light.</summary>
    public static Vector3 C(uint c) { var k = L(c); return new(k.R, k.G, k.B); }
    public static Color L(uint c) => Color.Color8((byte)(c >> 16), (byte)(c >> 8), (byte)c).SrgbToLinear();
}
