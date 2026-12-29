using Godot;

namespace Omnigrave.Tables;

/// <summary>The lines drawn on the felt between cards: from what waits to resolve to each card it aims at, and from a card to the one it belongs to when it lies apart from it.</summary>
public partial class TableView
{
    const float Main = .038f, Thin = .022f, Draw = 420;
    sealed record Line(string From, string To, bool Arrow, bool Bright);
    List<Line> _lines = [];
    MeshInstance3D? _drawn;
    double _drawnFrom = -1;

    void Lines(Laid next)
    {
        var at = next.Pieces.Where(p => _cards.GetValueOrDefault(p.Key)?.Berth is not null).ToDictionary(p => p.Key);
        List<Line> now = [];
        foreach (var p in at.Values)
        {
            foreach (var to in p.Links) if (to != p.Key && at.ContainsKey(to) && !now.Any(l => l.From == p.Key && l.To == to)) now.Add(new(p.Key, to, true, p.Hint));
            // Cards that lie under their host need no line.
            if (p.Host is { } h && at.ContainsKey(h) && (_cards[p.Key].Rest.At - _cards[h].Rest.At).Length() > _cards[h].Rest.Size * .75f) now.Add(new(p.Key, h, false, p.Hint));
        }
        if (now.Count == 0 && _lines.Count == 0) return;
        var fresh = now.Any(l => !_lines.Any(o => o.From == l.From && o.To == l.To));
        _lines = now;
        _drawnFrom = fresh && !next.Fresh && Moving ? Now : Now - Draw;
        Draws();
    }

    /// <summary>Draws the lines as far as they have got. Called while they grow.</summary>
    void Draws()
    {
        if (_drawnFrom < 0) return;
        var k = (float)Math.Clamp((Now - _drawnFrom) / Draw, 0, 1);
        if (k >= 1) _drawnFrom = -1;
        if (_drawn is null)
        {
            _drawn = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, SortingOffset = -.8f, Position = new(0, 0, .0035f) };
            _drawn.MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
            AddChild(_drawn);
        }
        _drawn.Mesh = null;
        List<Vector3> v = []; List<Color> c = [];
        // From edge to edge, a little to the side, so that two cards that aim at each other show both.
        foreach (var l in _lines)
        {
            if (!_cards.TryGetValue(l.From, out var from) || !_cards.TryGetValue(l.To, out var to)) continue;
            Vector2 a = new(from.Rest.At.X, from.Rest.At.Y), b = new(to.Rest.At.X, to.Rest.At.Y), way = b - a;
            var far = way.Length();
            if (far < .01f) continue;
            way /= far;
            float Edge(CardNode n) { var (w, h) = n.Piece.Turned ? (1f, Layout.Aspect) : (Layout.Aspect, 1f); return Math.Min((n.Rest.Size * w / 2 + .1f) / Math.Max(.001f, Math.Abs(way.X)), (n.Rest.Size * h / 2 + .1f) / Math.Max(.001f, Math.Abs(way.Y))); }
            var side = new Vector2(-way.Y, way.X);
            float start = Edge(from), end = start + Math.Max(0, far - Edge(to) - start) * Ease(k);
            if (end - start < .02f) continue;
            var origin = a + (l.Arrow ? side * .078f * from.Piece.Side : default);
            Stroke(v, c, x => origin + way * x.X + side * x.Y, start, end, l.Arrow, (l.Arrow ? Arena.Accent : Arena.Line).A(l.Bright ? 1 : l.Arrow ? .75f : .85f));
        }
        if (v.Count == 0) return;
        var all = new Godot.Collections.Array(); all.Resize((int)Mesh.ArrayType.Max);
        all[(int)Mesh.ArrayType.Vertex] = v.ToArray(); all[(int)Mesh.ArrayType.Color] = c.ToArray();
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, all);
        _drawn.Mesh = m;
    }

    // An arrow starts as a hair, swells, leans a little to one side and ends in a head. A tie is an even line with a stud at each end.
    static void Stroke(List<Vector3> v, List<Color> c, Func<Vector2, Vector2> place, float from, float to, bool arrow, Color ink)
    {
        const float soft = .012f;
        const int steps = 14;
        var way = to - from;
        var head = arrow ? Math.Min(way, Main * 6) : 0;
        var neck = to - head * .8f;
        var bow = arrow ? Math.Min(.16f, way * .045f) : 0;
        void Tri(Vector2 p, float pa, Vector2 q, float qa, Vector2 r, float ra) { foreach (var (o, t) in new[] { (p, pa), (q, qa), (r, ra) }) { var at = place(o); v.Add(new(at.X, at.Y, 0)); c.Add(ink.A(ink.A * t)); } }
        void Quad(Vector2 p, float pa, Vector2 q, float qa, Vector2 r, float ra, Vector2 s, float sa) { Tri(p, pa, q, qa, r, ra); Tri(p, pa, r, ra, s, sa); }
        (float X, float Y, float W) At(float t) => (Mathf.Lerp(from, neck, t), -2 * t * (1 - t) * bow, arrow ? Main * (.5f * t + 1.1f * t * (1 - t)) + .004f : Thin / 2);
        for (var i = 0; i < steps; i++)
        {
            var (p, q) = (At(i / (float)steps), At((i + 1f) / steps));
            Quad(new(p.X, p.Y - p.W), 1, new(q.X, q.Y - q.W), 1, new(q.X, q.Y + q.W), 1, new(p.X, p.Y + p.W), 1);
            foreach (var s in new[] { -1, 1 }) Quad(new(p.X, p.Y + s * p.W), 1, new(q.X, q.Y + s * q.W), 1, new(q.X, q.Y + s * (q.W + soft)), 0, new(p.X, p.Y + s * (p.W + soft)), 0);
        }
        if (arrow)
        {
            var back = to - head * 1.15f;
            foreach (var s in new[] { -1, 1 })
            {
                Tri(new(neck, 0), 1, new(back, s * Main * 2.6f), 1, new(to, 0), 1);
                Quad(new(back, s * Main * 2.6f), 1, new(to, 0), 1, new(to + soft, s * soft), 0, new(back, s * (Main * 2.6f + soft)), 0);
            }
        }
        else foreach (var x in new[] { from, to }) { const float r = .06f; Quad(new(x - r, 0), 1, new(x, r), 1, new(x + r, 0), 1, new(x, -r), 1); }
    }
}
