using Godot;

namespace Omnigrave.Tables;

/// <summary>The hand that draws: sparks, signs on the cloth, ribbons, light on cards. What happens is told in Events.cs.</summary>
public partial class Effects
{
    // ---- the pools ----
    Pool? _sparks, _signs, _over, _ribbons, _curtains;
    int _made = -1;
    IEnumerable<Pool> Pools => _sparks is null ? [] : [_sparks, _signs!, _over!, _ribbons!, _curtains!, _marks!, _arms!, _swells!];

    void Make()
    {
        if (_sparks is not null) { Clear(); foreach (var p in Pools) p.Node.QueueFree(); }
        _made = Quality;
        var square = new QuadMesh { Size = Vector2.One };
        // On the cloth, under the words that stand there; then what stands over the cards.
        _signs = new(Root, "sign", square, _made == 0 ? 12 : 32, -1);
        _over = new(Root, "sign", square, _made == 0 ? 6 : 24, 4);
        _marks = new(Root, "battle", square, _made == 0 ? 4 : 10, -1);
        _arms = new(Root, "battle", square, _made == 0 ? 4 : 16, 5);
        _swells = new(Root, "swell", Net(_made < 2 ? 40 : 72, _made < 2 ? 10 : 20), _made == 0 ? 3 : 6, 4);
        _curtains = new(Root, "curtain", Pipe(), 4, 4);
        _ribbons = new(Root, "ribbon", Strip(_made == 0 ? 16 : 36), 12, 5);
        _sparks = new(Root, "spark", square, _made switch { 0 => 150, 1 => 520, 2 => 1100, _ => 2000 }, 6);
    }

    /// <summary>Draws one of everything out of sight, so that the first real one doesn't wait for its shader.</summary>
    void Warm()
    {
        Wake();
        foreach (var p in Pools) p.Show(_now + .2f);
        if (_made == 0) return;
        var card = Table.Sheet;
        foreach (var (shader, mesh) in new[] { ("veil", (Mesh)card), ("ghost", card), ("shards", Broken(Table.Layout.Aspect)), ("lens", new QuadMesh()), ("solid", Shapes.Of("ball")) })
        {
            var look = new ShaderMaterial { Shader = Shaders.File("table/effects/" + shader) };
            look.SetShaderParameter("life", 1000f);
            var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = look, Scale = Vector3.One * .01f, Position = new(0, 0, -.3f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            Root.AddChild(node);
            _things.Add(new(node, look, _now + .2f, node.QueueFree));
        }
    }

    // A net of points the shader bends into waves and crowns. Its rows (m) come in tens: a wave turns over at .6 of its height, and a row has to lie there.
    static ArrayMesh Net(int n, int m)
    {
        var (v, uv, ix) = (new Vector3[(n + 1) * (m + 1)], new Vector2[(n + 1) * (m + 1)], new List<int>());
        for (var i = 0; i <= n; i++) for (var j = 0; j <= m; j++) { var k = i * (m + 1) + j; uv[k] = new(i / (float)n, j / (float)m); v[k] = new(uv[k].X, uv[k].Y, 0); }
        for (var i = 0; i < n; i++) for (var j = 0; j < m; j++) { var k = i * (m + 1) + j; ix.AddRange([k, k + m + 1, k + 1, k + 1, k + m + 1, k + m + 2]); }
        return Mesh_(v, uv, [.. ix]);
    }

    static ArrayMesh Strip(int n)
    {
        var (v, uv, ix) = (new Vector3[(n + 1) * 2], new Vector2[(n + 1) * 2], new List<int>());
        for (var i = 0; i <= n; i++) for (var j = 0; j < 2; j++) { v[i * 2 + j] = new(i / (float)n, j, 0); uv[i * 2 + j] = new(i / (float)n, j); }
        for (var i = 0; i < n; i++) ix.AddRange([i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 1, i * 2 + 3, i * 2 + 2]);
        return Mesh_(v, uv, [.. ix]);
    }

    // An open pipe of radius and height 1 round z.
    static ArrayMesh Pipe()
    {
        const int n = 32;
        var (v, uv, ix) = (new Vector3[(n + 1) * 2], new Vector2[(n + 1) * 2], new List<int>());
        for (var i = 0; i <= n; i++) for (var j = 0; j < 2; j++) { var a = MathF.Tau * i / n; v[i * 2 + j] = new(MathF.Cos(a), MathF.Sin(a), j); uv[i * 2 + j] = new(i / (float)n, 1 - j); }
        for (var i = 0; i < n; i++) ix.AddRange([i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 1, i * 2 + 3, i * 2 + 2]);
        return Mesh_(v, uv, [.. ix]);
    }

    static ArrayMesh Mesh_(Vector3[] v, Vector2[] uv, int[] ix)
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = v; a[(int)Mesh.ArrayType.TexUV] = uv; a[(int)Mesh.ArrayType.Index] = ix;
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return m;
    }

