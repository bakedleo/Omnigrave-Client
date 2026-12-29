using Godot;

namespace Omnigrave.Tables;

/// <summary>The solid things of a fight, built once: hammer, tankard, keg, ball, rock, moon. About one unit large, z up; the colour's alpha says how much a face glows by itself.</summary>
static class Shapes
{
    sealed class Build
    {
        readonly List<Vector3> _v = [], _n = []; readonly List<Color> _c = []; readonly List<int> _i = [];
        public Transform3D Put = Transform3D.Identity;
        int At(Vector3 p, Vector3 n, Color c) { _v.Add(Put * p); _n.Add((Put.Basis * n).Normalized()); _c.Add(c); return _v.Count - 1; }
        void Four(int a, int b, int c, int d) => _i.AddRange([a, c, b, a, d, c]);

        /// <summary>Turned on a lathe round z: a line of (radius, height); corners stay sharp where `sharp` says so.</summary>
        public Build Lathe((float R, float Z)[] line, int n, Func<float, float, Color> ink, Func<float, float>? dent = null)
        {
            for (var k = 0; k + 1 < line.Length; k++)
            {
                var (p, q) = (line[k], line[k + 1]);
                var flat = new Vector2(q.Z - p.Z, p.R - q.R).Normalized();
                int[] below = new int[n + 1], above = new int[n + 1];
                for (var i = 0; i <= n; i++)
                {
                    var a = MathF.Tau * i / n; float c = MathF.Cos(a), s = MathF.Sin(a), d = dent?.Invoke(i / (float)n) ?? 1;
                    var out_ = new Vector3(c * flat.X, s * flat.X, flat.Y);
                    below[i] = At(new(c * p.R * d, s * p.R * d, p.Z), out_, ink(i / (float)n, p.Z)); above[i] = At(new(c * q.R * d, s * q.R * d, q.Z), out_, ink(i / (float)n, q.Z));
                }
                for (var i = 0; i < n; i++) Four(below[i], below[i + 1], above[i + 1], above[i]);
            }
            return this;
        }
        /// <summary>A block with cut edges.</summary>
        public Build Block(Vector3 half, float cut, Color ink, Color? ends = null)
        {
            Vector3 h = half, g = half - Vector3.One * cut;
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color k)
            {
                var n = (b - a).Cross(d - a).Normalized(); if (n.Dot(a + b + c + d) < 0) { (b, d) = (d, b); n = -n; }
                Four(At(a, n, k), At(b, n, k), At(c, n, k), At(d, n, k));
            }
            foreach (var s in new[] { -1f, 1f })
            {
                Face(new(s * h.X, -g.Y, -g.Z), new(s * h.X, g.Y, -g.Z), new(s * h.X, g.Y, g.Z), new(s * h.X, -g.Y, g.Z), ink);
                Face(new(-g.X, s * h.Y, -g.Z), new(g.X, s * h.Y, -g.Z), new(g.X, s * h.Y, g.Z), new(-g.X, s * h.Y, g.Z), ink);
                Face(new(-g.X, -g.Y, s * h.Z), new(g.X, -g.Y, s * h.Z), new(g.X, g.Y, s * h.Z), new(-g.X, g.Y, s * h.Z), ends ?? ink);
                foreach (var r in new[] { -1f, 1f })
                {
                    var pale = ink.Lightened(.12f);
                    Face(new(s * h.X, r * g.Y, -g.Z), new(s * g.X, r * h.Y, -g.Z), new(s * g.X, r * h.Y, g.Z), new(s * h.X, r * g.Y, g.Z), pale);
                    Face(new(s * h.X, -g.Y, r * g.Z), new(s * g.X, -g.Y, r * h.Z), new(s * g.X, g.Y, r * h.Z), new(s * h.X, g.Y, r * g.Z), pale);
                    Face(new(-g.X, s * h.Y, r * g.Z), new(-g.X, s * g.Y, r * h.Z), new(g.X, s * g.Y, r * h.Z), new(g.X, s * h.Y, r * g.Z), pale);
                    foreach (var t in new[] { -1f, 1f }) { var (a, b, c) = (new Vector3(s * h.X, r * g.Y, t * g.Z), new Vector3(s * g.X, r * h.Y, t * g.Z), new Vector3(s * g.X, r * g.Y, t * h.Z)); Face(a, b, c, c, pale); }
                }
            }
            return this;
        }
        /// <summary>A bent sheet with sides that reach down to `foot`: a line of (x, z), drawn out along y.</summary>
        public Build Sheet((float X, float Z)[] line, float from, float to, float foot, Func<float, float, Color> ink, int m = 44)
        {
            var n = line.Length - 1; var all = new int[(n + 1) * (m + 1)];
            for (var i = 0; i <= n; i++) for (var j = 0; j <= m; j++)
            {
                var (p, q) = (line[Math.Max(0, i - 1)], line[Math.Min(n, i + 1)]); var norm = new Vector3(p.Z - q.Z, 0, q.X - p.X); if (norm.Z < 0) norm = -norm;
                var y = Mathf.Lerp(from, to, j / (float)m); all[i * (m + 1) + j] = At(new(line[i].X, y, line[i].Z), norm, ink(i / (float)n, y));
            }
            for (var i = 0; i < n; i++) for (var j = 0; j < m; j++) { var k = i * (m + 1) + j; Four(all[k], all[k + 1], all[k + m + 2], all[k + m + 1]); }
            var side = ink(1, to).Darkened(.15f);
            for (var i = 0; i < n; i++) foreach (var y in new[] { from, to })
            {
                var o = new Vector3(0, y - (from + to) / 2, 0); var (p, q) = (line[i], line[i + 1]);
                Four(At(new(p.X, y, foot), o, side), At(new(q.X, y, foot), o, side), At(new(q.X, y, q.Z), o, side), At(new(p.X, y, p.Z), o, side));
            }
            var e = line[n]; var x = new Vector3(e.X, 0, 0);
            Four(At(new(e.X, from, foot), x, side), At(new(e.X, to, foot), x, side), At(new(e.X, to, e.Z), x, side), At(new(e.X, from, e.Z), x, side));
            return this;
        }
        /// <summary>A bow of rope or iron from one angle to another, round y.</summary>
        public Build Bow(float r, float thick, float from, float to, Color ink, int n = 14, int m = 8)
        {
            var all = new int[(n + 1) * (m + 1)];
            for (var i = 0; i <= n; i++) for (var j = 0; j <= m; j++)
            {
                float a = Mathf.Lerp(from, to, i / (float)n), b = MathF.Tau * j / m;
                var way = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var out_ = way * MathF.Cos(b) + Vector3.Up * MathF.Sin(b);
                all[i * (m + 1) + j] = At(way * r + out_ * thick, out_, ink);
            }
            for (var i = 0; i < n; i++) for (var j = 0; j < m; j++) { var k = i * (m + 1) + j; Four(all[k], all[k + 1], all[k + m + 2], all[k + m + 1]); }
            return this;
        }
        /// <summary>A ball; `far` may push its skin in and out.</summary>
        public Build Ball(float r, Func<Vector3, Color> ink, Func<Vector3, float>? far = null, int n = 28)
        {
            var m = n / 2; var all = new int[(n + 1) * (m + 1)];
            Vector3 Skin(float a, float b) { var d = new Vector3(MathF.Cos(a) * MathF.Sin(b), MathF.Sin(a) * MathF.Sin(b), MathF.Cos(b)); return d * r * (far?.Invoke(d) ?? 1); }
            for (var i = 0; i <= n; i++) for (var j = 0; j <= m; j++)
            {
                float a = MathF.Tau * i / n, b = MathF.PI * Math.Clamp(j / (float)m, .001f, .999f);
                var p = Skin(a, b); var norm = far is null ? p.Normalized() : (Skin(a, b + .05f) - p).Cross(Skin(a + .05f, b) - p).Normalized(); if (norm.Dot(p) < 0) norm = -norm;
                all[i * (m + 1) + j] = At(p, norm, ink(p.Normalized()));
            }
            for (var i = 0; i < n; i++) for (var j = 0; j < m; j++) { var k = i * (m + 1) + j; Four(all[k], all[k + 1], all[k + m + 2], all[k + m + 1]); }
            return this;
        }
        public ArrayMesh Done()
        {
            var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
            a[(int)Mesh.ArrayType.Vertex] = _v.ToArray(); a[(int)Mesh.ArrayType.Normal] = _n.ToArray(); a[(int)Mesh.ArrayType.Color] = _c.ToArray(); a[(int)Mesh.ArrayType.Index] = _i.ToArray();
            var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); return mesh;
        }
    }

    static Color C(uint rgb, float glows = 0) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, glows);
    static readonly Dictionary<string, ArrayMesh> All = [];
    public static ArrayMesh Of(string name) => All.TryGetValue(name, out var had) ? had : All[name] = name switch { "hammer" => Hammer(), "tankard" => Tankard(), "keg" => Keg(), "rock" => Rock(), "book" => Book(), "moon" => new Build().Ball(1, _ => C(0xffffff, 1), null, 40).Done(), _ => new Build().Ball(1, _ => C(0x3c3e48)).Done() };

    // Its head hangs at the origin and strikes downwards; the shaft runs along x.
    static ArrayMesh Hammer()
    {
        var b = new Build();
        b.Block(new(.36f, .36f, .56f), .07f, C(0x5a5560));
        b.Put = new(Basis.Identity, new(0, 0, -.58f)); b.Block(new(.42f, .42f, .12f), .06f, C(0x77707c), C(0xff7a22, 1));
        b.Put = new(Basis.Identity, new(0, 0, .58f)); b.Block(new(.42f, .42f, .10f), .05f, C(0x77707c));
        // Signs that glow on its sides and on top.
        foreach (var s in new[] { -1f, 1f })
        {
            b.Put = new(new Basis(Vector3.Up, MathF.PI / 4), new(0, s * .35f, 0)); b.Block(new(.13f, .035f, .13f), .02f, C(0xff8a2a, 1));
            b.Put = new(new Basis(Vector3.Right, MathF.PI / 4), new(-.35f, 0, 0)); b.Block(new(.035f, .13f, .13f), .02f, C(0xff8a2a, 1));
        }
        b.Put = new(new Basis(Vector3.Back, MathF.PI / 4), new(0, 0, .68f)); b.Block(new(.15f, .15f, .03f), .015f, C(0xff8a2a, 1));
        var along = new Basis(Vector3.Up, MathF.PI / 2);
        b.Put = new(along, Vector3.Zero);
        b.Lathe([(.115f, .30f), (.105f, 1.0f), (.12f, 1.5f), (.125f, 2.15f), (0, 2.15f)], 14, (u, z) => ((int)MathF.Floor(z * 9 + u * 2) & 1) == 0 ? C(0x7a4a2a) : C(0x5f3820));
        b.Lathe([(.15f, .34f), (.16f, .40f), (.16f, .50f), (.15f, .56f)], 14, (_, _) => C(0xb98a4a));
        b.Lathe([(.11f, 2.1f), (.17f, 2.15f), (.17f, 2.27f), (0, 2.33f)], 14, (_, _) => C(0xb98a4a));
        return b.Done();
    }

    static Color Stave(float u, int n, uint a, uint b) => u * n % 1 is < .12f or > .96f ? C(0x4a2a18) : ((int)(u * n) % 3) switch { 0 => C(a), 1 => C(b), _ => C(a).Lerp(C(b), .5f) };
    static ArrayMesh Tankard()
    {
        var b = new Build();
        const int n = 36;
        // Staves: each a little rounder than the hoop.
        float Round(float u) { var f = u * 12 % 1; return 1 - .035f * MathF.Pow(Math.Abs(f - .5f) * 2, 6); }
        b.Lathe([(0, 0), (.40f, 0), (.43f, .04f), (.41f, .45f), (.37f, .92f), (.33f, .92f), (.33f, .80f), (0, .80f)], 96, (u, _) => Stave(u, 12, 0x8a5230, 0xa3663a), Round);
        foreach (var (z, r) in new[] { (.13f, .435f), (.74f, .405f) }) b.Lathe([(r - .03f, z - .055f), (r + .012f, z - .05f), (r + .012f, z + .05f), (r - .03f, z + .055f)], n, (_, _) => C(0xd9b266));
        b.Put = new(Basis.Identity, new(.42f, 0, .46f)); b.Bow(.25f, .062f, -1.75f, 1.75f, C(0x8a4f26));
        // Foam.
        var pick = new Random(3);
        for (var i = 0; i < 9; i++)
        {
            float a = i * MathF.Tau / 8, r = i == 8 ? 0 : .24f;
            b.Put = new(Basis.Identity, new(MathF.Cos(a) * r, MathF.Sin(a) * r, .93f + (i == 8 ? .10f : .03f * pick.NextSingle()))); b.Ball(.17f + .05f * pick.NextSingle(), _ => C(0xfff6e0, .25f), null, 14);
        }
        b.Put = new(Basis.Identity, new(-.36f, -.16f, .74f)); b.Ball(.085f, _ => C(0xfff6e0, .25f), null, 10);
        b.Put = new(new Basis(Vector3.Right, Vector3.Up, new Vector3(0, 0, 1.9f)), new(-.37f, -.15f, .62f)); b.Ball(.06f, _ => C(0xfff6e0, .25f), null, 10);
        return b.Done();
    }

    // Lies open, its pages up; lines of gold and a sign that glows.
    static ArrayMesh Book()
    {
        var b = new Build();
        foreach (var s in new[] { -1f, 1f })
        {
            var lean = new Basis(Vector3.Up, -s * .16f);
            b.Put = new(lean, new(s * .34f, 0, -.02f)); b.Block(new(.35f, .47f, .025f), .015f, C(0x4a2f7c));
            foreach (var y in new[] { -1f, 1f }) { b.Put = new(lean, new(s * .62f, y * .41f, .025f)); b.Block(new(.075f, .065f, .034f), .015f, C(0xe0b860)); }
            // Pages that rise from the spine and fall to the edge.
            b.Put = Transform3D.Identity;
            var line = new (float X, float Z)[13];
            for (var i = 0; i <= 12; i++) { var k = i / 12f; line[i] = (s * .62f * k, .02f + .13f * MathF.Sin(MathF.Min(1, k * 2.6f) * MathF.PI / 2) - .01f * k + .02f * MathF.Sin(k * 5)); }
            b.Sheet(line, -.42f, .42f, .015f, (k, y) => k > .12f && k < .86f && Math.Abs(y) < .34f && Math.Abs(y * 22 % 2) < .8f ? C(0x8a6fb0) : C(0xdccaa2));
        }
        b.Put = new(Basis.Identity, new(0, 0, -.03f)); b.Block(new(.06f, .47f, .03f), .015f, C(0x3a2464));
        return b.Done();
    }

    static ArrayMesh Keg()
    {
        var b = new Build();
        float Round(float u) { var f = u * 14 % 1; return 1 - .03f * MathF.Pow(Math.Abs(f - .5f) * 2, 6); }
        b.Lathe([(0, -.62f), (.40f, -.62f), (.40f, -.68f), (.44f, -.68f), (.53f, -.32f), (.56f, 0), (.53f, .32f), (.44f, .68f), (.40f, .68f), (.40f, .62f), (0, .62f)], 112, (u, z) => Stave(u, 14, 0x8a5230, 0xa3663a), Round);
        foreach (var (z, r) in new[] { (-.55f, .485f), (-.25f, .548f), (.25f, .548f), (.55f, .485f) }) b.Lathe([(r - .02f, z - .06f), (r + .015f, z - .05f), (r + .015f, z + .05f), (r - .02f, z + .06f)], 42, (_, _) => C(0x77716c));
        return b.Done();
    }

    // Broken stone with fire in its dents.
    static ArrayMesh Rock() => new Build().Ball(1, d => Dent(d) < .86f ? C(0xff7a2a, 1) : C(0x57474a), d => Dent(d), 24).Done();
    static float Dent(Vector3 d) => .92f + .13f * MathF.Sin(d.X * 5.1f + 1) * MathF.Sin(d.Y * 4.3f + 2) + .10f * MathF.Sin(d.Z * 6.7f + d.X * 3) + .05f * MathF.Sin(d.Y * 13 + d.Z * 9);
}
