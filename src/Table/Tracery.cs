using Godot;
using Omnigrave.Arenas;

namespace Omnigrave.Tables;

/// <summary>
/// The ornament round cards and places, in the arena's own hand (data/arenas/tracery.json: pen strokes as width, x, y, x, y ...). A corner is drawn from its tip at 0,0:
/// negative x and y run back along the two edges, positive ones lie outside. A side is measured in half the height of its card. A card's ornament is written when it has landed.
/// </summary>
public partial class Tracery : Node3D
{
    static J _all;
    readonly TableView _table;
    readonly ArenaView _arena;
    readonly ShaderMaterial _look = new() { Shader = Shaders.File("table/tracery") };
    readonly Dictionary<string, (MultiMeshInstance3D Node, List<(Transform3D At, Color C, float Began, Vector3 Said)> Put)> _parts = [];
    /// <summary>What is written, by card: its frame, and since when.</summary>
    readonly Dictionary<string, (Rect2 On, float Began)> _written = [];
    float _until;
    const float Writes = .55f;

    public Tracery() { _table = null!; _arena = null!; }
    public Tracery(TableView table, ArenaView arena)
    {
        (_table, _arena) = (table, arena);
        if (_all.None) _all = J.File("res://data/arenas/tracery.json");
        foreach (var part in "corner small side place".Split(' '))
        {
            var node = new MultiMeshInstance3D
            {
                Multimesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = Drawn(_all[arena.Data.Id][part]) },
                MaterialOverride = _look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, SortingOffset = -.9f, CustomAabb = new(new(-12, -8, -1), new(24, 16, 3))
            };
            AddChild(node);
            _parts[part] = (node, []);
        }
    }

    static ArrayMesh Drawn(J strokes)
    {
        var (at, ways, on, wide, index) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<Vector2>(), new List<int>());
        var lines = strokes.Select(s => s.Floats).ToList();
        static float Length(float[] s) { var l = 0f; for (var i = 3; i < s.Length; i += 2) l += MathF.Sqrt((s[i] - s[i - 2]) * (s[i] - s[i - 2]) + (s[i + 1] - s[i - 1]) * (s[i + 1] - s[i - 1])); return l; }
        float all = Math.Max(.001f, lines.Sum(Length)), gone = 0;
        foreach (var s in lines)
        {
            var n = (s.Length - 1) / 2;
            Vector2 P(int i) => new(s[1 + i * 2], s[2 + i * 2]);
            for (var i = 0; i < n; i++)
            {
                if (i > 0) gone += P(i).DistanceTo(P(i - 1));
                var way = (P(Math.Min(n - 1, i + 1)) - P(Math.Max(0, i - 1))).Normalized();
                foreach (var k in new[] { 1, -1 }) { at.Add(new(P(i).X, P(i).Y, 0)); on.Add(new(gone / all, k)); ways.Add(new(-way.Y, way.X, 0)); wide.Add(new(s[0] / 2, 0)); }
                if (i > 0) { var b = at.Count; index.AddRange([b - 4, b - 3, b - 2, b - 3, b - 1, b - 2]); }
            }
        }
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = at.ToArray(); a[(int)Mesh.ArrayType.Normal] = ways.ToArray(); a[(int)Mesh.ArrayType.TexUV] = on.ToArray(); a[(int)Mesh.ArrayType.TexUV2] = wide.ToArray(); a[(int)Mesh.ArrayType.Index] = index.ToArray();
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return m;
    }

    static float Clock => (float)(TableView.Now / 1000 % 100000);

    /// <summary>Writes round what lies on the table. `cards`: those with a place of their own there.</summary>
    public void Write(List<CardNode> cards, List<Slot> places, IReadOnlyList<ZoneName> names, IEnumerable<Vector3> said, bool still)
    {
        foreach (var p in _parts.Values) p.Put.Clear();
        _said = [.. cards.SelectMany(c => c.Said).Concat(said).Where(w => w.Z > 0)];
        var now = Clock;
        var seen = new HashSet<string>();
        var aspect = _table.Layout.Aspect;
        Rect2 Frame(CardNode c)
        {
            var b = c.Berth!;
            var (w, h) = (b.Size * aspect, b.Size);
            if (c.Piece.Turned) (w, h) = (h, w);
            return new(b.X - w / 2, b.Y - h / 2, w, h);
        }
        var frames = cards.Where(c => c.Piece.Host is null).ToDictionary(c => c.Key, Frame);
        // A card and what lies under it share one.
        foreach (var c in cards) if (c.Piece.Host is { } host && frames.TryGetValue(host, out var f)) frames[host] = f.Merge(Frame(c));
        foreach (var c in cards)
        {
            if (!frames.TryGetValue(c.Key, out var f)) continue;
            // A card in the air has none; what comes to lie elsewhere gets a new one there.
            if (c.Flying || !c.Visible || c.Later is not null && c.Piece.Count <= 1) { _written.Remove(c.Key); seen.Add(c.Key); _waits = true; continue; }
            seen.Add(c.Key);
            if (!_written.TryGetValue(c.Key, out var w) || w.On.GetCenter().DistanceTo(f.GetCenter()) > .02f || Math.Abs(w.On.Size.X - f.Size.X) > .02f) _written[c.Key] = w = (f, still ? -9 : now);
            if (now - w.Began < Writes) _until = Math.Max(_until, w.Began + Writes);
            var p = c.Piece;
            var tone = p.Defending || p.Hint || p.Attacking ? _arena.Accent : _arena.Line.A(.78f);
            var small = c.Berth!.Size < 1.3f;
            // Cards that lie close share the cloth between them.
            var room = frames.Where(o => o.Key != c.Key && o.Value.Position.Y < f.End.Y && o.Value.End.Y > f.Position.Y).Select(o => Math.Max(o.Value.Position.X - f.End.X, f.Position.X - o.Value.End.X)).DefaultIfEmpty(9).Min();
            if (room < .12f) continue;
            var (x, y, a, b) = (f.GetCenter().X, f.GetCenter().Y, f.Size.X / 2 + .05f, f.Size.Y / 2 + .05f);
            foreach (var sx in new[] { -1, 1 })
            {
                foreach (var sy in new[] { -1, 1 }) Put(small || room < .3f ? "small" : "corner", x + sx * a, y + sy * b, sx, sy, tone, w.Began);
                if (!small && room >= .3f) Put("side", x + sx * a, y, sx, b * sx, tone, w.Began);
            }
        }
        foreach (var key in _written.Keys.Except(seen).ToList()) _written.Remove(key);

        var quiet = _arena.Soft.A(.62f);
        foreach (var s in places)
        {
            var (w, h) = TableView.Drawn(s);
            var k = Math.Min(1, Math.Min(w, h) / 1.05f);
            foreach (var sx in new[] { -1, 1 }) foreach (var sy in new[] { -1, 1 })
            {
                var (x, y) = (s.X + sx * (w / 2 + .04f), s.Y + sy * (h / 2 + .04f));
                // Where a name stands the corner stays plain.
                if (s.Row && sx == -s.Side && sy == s.Side && names.Any(n => n.Zone == s.Zone && n.Side == s.Side)) continue;
                Put("place", x, y, sx * k, sy * k, quiet, -9);
            }
        }
        foreach (var (node, put) in _parts.Values)
        {
            var m = node.Multimesh;
            if (m.InstanceCount < put.Count) m.InstanceCount = put.Count + 16;
            m.VisibleInstanceCount = put.Count;
            for (var i = 0; i < put.Count; i++) { m.SetInstanceTransform(i, put[i].At); m.SetInstanceColor(i, put[i].C); m.SetInstanceCustomData(i, new(put[i].Began, put[i].Said.X, put[i].Said.Y, put[i].Said.Z)); }
        }
    }
    bool _waits;

    List<Vector3> _said = [];

    void Put(string part, float x, float y, float sx, float sy, Color c, float began)
    {
        // The words it could run into; it is left out behind them.
        var (cx, cy, rx, ry) = part == "side" ? (x, y, .16f, Math.Abs(sy) * .75f) : (x - sx * .2f, y - sy * .2f, .36f * Math.Abs(sx), .36f * Math.Abs(sy));
        var near = _said.Where(w => Math.Abs(w.X - cx) < w.Z + rx && Math.Abs(w.Y - cy) < .1f + ry).OrderBy(w => Math.Abs(w.Y - y)).FirstOrDefault();
        _parts[part].Put.Add((new(Basis.FromScale(new(sx, sy, 1)), new(x, y, part == "place" ? .0025f : .003f)), c, began, near));
    }

    /// <summary>True when a card has landed since and wants its ornament.</summary>
    public bool Tick(IEnumerable<CardNode> cards)
    {
        var now = Clock;
        if (now < _until + .1f) _look.SetShaderParameter("now", now);
        if (!_waits || !cards.Any(c => c.Berth is not null && !c.Flying && c.Visible && c.Piece.Host is null && !_written.ContainsKey(c.Key))) return false;
        _waits = false;
        return true;
    }
}