    // ---- sparks ----
    static readonly Random Chance = new();
    static float Any(float a, float b) => a + (b - a) * Chance.NextSingle();
    static float Turned() => Chance.NextSingle() * MathF.Tau;
    /// <summary>How many of something: by quality, and fewer each when a lot happens at once.</summary>
    int Count(float n) => (int)MathF.Ceiling(n * (_made switch { 0 => .22f, 1 => .6f, 2 => 1, _ => 1.6f }) / MathF.Sqrt(Math.Max(1, _crowd)));

    /// <summary>One thrown thing. `light` 1 shines, 0 is solid. `longer` draws it out along its way.</summary>
    void Spark(Bit bit, Vector3 at, Vector3 speed, Color tint, float size, float life, float pull = 0, float drag = 1.2f, float light = 1, float longer = 0, float after = 0) =>
        _sparks!.Add(speed, new(size, longer, Any(-4, 4)), new(pull, drag, 0), at, tint, _now + after, life, (int)bit + Math.Clamp(light, 0, 1) * .83f, Chance.NextSingle());
    /// <summary>One that gathers in a spiral at `to`.</summary>
    void Gather(Bit bit, Vector3 at, Vector3 to, Color tint, float size, float life, float turn, float light = 1, float longer = 0, float after = 0) =>
        _sparks!.Add(to - at, new(size, longer, 0), new(turn, 1, 1), at, tint, _now + after, life, (int)bit + Math.Clamp(light, 0, 1) * .83f, Chance.NextSingle());
    /// <summary>One that travels to `to` over a bow.</summary>
    void Send(Bit bit, Vector3 at, Vector3 to, Color tint, float size, float life, float high, float beside, float after = 0, float longer = .25f) =>
        _sparks!.Add(to - at, new(size, longer, 0), new(high, beside, 2), at, tint, _now + after, life, (int)bit + .83f, Chance.NextSingle());

    /// <summary>How a shape shines by itself: petals, splinters and coins are solid.</summary>
    static float Shine(Bit b) => b switch { Bit.Petal or Bit.Leaf or Bit.Coin or Bit.Smoke or Bit.Page or Bit.Ball or Bit.Fire => 0, Bit.Splinter => .35f, Bit.Bubble or Bit.Drop => .55f, _ => 1 };
    static float Large(Bit b) => b switch { Bit.Star => .34f, Bit.Smoke => .7f, Bit.Leaf or Bit.Petal => .24f, Bit.Splinter => .16f, Bit.Drop => .15f, Bit.Bubble => .2f, Bit.Crystal => .26f, Bit.Page => .34f, Bit.Fire => 1, Bit.Ball => .5f, Bit.Streak => .10f, _ => .2f };
    static float Long(Bit b) => b switch { Bit.Streak => .55f, Bit.Drop => .12f, _ => 0 };

    // ---- places ----
    /// <summary>Where a card lies and how large it is: half its width and height as it is turned.</summary>
    readonly record struct Place_(Vector3 At, float W, float H, float Size)
    {
        /// <summary>A point of the outline, and the way out from there.</summary>
        public (Vector3 At, Vector3 Out) Rim()
        {
            var a = Turned();
            float c = MathF.Cos(a), s = MathF.Sin(a), k = 1 / Math.Max(Math.Abs(c) / W, Math.Abs(s) / H);
            return (At + new Vector3(c * k, s * k, .03f), new(c, s, 0));
        }
        public Vector3 Face() => At + new Vector3(Any(-W, W), Any(-H, H), .06f);
    }
    Place_ Lies(CardNode c, bool rests = true)
    {
        var p = rests && c.Rest.Size > 0 ? c.Rest : c.Now;
        var x = p.Turn * Vector3.Right;
        float w = p.Size * Table.Layout.Aspect / 2, h = p.Size / 2, k = Math.Abs(x.X);
        return new(p.At + (rests ? default : c.Push), Mathf.Lerp(h, w, k), Mathf.Lerp(w, h, k), p.Size);
    }
    /// <summary>The player's edge of the table.</summary>
    Vector3 Edge(int side) => new(0, side >= 0 ? -(Table.Eye.Box is { } b ? Math.Min(4.6f, -b.Z - .3f) : 4.55f) : Table.Eye.Box is { } f ? Math.Min(4.6f, f.Y) : 4.55f, 0);
    float Wide => Table.Eye.Box is { } b ? Math.Min(8, b.X) : 7.6f;
    /// <summary>1 seen from the seat, 0 from above, where nothing upright can be seen.</summary>
    float Upright => Math.Clamp(Table.Eye.Tilt * 1.9f, 0, 1);

