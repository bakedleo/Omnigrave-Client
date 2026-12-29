using Godot;

namespace Omnigrave.Arenas;

/// <summary>Small things built from flat faces: boats, birds, ships. Their shaders take the way a face looks from the picture itself, so there are no normals.
/// Colours are roots; their alpha says what a face is (0 plain, more: it shines by itself, see each shader).</summary>
sealed class Carving
{
    readonly List<Vector3> _at = [];
    readonly List<Color> _tint = [];
    public Transform3D Where = Transform3D.Identity;

    public static Color Tone(int hex, float what = 0) => new((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f, what);

    public Carving Face(Color c, params ReadOnlySpan<Vector3> p)
    {
        for (var i = 2; i < p.Length; i++) { _at.Add(Where * p[0]); _at.Add(Where * p[i - 1]); _at.Add(Where * p[i]); _tint.Add(c); _tint.Add(c); _tint.Add(c); }
        return this;
    }

    /// <summary>A box about `mid`; `far` shrinks its +x end.</summary>
    public Carving Box(Color c, Vector3 mid, Vector3 size, float far = 1)
    {
        var h = size / 2;
        Vector3 P(int x, int y, int z) => mid + new Vector3(x * h.X, y * h.Y * (x > 0 ? far : 1), z * h.Z * (x > 0 ? far : 1));
        Face(c, P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1));
        Face(c, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));
        Face(c, P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1));
        Face(c, P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1));
        Face(c, P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1));
        return Face(c, P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1));
    }

    /// <summary>A turned shape along x: (x, radius) pairs.</summary>
    public Carving Turned(Color c, int n, params ReadOnlySpan<Vector2> line)
    {
        for (var j = 1; j < line.Length; j++) for (var i = 0; i < n; i++)
        {
            float a = i * MathF.Tau / n, b = (i + 1) * MathF.Tau / n;
            Vector3 P(Vector2 q, float w) => new(q.X, MathF.Cos(w) * q.Y, MathF.Sin(w) * q.Y);
            Face(c, P(line[j - 1], a), P(line[j - 1], b), P(line[j], b), P(line[j], a));
        }
        return this;
    }

    public ArrayMesh Mesh()
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = _at.ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Color] = _tint.ToArray();
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
        return m;
    }
}
