using Godot;

namespace Omnigrave.Arenas;

/// <summary>
/// Where walls, steps, barrels, stalls and low branches of the square are (tools/walls.py finds them in the arena's own shapes),
/// and how far each place on the ground is from the nearest of them, so that whoever walks can be kept clear of it.
/// </summary>
sealed class Walls
{
    const float Cell = .05f, X0 = -14.6f, Y0 = -12, Far = .8f;
    const int W = 584, H = 460;
    readonly float[] _far = new float[W * H];

    public Walls()
    {
        var bits = FileAccess.GetFileAsBytes("res://data/arenas/lanternwick/walls.bin");
        var solid = new bool[W * H];
        for (var i = 0; i < Math.Min(solid.Length, bits.Length * 8); i++) solid[i] = (bits[i >> 3] >> (i & 7) & 1) != 0;
        Spread(solid);
    }

    // How far to the nearest solid cell: first along the rows, then the best over the columns near by.
    void Spread(bool[] solid)
    {
        const int R = (int)(Far / Cell);
        var row = new int[W * H];
        for (var y = 0; y < H; y++)
        {
            var d = R; for (var x = 0; x < W; x++) row[y * W + x] = d = solid[y * W + x] ? 0 : Math.Min(R, d + 1);
            d = R; for (var x = W; x-- > 0;) { d = solid[y * W + x] ? 0 : Math.Min(R, d + 1); if (d < row[y * W + x]) row[y * W + x] = d; }
        }
        for (var x = 0; x < W; x++) for (var y = 0; y < H; y++)
        {
            var best = R * R;
            for (var j = -R; j <= R; j++) { if (y + j < 0 || y + j >= H || j * j >= best) continue; var d = row[(y + j) * W + x]; best = Math.Min(best, d * d + j * j); }
            _far[y * W + x] = MathF.Sqrt(best) * Cell;
        }
    }

    /// <summary>How far the nearest wall is, at most .8.</summary>
    public float Room(Vector2 p)
    {
        float x = (p.X - X0) / Cell - .5f, y = (p.Y - Y0) / Cell - .5f;
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y);
        if (i < 0 || j < 0 || i >= W - 1 || j >= H - 1) return Far;
        float u = x - i, v = y - j; var o = j * W + i;
        return Mathf.Lerp(Mathf.Lerp(_far[o], _far[o + 1], u), Mathf.Lerp(_far[o + W], _far[o + W + 1], u), v);
    }

    /// <summary>Which way and how far something of this radius has to move to be clear.</summary>
    public Vector2 Out(Vector2 p, float r)
    {
        var d = Room(p); if (d >= r) return default;
        const float E = Cell * 1.2f;
        var g = new Vector2(Room(p + new Vector2(E, 0)) - Room(p - new Vector2(E, 0)), Room(p + new Vector2(0, E)) - Room(p - new Vector2(0, E)));
        return g.LengthSquared() < 1e-8f ? default : g.Normalized() * (r - d);
    }
}