    // ---- signs ----
    enum Sign { Wave = 0, Circle = 1, Pool = 2, Hole = 3, Cracks = 4, Outline = 5, Dusk = 6, Slash = 7, Sweep = 8, Flames = 9, Rays = 10, Struck = 11, Ripples = 12, Beam = 20, Flash = 30, Forge = 40, Awaken = 41, Finish = 43 }
    int _layer;
    /// <summary>A sign that lies on the cloth, `w` by `h` from edge to edge.</summary>
    void Lay(Sign kind, Vector3 at, float w, float h, Color tint, float life, float own = -1, float after = 0, float turn = 0, float over = -1)
    {
        if (_made == 0 && kind is (Sign.Dusk or Sign.Rays)) return; // Low keeps to what is small.
        _layer = (_layer + 1) % 6;
        float c = MathF.Cos(turn), s = MathF.Sin(turn);
        (over < 0 ? _signs! : _over!).Add(new Vector3(c, s, 0) * w, new Vector3(-s, c, 0) * h, Vector3.Back, new(at.X, at.Y, over < 0 ? .0046f + _layer * .0006f : over), tint, _now + after, life, (int)kind, own < 0 ? Chance.NextSingle() : own);
    }
    void Lay(Sign kind, Vector3 at, float size, Color tint, float life, float own = -1, float after = 0, float over = -1) => Lay(kind, at, size, size, tint, life, own, after, 0, over);
    /// <summary>One that stands or faces the eye.</summary>
    int Stand(Sign kind, Vector3 at, float w, float h, Color tint, float life, float after = 0) =>
        _over!.Add(new(w, 0, 0), new(0, h, 0), Vector3.Back, at, tint, _now + after, life, (int)kind, Chance.NextSingle());
    void Beam(Vector3 at, float w, float h, Color tint, float life, float after = 0)
    {
        if (_made == 0) return;
        if (Upright > .1f) Stand(Sign.Beam, new(at.X, at.Y, .03f), w, h, tint.A(tint.A * Upright), life, after);
        if (Upright < .9f) Lay(Sign.Rays, at, w * 3.2f, tint.A(tint.A * (1 - Upright)), life, -1, after);
    }
    /// <summary>A veil of light on a ring. `kind`: 0 light, 1 flames, 2 wind.</summary>
    void Curtain(Vector3 at, float radius, float high, Color tint, float life, int kind, float after = 0)
    {
        if (_made > 0) _curtains!.Add(new(radius, 0, 0), new(0, radius, 0), new(0, 0, high), new(at.X, at.Y, .02f), tint, _now + after, life, kind, Chance.NextSingle());
    }
    int Ribbon(int kind, Vector3 from, Vector3 to, Color tint, float wide, float high, float life, float after = 0) =>
        _ribbons!.Add(to - from, new(high, 0, wide), Vector3.Back, from, tint, _now + after, life, kind, 0);

    // ---- light on cards ----
    enum Gleam { Runs = 0, Blow = 1, Spent = 2, Colours = 3, Rim = 4, Up = 5, Down = 6 }
    sealed record Thing(Node Node, ShaderMaterial Look, float Until, Action Go, Action? Each = null);
    readonly List<Thing> _things = [];

    void Veil(CardNode c, Gleam kind, Color tint, float life, float after = 0)
    {
        if (!GodotObject.IsInstanceValid(c)) return;
        var look = new ShaderMaterial { Shader = Shaders.File("table/effects/veil"), RenderPriority = 1 };
        look.SetShaderParameter("birth", _now + after); look.SetShaderParameter("life", life); look.SetShaderParameter("kind", (float)kind);
        look.SetShaderParameter("aspect", Table.Layout.Aspect); look.SetShaderParameter("ink", tint);
        c.Sheet.MaterialOverlay = look;
        _things.Add(new(c, look, _now + after + life, () => { if (c.Sheet.MaterialOverlay == look) c.Sheet.MaterialOverlay = null; }));
    }

    /// <summary>What needs its own time each frame. False when there is nothing.</summary>
    bool Things()
    {
        for (var i = _things.Count - 1; i >= 0; i--)
        {
            var t = _things[i];
            var valid = GodotObject.IsInstanceValid(t.Node) && !t.Node.IsQueuedForDeletion();
            if (valid && _now < t.Until) { t.Look.SetShaderParameter("now", _now); t.Each?.Invoke(); continue; }
            _things.RemoveAt(i);
            if (valid) t.Go();
        }
        return _things.Count > 0;
    }

    /// <summary>Light at the edges of the whole picture. `kind`: 0 pain, 1 victory, 2 defeat.</summary>
    /// <summary>This player loses life: the rim of the picture turns into what the arena is made of.</summary>
    void Hurt(float power, float life) => Lens(10 + Ours.Line, Ours.Main, power, life, Ours.Second);

    void Lens(int kind, Color tint, float power, float life, Color? second = null)
    {
        if (_made == 0) return;
        var look = new ShaderMaterial { Shader = Shaders.File("table/effects/lens"), RenderPriority = 20 };
        look.SetShaderParameter("birth", _now); look.SetShaderParameter("life", life); look.SetShaderParameter("kind", (float)kind); look.SetShaderParameter("power", power); look.SetShaderParameter("ink", tint); look.SetShaderParameter("second", second ?? tint);
        var node = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One }, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new(new(-14, -10, -2), new(28, 20, 12)) };
        Root.AddChild(node);
        _things.Add(new(node, look, _now + life, node.QueueFree));
    }

    // ---- a card that breaks ----
    static ArrayMesh? _broken; static float _brokenFor;
    /// <summary>A card's face in splinters: the middle of each and a chance in its colour, its rim in the second coordinates.</summary>
    static ArrayMesh Broken(float aspect)
    {
        if (_broken is not null && _brokenFor == aspect) return _broken;
        _brokenFor = aspect;
        const int across = 5, along = 7;
        var pick = new Random(5);
        var net = new Vector2[across + 1, along + 1];
        for (var i = 0; i <= across; i++) for (var j = 0; j <= along; j++)
            net[i, j] = new((i + (i is 0 or across ? 0 : (pick.NextSingle() - .5f) * .75f)) / across, (j + (j is 0 or along ? 0 : (pick.NextSingle() - .5f) * .75f)) / along);
        var (v, uv, uv2, c) = (new List<Vector3>(), new List<Vector2>(), new List<Vector2>(), new List<Color>());
        void Splinter(Vector2 p, Vector2 q, Vector2 r)
        {
            var m = (p + q + r) / 3;
            var chance = pick.NextSingle();
            Vector3 On(Vector2 k) => new((k.X - .5f) * aspect, .5f - k.Y, 0);
            var middle = On(m);
            var tint = new Color(middle.X * .5f + .5f, middle.Y * .5f + .5f, chance);
            foreach (var (a, b) in new[] { (p, q), (q, r), (r, p) })
                foreach (var (k, rim) in new[] { (m, 0f), (a, 1f), (b, 1f) }) { v.Add(On(k)); uv.Add(k); uv2.Add(new(rim, 0)); c.Add(tint); }
        }
        for (var i = 0; i < across; i++) for (var j = 0; j < along; j++)
        {
            var (a, b, d, e) = (net[i, j], net[i + 1, j], net[i + 1, j + 1], net[i, j + 1]);
            if (pick.Next(2) == 0) { Splinter(a, b, d); Splinter(a, d, e); } else { Splinter(a, b, e); Splinter(b, d, e); }
        }
        var all = new Godot.Collections.Array(); all.Resize((int)Mesh.ArrayType.Max);
        all[(int)Mesh.ArrayType.Vertex] = v.ToArray(); all[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); all[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray(); all[(int)Mesh.ArrayType.Color] = c.ToArray();
        _broken = new ArrayMesh();
        _broken.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, all);
        return _broken;
    }

    static Variant Picture(CardNode c, string side) => c.Sheet.MaterialOverride is ShaderMaterial m ? m.GetShaderParameter(side) : default;

    void Break(CardNode c, Style s, Vector2 struck, Vector3 push)
    {
        if (_made == 0) return;
        var p = Lies(c, false);
        var look = new ShaderMaterial { Shader = Shaders.File("table/effects/shards"), RenderPriority = 3 };
        var up = (c.Now.Turn * Vector3.Back).Z > 0;
        look.SetShaderParameter("front", Picture(c, "front")); look.SetShaderParameter("back", Picture(c, "back"));
        look.SetShaderParameter("up", up ? 1f : 0f); look.SetShaderParameter("birth", _now); look.SetShaderParameter("life", s.Life); look.SetShaderParameter("way", (float)s.Breaks); look.SetShaderParameter("chance", Chance.NextSingle());
        var turn = up ? c.Now.Turn : c.Now.Turn * new Quaternion(Vector3.Up, MathF.PI);
        look.SetShaderParameter("struck", struck); look.SetShaderParameter("push", turn.Inverse() * push);
        var (l, m) = (s.Main.SrgbToLinear(), s.Second.SrgbToLinear());
        look.SetShaderParameter("ink", new Vector3(l.R, l.G, l.B)); look.SetShaderParameter("second", new Vector3(m.R, m.G, m.B));
        var node = new MeshInstance3D { Mesh = Broken(Table.Layout.Aspect), MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new(new(-3, -3, -1), new(6, 6, 5)) };
        node.Transform = new Transform3D(new Basis(turn).Scaled(Vector3.One * p.Size), p.At + new Vector3(0, 0, .03f));
        Root.AddChild(node);
        _things.Add(new(node, look, _now + s.Life, node.QueueFree));
    }

    ShaderMaterial Dust(CardNode c, Color tint)
    {
        var look = new ShaderMaterial { Shader = Shaders.File("table/effects/ghost") };
        look.SetShaderParameter("front", Picture(c, "front")); look.SetShaderParameter("back", Picture(c, "back")); look.SetShaderParameter("chance", Chance.NextSingle());
        var l = tint.SrgbToLinear();
        look.SetShaderParameter("ink", new Vector3(l.R, l.G, l.B));
        return look;
    }

    /// <summary>A picture of the card stays behind and is drawn into the hole under it.</summary>
    void Swallow(CardNode c, Color tint)
    {
        if (_made == 0) return;
        const float life = .5f;
        var (look, began, at, turn, size) = (Dust(c, tint), _now, c.Now.At, c.Now.Turn, c.Now.Size);
        var node = new MeshInstance3D { Mesh = c.Sheet.Mesh, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        void Each()
        {
            var k = Math.Clamp((_now - began) / life, 0, 1);
            look.SetShaderParameter("twist", k * k * .95f); look.SetShaderParameter("whole", 1 - k * k * .8f);
            node.Transform = new Transform3D(new Basis(new Quaternion(Vector3.Back, -k * k * 5) * turn).Scaled(Vector3.One * Math.Max(.01f, size * (1 - k * k))), at + new Vector3(0, 0, .03f + .35f * MathF.Sin(MathF.PI * MathF.Sqrt(k))));
        }
        Each();
        Root.AddChild(node);
        _things.Add(new(node, look, _now + life, node.QueueFree, Each));
    }

    /// <summary>A card on its way out of play shows as dust that gathers again.</summary>
    void Ghost(CardNode c, Color tint, float from)
    {
        if (_made == 0) return;
        var look = Dust(c, tint);
        var was = c.Sheet.MaterialOverride;
        c.Sheet.MaterialOverride = look;
        c.Sheet.MaterialOverlay = null;
        void Each()
        {
            var k = Math.Clamp((_now - from) / Math.Max(.05f, At(c.Start + c.Time) - from), 0, 1);
            look.SetShaderParameter("whole", k * k); c.Faint = 1 - k * k;
        }
        Each();
        _things.Add(new(c, look, At(c.Start + c.Time) + .02f, () => { c.Sheet.MaterialOverride = was; c.Faint = 0; }, Each));
    }
}
