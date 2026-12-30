using System.Runtime.InteropServices;
using Godot;

namespace Omnigrave.Arenas;

/// <summary>Shows an arena in the main 3D world: scenery, light, motion. The table's cards go under <see cref="World"/> too.</summary>
public partial class ArenaView : Node3D
{
    /// <summary>Its axes are the arena's: x right, y away from the player, z up.</summary>
    public Node3D World { get; private set; } = null!;
    public ArenaData Data { get; private set; } = null!;
    /// <summary>0 Low, 1 Medium, 2 High, 3 Cinematic.</summary>
    public int Quality { get; private set; }
    public double Time { get; private set; }
    public Godot.Environment Air { get; private set; } = null!;
    /// <summary>Colours of what is drawn on the table.</summary>
    public Color Line, Soft, Accent, Number, Lit;
    Node3D _scenery = null!;
    Place? _place;

    /// <summary>Reads an arena and builds it; await it, then add the node.</summary>
    public static Task<ArenaView> Open(string id, bool mini, int quality)
    {
        var key = $"{id} {mini} {quality}";
        if (_ahead is { } a && a.Key == key) { _ahead = null; return a.Made; }
        Forget();
        return Raise(id, mini, quality);
    }

    static (string Key, Task<ArenaView> Made)? _ahead;
    /// <summary>A duel is near: its arena is made now and waits for <see cref="Open"/>.</summary>
    public static void Prepare(string id, bool mini, int quality)
    {
        var key = $"{id} {mini} {quality}";
        if (_ahead?.Key == key) return;
        Forget();
        _ahead = (key, Raise(id, mini, quality));
    }

    /// <summary>Nothing is being made ahead any more.</summary>
    public static bool Ready => _ahead is null or { Made.IsCompleted: true };

    /// <summary>The duel didn't come.</summary>
    public static async void Forget()
    {
        if (_ahead is not { } a) return;
        _ahead = null;
        try { (await a.Made).Free(); Spare.Soon(); } catch (Exception e) { GD.PrintErr(e.Message); }
    }

    static async Task<ArenaView> Raise(string id, bool mini, int quality)
    {
        Stages.Begin("arena");
        var data = await ArenaData.Load(id, mini);
        Stages.Tell("arena", "read");
        var v = new ArenaView { Data = data, Quality = quality };
        for (var i = 0; i < 4; i++) RenderingServer.GlobalShaderParameterSet("arena_stir_" + i, Vector4.Zero);
        await v.Make();
        Stages.Tell("arena", "built");
        await Backstage.Rehearse(v);
        Stages.Tell("arena", $"{id} ready, quality {quality}");
        return v;
    }

    async Task Make()
    {
        World = new Node3D { Basis = new Basis(new Vector3(1, 0, 0), new Vector3(0, 0, -1), new Vector3(0, 1, 0)) };
        AddChild(World);
        var ink = Data.Info["ink"];
        Color C(string n, string other) => Color.FromHtml(ink[n].Or(ink[other].Str));
        (Line, Soft, Accent, Number) = (C("line", "line"), C("soft", "line"), C("accent", "line"), C("number", "line"));
        // A place that may be chosen glows in the accent, or in its own colour where that is too close to the cloth.
        Lit = C("lit", ink.Has("accent") ? "accent" : "line");
        Air = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Lin(Data.Info["background"]), AmbientLightSource = Godot.Environment.AmbientSource.Disabled, ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled, TonemapMode = Godot.Environment.ToneMapper.Linear };
        AddChild(new WorldEnvironment { Environment = Air });
        await Scenery();
    }

    /// <summary>Another quality while the arena shows.</summary>
    public async Task SetQuality(int quality)
    {
        if (quality == Quality) return;
        Quality = quality;
        await Scenery();
    }

    async Task Scenery()
    {
        var q = Quality;
        _building++;
        Node3D built;
        try { built = await Task.Run(() => { Data.Fill(); return new ArenaBuilder(Data, q).Build(); }); }
        finally { _building--; }
        if (q != Quality || !IsInstanceValid(this) || IsQueuedForDeletion()) { built.QueueFree(); return; }
        if (_scenery is not null) _scenery.QueueFree();
        World.AddChild(_scenery = built);
        if (IsInsideTree() && !Unseen) Dress();
        Air.GlowEnabled = q == 3;
        if (q == 3) { Air.GlowIntensity = .5f; Air.GlowStrength = .9f; Air.GlowHdrThreshold = .85f; Air.GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight; }
        _place = Place.Of(Data.Id);
        // What a place adds is no small thing. Before the arena is seen it is made beside the game, as the rest is.
        if (_place is { } place) { if (IsInsideTree()) place.Build(this); else { _building++; try { await Task.Run(() => place.Build(this)); } finally { _building--; } } }
        if (!IsInstanceValid(this) || IsQueuedForDeletion()) return;
        Data.LetGo();
        Breathe(0);
        Spare.Soon();
    }

    /// <summary>What the whole window needs for this quality.</summary>
    void Dress()
    {
        var root = GetTree().Root;
        Shape(root, Quality);
        Shadows(Quality);
    }
    /// <summary>How a window draws the arena. All that is here goes into the device's drawing programs: another value, and it makes them again.</summary>
    public static void Shape(Viewport on, int q)
    {
        on.Msaa3D = Smooth(q);
        on.Scaling3DScale = q switch { 0 => App.Touch ? .65f : .85f, 1 => App.Touch ? .75f : 1, _ => 1 };
        on.PositionalShadowAtlasSize = 0;
    }
    static int _shadows = -1;
    public static void Shadows(int q)
    {
        // Saying it again, even the same, costs every drawing program made so far.
        if (_shadows == q) return;
        _shadows = q;
        RenderingServer.DirectionalShadowAtlasSetSize(q switch { 0 => 256, 3 => 4096, _ => 2048 }, true);
        // Said here because phones would otherwise get hard, jagged edges.
        RenderingServer.DirectionalSoftShadowFilterSetQuality(q switch { 1 => RenderingServer.ShadowQuality.SoftLow, 2 => RenderingServer.ShadowQuality.SoftMedium, _ => RenderingServer.ShadowQuality.SoftHigh });
    }
    static Viewport.Msaa Smooth(int quality) => quality < 2 ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Msaa4X;

    /// <summary>It is only being made ready.</summary>
    public bool Unseen;
    static int _shown;
    int _building;
    public override void _EnterTree() { if (Unseen) return; _shown++; Dress(); }

    /// <summary>What an arena leaves behind is given back when it goes.</summary>
    public override void _ExitTree()
    {
        if (Unseen) return;
        // Whoever still holds this view should not hold its pictures too.
        if (_building == 0) { Data.Images = []; Data.Meshes = []; _place = null; }
        Spare.Soon();
        if (--_shown == 0) Callable.From(Flat).CallDeferred();
    }

    /// <summary>The menus need no 3D picture. Godot keeps its layers, 60 MB on a phone, until the size of the screen is nothing, so it is that for a moment.</summary>
    static void Flat()
    {
        if (_shown > 0 || !GodotObject.IsInstanceValid(App.It) || App.It?.GetTree()?.Root is not { } root) return;
        // In points of the screen; the texture of the window tells the size the menus count in.
        var size = root.Size;
        RenderingServer.ViewportSetSize(root.GetViewportRid(), 0, 0);
        RenderingServer.ViewportSetSize(root.GetViewportRid(), size.X, size.Y);
    }

    /// <summary>A node for a <see cref="Place"/>: it goes when the arena is built again.</summary>
    public T Put<T>(T node) where T : Node { _scenery.AddChild(node); return node; }

    /// <summary>Nothing moves, for pictures that belong together.</summary>
    public bool Halted;

    public override void _Process(double delta) => Breathe(Settings.Calm || Halted ? 0 : Math.Min(delta, .1));

    void Breathe(double step)
    {
        Time += step;
        RenderingServer.GlobalShaderParameterSet(Clock, (float)Time);
        if (step == 0 || !_hazed) { _hazed = true; var f = Data.Info["fog"]; var c = f["color"].Floats; RenderingServer.GlobalShaderParameterSet("arena_haze", new Vector3(c[0], c[1], c[2])); RenderingServer.GlobalShaderParameterSet("arena_haze_way", new Vector2(f["near"].F, f["far"].F)); }
        _place?.Tick(Time);
    }
    bool _hazed;
    static readonly StringName Clock = "arena_time";

    static Color Lin(J c) => new Color(c[0].F, c[1].F, c[2].F).LinearToSrgb();

    /// <summary>Something touched the table there, `power` 0 to 1: a card that landed, a strike. Arenas answer in shaders with stirred() of shaders/stirs.</summary>
    public void Stir(float x, float y, float power = 1)
    {
        if (Settings.Calm) return;
        RenderingServer.GlobalShaderParameterSet("arena_stir_" + _stir, new Vector4(x, y, (float)Time, power));
        _stir = (_stir + 1) % 4;
    }
    int _stir;

    /// <summary>Gives a material the arena's lamps. `plain`: the cards' own light, the same in every arena.</summary>
    public void Light(ShaderMaterial m, bool plain) => ArenaBuilder.Light(Data, m, plain, Quality);
}

/// <summary>Turns the parts of an arena into few nodes: what shares a look becomes one mesh, colours and motion go with the vertices.</summary>
sealed class ArenaBuilder(ArenaData a, int quality)
{
    const int Merge = 9000;
    readonly Place? _place = Place.Of(a.Id);
    readonly List<J> _materials = a.Info["materials"].ToList();

    // What goes into one mesh.
    sealed class Lump
    {
        public required J M;
        public string Own = "";
        public bool Cast, Moves;
        public List<Vector3> At = [], Way = [];
        public List<Vector2> On = [];
        public List<Color> Tint = [];
        public List<byte> Kind = [];
        public List<float> Which = [];
        public List<int> Index = [];
    }

    readonly Dictionary<string, Lump> _lumps = [];
    readonly List<(float[] Frames, int Beat)> _moves = [];
    int _frames = 120; float _fps = 10;
    ImageTexture? _movePicture;
    readonly Dictionary<string, ShaderMaterial> _made = [];

    public Node3D Build()
    {
        var root = new Node3D();
        var many = new List<(J Part, J M)>();
        var halos = new Dictionary<string, List<(Vector3 At, float Size, Color C)>>();
        var haloOf = new Dictionary<string, J>();
        foreach (var p in a.Info["parts"])
        {
            var level = p["level"].Int;
            if (_place?.Leaves.Contains(p["name"].Str) == true) continue;
            if (level < 0 ? quality > 0 : level > Math.Min(quality, 2)) continue;
            var m = _materials[p["material"].Int];
            if (m["shader"].Str == "sky") { if (_sky is null) root.AddChild(_sky = Sky(m)); continue; }
            switch (p["kind"].Str)
            {
                case "one" or "many":
                    var n = p["kind"].Str == "many" ? p["many"][1].Int : 1;
                    // Medium takes the coarse shape too where many of the fine one would be a crowd.
                    var mesh = p.Has("low") && (quality == 0 || quality == 1 && p["mid"].Bool || quality == 1 && p["low"].Int >= 0 && n * a.Meshes[p["mesh"].Int].Indices > 24000) ? p["low"].Int : p["mesh"].Int;
                    if (mesh < 0) break;
                    // Medium: woods and boulders away from the table are made of the lighter shapes too.
                    if (quality == 1 && p["low"].Int > 0 && p["zone"].Str != "near" && n * a.Meshes[mesh].Indices > 12000) mesh = p["low"].Int;
                    if (n == 1 || p.Has("track") || p.Has("moves") || n * a.Meshes[mesh].Count <= Merge) Add(p, m, mesh, n);
                    else root.AddChild(Many(p, m, mesh, n));
                    break;
                case "sprite" or "points":
                    var key = $"{m["map"].Raw}{m["add"].Raw}{m["fog"].Raw}";
                    haloOf.TryAdd(key, m);
                    if (!halos.TryGetValue(key, out var list)) halos[key] = list = [];
                    var c = Root(m["color"]); c.A = m["opacity"].FOr(1);
                    if (p["kind"].Str == "sprite") list.Add((V(p["at"]), p["size"].F, c));
                    else foreach (var at in p["points"]) list.Add((V(at), m["size"].FOr(.1f), c));
                    break;
                case "flame": root.AddChild(Flame(p, m)); break;
                case "puffs": if (quality > 0) root.AddChild(Puffs(p, m)); break;
            }
        }
        if (_moves.Count > 0) _movePicture = MovePicture();
        foreach (var l in _lumps.Values) if (l.Index.Count > 0) root.AddChild(Mesh(l));
        foreach (var (key, list) in halos) root.AddChild(Halos(haloOf[key], list));

        Suns(root);
        return root;
    }
    MeshInstance3D? _sky;

    /// <summary>Pictures count from the top here, from the bottom in the data; some lie on a thing more than once.</summary>
    Vector2[]? On(MeshData g, J m)
    {
        if (g.On is not { } on) return null;
        var k = m.Has("map") && a.Info["images"][m["map"].Int]["repeat"] is { IsList: true } r ? new Vector2(r[0].F, r[1].F) : Vector2.One;
        for (var i = 0; i < on.Length; i++) on[i] = new(on[i].X * k.X, 1 - on[i].Y * k.Y);
        return on;
    }

    static Vector3 V(J v) => new(v[0].F, v[1].F, v[2].F);
    static Color Root(J c) => new(MathF.Sqrt(c[0].F), MathF.Sqrt(c[1].F), MathF.Sqrt(c[2].F));
    /// <summary>What makes two materials different besides colour, roughness and metal.</summary>
    static string Key(J m) => string.Join('|', "shader map ink emissive cutout double transparent add fog plain key lit shade locks".Split(' ').Select(k => m[k].Raw)) + (m.Has("sway") ? "~" : "");
    static byte B(float v) => (byte)Math.Clamp((int)(v * 255 + .5f), 0, 255);

    string Own(J p) => _place?.Surfaces.GetValueOrDefault(p["name"].Str == "" && _materials[p["material"].Int]["shader"].Str == "cloth" ? "cloth" : p["name"].Str) ?? "";

    static (byte, byte, byte, byte) KindOf(J m) => m["shader"].Str == "cel"
        ? (B(m["gloss"].F), B(m["bias"].F / 2 + .5f), B(m["skin"].Bool ? 1 : 0), B(m["cut"].FOr(99) / 32))
        : (B(m["metal"].F), B(m["sway"].F), (byte)0, (byte)255);

    static Transform3D World(ReadOnlySpan<float> w) => new(new Vector3(w[0], w[1], w[2]), new Vector3(w[4], w[5], w[6]), new Vector3(w[8], w[9], w[10]), new Vector3(w[12], w[13], w[14]));
    static Transform3D Placed(ReadOnlySpan<float> r) => new(new Vector3(r[0], r[4], r[8]), new Vector3(r[1], r[5], r[9]), new Vector3(r[2], r[6], r[10]), new Vector3(r[3], r[7], r[11]));
    static Transform3D Pose(ReadOnlySpan<float> f) => new(new Basis(new Quaternion(f[3], f[4], f[5], f[6]).Normalized()) * Basis.FromScale(new(f[7], f[8], f[9])), new(f[0], f[1], f[2]));

    void Add(J p, J m, int mesh, int n)
    {
        var g = a.Meshes[mesh];
        var world = World(p["world"].Floats);
        var many = p.Has("many") ? a.Read<float>(p["many"][0].Int, n * 16) : default;
        J track = p["track"], moves = p["moves"];
        var moving = !track.None || !moves.None;
        var cast = p["cast"].Bool && quality > 0;
        // Far things are kept apart by direction, so that what is out of sight isn't drawn.
        var middle = (many.IsEmpty ? world : world * Placed(many)).Origin;
        var side = moving || new Vector2(middle.X, middle.Y).Length() < 14 ? "" : ((int)MathF.Floor((MathF.Atan2(middle.Y, middle.X) / MathF.Tau + 1) * 6) % 6).ToString();
        var surface = Own(p);
        var key = $"{Key(m)}{cast}{moving}{side}{surface}";
        if (!_lumps.TryGetValue(key, out var l)) _lumps[key] = l = new Lump { M = m, Own = surface, Cast = cast, Moves = moving };
        var at = g.At; var way = g.Way; var on = On(g, m); var tint = m["vertexColors"].Bool ? g.Tint : null; var index = g.Index;
        var color = Root(m["color"]);
        var (k0, k1, k2, k3) = KindOf(m);
        var rough = m["shader"].Str == "bare" ? m["opacity"].FOr(1) : m["rough"].FOr(1);
        var flat = m["flat"].Bool;
        for (var i = 0; i < n; i++)
        {
            var own = many.IsEmpty ? Transform3D.Identity : Placed(many.Slice(i * 16, 12));
            var c = many.IsEmpty ? color : new Color(color.R * many[i * 16 + 12], color.G * many[i * 16 + 13], color.B * many[i * 16 + 14]);
            var which = -1f;
            Transform3D t;
            if (moving)
            {
                which = _moves.Count;
                var f = (moves.None ? track : moves)["frames"].Int;
                var rows = new float[_frames * 12];
                var tr = track.None ? default : a.Read<float>(track["at"].Int, f * 10);
                var mv = moves.None ? default : a.Read<float>(moves["at"].Int, f * n * 10);
                for (var j = 0; j < _frames; j++)
                {
                    var w = tr.IsEmpty ? world : Pose(tr.Slice(j % f * 10, 10));
                    w *= mv.IsEmpty ? own : Pose(mv.Slice((j % f * n + i) * 10, 10));
                    var b = w.Basis;
                    rows[j * 12] = b.X.X; rows[j * 12 + 1] = b.Y.X; rows[j * 12 + 2] = b.Z.X; rows[j * 12 + 3] = w.Origin.X;
                    rows[j * 12 + 4] = b.X.Y; rows[j * 12 + 5] = b.Y.Y; rows[j * 12 + 6] = b.Z.Y; rows[j * 12 + 7] = w.Origin.Y;
                    rows[j * 12 + 8] = b.X.Z; rows[j * 12 + 9] = b.Y.Z; rows[j * 12 + 10] = b.Z.Z; rows[j * 12 + 11] = w.Origin.Z;
                }
                _moves.Add((rows, f));
                t = Transform3D.Identity;
            }
            else t = world * own;
            var turn = t.Basis.Inverse().Transposed();
            var mirrored = t.Basis.Determinant() < 0;
            var first = l.At.Count;
            void Put(int v, Vector3 normal)
            {
                l.At.Add(moving ? at[v] : t * at[v]);
                l.Way.Add(moving ? normal : (turn * normal).Normalized());
                l.On.Add(on is null ? default : on[v]);
                var k = tint is null ? c : new Color(c.R * tint[v].R, c.G * tint[v].G, c.B * tint[v].B);
                k.A = rough;
                l.Tint.Add(k);
                l.Kind.Add(k0); l.Kind.Add(k1); l.Kind.Add(k2); l.Kind.Add(k3);
                l.Which.Add(which);
            }
            if (flat)
                for (var j = 0; j + 2 < index.Length; j += 3)
                {
                    Vector3 x = at[index[j]], y = at[index[j + 1]], z = at[index[j + 2]], normal = (z - x).Cross(y - x).Normalized();
                    Put(index[j], normal); Put(index[j + 1], normal); Put(index[j + 2], normal);
                    var o = l.At.Count - 3;
                    l.Index.Add(o); l.Index.Add(mirrored ? o + 2 : o + 1); l.Index.Add(mirrored ? o + 1 : o + 2);
                }
            else
            {
                for (var j = 0; j < g.Count; j++) Put(j, way[j]);
                for (var j = 0; j + 2 < index.Length; j += 3) { l.Index.Add(first + index[j]); l.Index.Add(first + index[mirrored ? j + 2 : j + 1]); l.Index.Add(first + index[mirrored ? j + 1 : j + 2]); }
            }
        }
    }

    ImageTexture MovePicture()
    {
        int n = _moves.Count, wide = n * 3;
        var data = new float[wide * _frames * 4];
        for (var i = 0; i < n; i++) for (var f = 0; f < _frames; f++) Array.Copy(_moves[i].Frames, f * 12, data, (f * wide + i * 3) * 4, 12);
        return ImageTexture.CreateFromImage(Image.CreateFromData(wide, _frames, false, Image.Format.Rgbaf, MemoryMarshal.AsBytes<float>(data).ToArray()));
    }

    static readonly int Custom = ((int)Godot.Mesh.ArrayCustomFormat.Rgba8Unorm << (int)Godot.Mesh.ArrayFormat.FormatCustom0Shift) | ((int)Godot.Mesh.ArrayCustomFormat.RFloat << (int)Godot.Mesh.ArrayFormat.FormatCustom1Shift);

    MeshInstance3D Mesh(Lump l)
    {
        var node = new MeshInstance3D { Mesh = Shape(l, false), CastShadow = l.Cast ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
        if (l.Moves) node.CustomAabb = new Aabb(new(-90, -90, -30), new(180, 180, 90));
        else if (l.Cast && _place?.WholeShade == true && l.M.Has("cutout"))
        {
            node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            node.AddChild(new MeshInstance3D { Mesh = node.Mesh, MaterialOverride = Whole, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly });
        }
        return node;
    }
    static StandardMaterial3D Whole => _whole ??= new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    static StandardMaterial3D? _whole;

    ArrayMesh Shape(Lump l, bool many)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = CollectionsMarshal.AsSpan(l.At);
        arrays[(int)Godot.Mesh.ArrayType.Normal] = CollectionsMarshal.AsSpan(l.Way);
        arrays[(int)Godot.Mesh.ArrayType.Color] = CollectionsMarshal.AsSpan(l.Tint);
        arrays[(int)Godot.Mesh.ArrayType.Custom0] = CollectionsMarshal.AsSpan(l.Kind);
        if (l.Own != "" || l.M.Has("map") || l.M.Has("ink") || l.M["locks"].Num > 0) arrays[(int)Godot.Mesh.ArrayType.TexUV] = CollectionsMarshal.AsSpan(l.On);
        if (l.Moves) arrays[(int)Godot.Mesh.ArrayType.Custom1] = CollectionsMarshal.AsSpan(l.Which);
        arrays[(int)Godot.Mesh.ArrayType.Index] = CollectionsMarshal.AsSpan(l.Index);
        var mesh = new ArrayMesh();
        var box = new Aabb(l.At[0], Vector3.Zero);
        foreach (var v in l.At) box = box.Expand(v);
        var flags = l.Moves ? Custom : Custom & (0xff << (int)Godot.Mesh.ArrayFormat.FormatCustom0Shift);
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays, flags: (Godot.Mesh.ArrayFormat)((long)(uint)flags | (box.GetLongestAxisSize() < 60 ? (long)Godot.Mesh.ArrayFormat.FlagCompressAttributes : 0)));
        mesh.SurfaceSetMaterial(0, Material(l.M, l.Moves, many, l.Own));
        return mesh;
    }

    MultiMeshInstance3D Many(J p, J m, int mesh, int n)
    {
        var l = new Lump { M = m, Own = Own(p) };
        var keep = new Dictionary<string, Lump>(_lumps);
        _lumps.Clear();
        // One of them as a mesh of its own, then the places of all.
        var g = a.Meshes[mesh];
        l.At.AddRange(g.At); l.Way.AddRange(g.Way); l.On.AddRange(On(g, m) ?? new Vector2[g.Count]); l.Index.AddRange(g.Index);
        var tint = m["vertexColors"].Bool ? g.Tint : null;
        for (var i = 0; i < g.Count; i++) l.Tint.Add(tint?[i] ?? Colors.White);
        if (m["flat"].Bool)
        {
            var f = new Lump { M = m, Own = l.Own };
            for (var j = 0; j + 2 < l.Index.Count; j += 3)
            {
                Vector3 x = l.At[l.Index[j]], y = l.At[l.Index[j + 1]], z = l.At[l.Index[j + 2]], normal = (z - x).Cross(y - x).Normalized();
                for (var k = 0; k < 3; k++) { var v = l.Index[j + k]; f.Index.Add(f.At.Count); f.At.Add(l.At[v]); f.Way.Add(normal); f.On.Add(l.On[v]); f.Tint.Add(l.Tint[v]); }
            }
            l = f;
        }
        foreach (var (k, v) in keep) _lumps[k] = v;
        for (var i = 0; i < l.At.Count * 4; i++) l.Kind.Add(0);
        // Held from the start: read back from a node, a collection at that moment could take it away (seen as a crash).
        var one = Shape(l, true);
        var from = a.Read<float>(p["many"][0].Int, n * 16);
        var to = new float[n * 20];
        var world = World(p["world"].Floats);
        var c = Root(m["color"]);
        var (k0, k1, k2, k3) = KindOf(m);
        for (var i = 0; i < n; i++)
        {
            var t = world * Placed(from.Slice(i * 16, 12));
            var b = t.Basis;
            ReadOnlySpan<float> row = [b.X.X, b.Y.X, b.Z.X, t.Origin.X, b.X.Y, b.Y.Y, b.Z.Y, t.Origin.Y, b.X.Z, b.Y.Z, b.Z.Z, t.Origin.Z,
                c.R * from[i * 16 + 12], c.G * from[i * 16 + 13], c.B * from[i * 16 + 14], m["shader"].Str == "bare" ? m["opacity"].FOr(1) : m["rough"].FOr(1), k0 / 255f, k1 / 255f, k2 / 255f, k3 / 255f];
            row.CopyTo(to.AsSpan(i * 20));
        }
        return new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = one, InstanceCount = n, Buffer = to },
            CastShadow = p["cast"].Bool && quality > 1 && (_place?.CrownsCast != false || !m.Has("cutout")) ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    ShaderMaterial Material(J m, bool moves, bool many, string own)
    {
        var key = Key(m) + moves + many + own;
        if (_made.TryGetValue(key, out var had)) return had;
        var kind = m["shader"].Str;
        List<string> say = [];
        if (moves) say.Add("MOVES");
        if (many) say.Add("MANY");
        if (m.Has("map")) say.Add("MAP");
        var cull = m["double"].Bool || kind == "cel" ? "cull_disabled" : m["inside"].Bool ? "cull_front" : "cull_back";
        var clear = m["transparent"].Bool;
        var r = new ShaderMaterial();
        if (kind is "paint" or "cloth")
        {
            var plain = m["plain"].Bool;
            if (plain) say.Add("PLAIN");
            if (kind == "cloth") say.Add("CLOTH");
            if (m.Has("cutout")) say.Add("CUTOUT");
            if (m.Has("sway")) say.Add("SWAY_FOOT=1.");
            if (m.Has("sway")) say.Add("SWAY");
            // Leaves and grass.
            if (m.Has("sway") && (m.Has("cutout") || m["rough"].F == 1)) say.Add("UNTURNED");
            if (m.Has("emissive")) say.Add("EMIT");
            if (clear) say.Add("GLASS=" + m["opacity"].FOr(1).ToString("0.0##", System.Globalization.CultureInfo.InvariantCulture));
            var shadows = !plain && !clear && quality > 0 && Shadow(a) is not null;
            if (shadows) say.Add("SHADOWS");
            if (own != "") say.AddRange(["SURFACE", "QUALITY=" + quality]);
            if (own != "" && quality == 0) say.Add("LOW");
            r.Shader = Shaders.Get("paint", (shadows ? "ambient_light_disabled,fog_disabled," : "unshaded,") + cull + (clear ? ",depth_draw_never" : ""), own, [.. say]);
            Light(a, r, plain, quality);
            if (m.Has("emissive")) r.SetShaderParameter("emit", V(m["emissive"]));
            if (m.Has("cutout")) r.SetShaderParameter("cutout", m["cutout"].F);
            if (m.Has("ink")) r.SetShaderParameter("ink", a.Images[m["ink"].Int]!);
        }
        else if (kind == "cel")
        {
            if (m["locks"].Num > 0) say.Add("LOCKS=" + m["locks"].Num.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture));
            if (own != "") say.AddRange(["SURFACE", "QUALITY=" + quality]);
            r.Shader = Shaders.Get("cel", "unshaded," + cull, own, [.. say]);
            r.SetShaderParameter("key", V(m["key"]).Normalized()); r.SetShaderParameter("lit", V(m["lit"])); r.SetShaderParameter("shade", V(m["shade"]));
        }
        else
        {
            if (m["add"].Bool) say.Add("ADD=1."); else if (clear) say.Add("CLEAR");
            r.Shader = Shaders.Get("bare", "unshaded,shadows_disabled," + cull + (clear || m["add"].Bool ? ",depth_draw_never" : "") + (m["add"].Bool ? ",blend_add" : ""), [.. say]);
            if (clear) r.RenderPriority = 1;
        }
        if (moves) { r.SetShaderParameter("moves", _movePicture!); r.SetShaderParameter("moves_beat", new Vector2(_frames, _fps)); }
        if (m.Has("map") && a.Images[m["map"].Int] is { } map) r.SetShaderParameter("map", map);
        if (m.Has("fog")) r.SetShaderParameter("hazy", 0f);
        return _made[key] = r;
    }

    MultiMeshInstance3D Halos(J m, List<(Vector3 At, float Size, Color C)> list)
    {
        var to = new float[list.Count * 16];
        for (var i = 0; i < list.Count; i++)
        {
            var (at, s, c) = list[i];
            ReadOnlySpan<float> row = [s, 0, 0, at.X, 0, s, 0, at.Y, 0, 0, s, at.Z, c.R, c.G, c.B, c.A];
            row.CopyTo(to.AsSpan(i * 16));
        }
        List<string> say = ["BILLBOARD", m["add"].Bool ? "ADD=1.5" : "CLEAR"];
        if (m.Has("map")) say.Add("MAP");
        var r = new ShaderMaterial { Shader = Shaders.Get("bare", "unshaded,shadows_disabled,cull_disabled,depth_draw_never" + (m["add"].Bool ? ",blend_add" : ""), [.. say]), RenderPriority = 2 };
        if (m.Has("map")) r.SetShaderParameter("map", a.Images[m["map"].Int]!);
        if (m.Has("fog")) r.SetShaderParameter("hazy", 0f);
        return new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new QuadMesh { Material = r }, InstanceCount = list.Count, Buffer = to },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    MultiMeshInstance3D Flame(J p, J m)
    {
        const int S = 9, R = 10;
        var at = new Vector3[(S + 1) * (R + 1)]; var on = new Vector2[at.Length]; var index = new List<int>();
        for (var i = 0; i <= R; i++) for (var j = 0; j <= S; j++) { on[i * (S + 1) + j] = new(j / (float)S * MathF.Tau, i / (float)R); at[i * (S + 1) + j] = new(j / (float)S - .5f, i / (float)R, 0); }
        for (var i = 0; i < R; i++) for (var j = 0; j < S; j++) { var k = i * (S + 1) + j; index.AddRange([k, k + S + 1, k + 1, k + 1, k + S + 1, k + S + 2]); }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = at; arrays[(int)Godot.Mesh.ArrayType.TexUV] = on; arrays[(int)Godot.Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
        var r = new ShaderMaterial { Shader = Shaders.File("flame") };
        r.SetShaderParameter("core", V(m["core"])); r.SetShaderParameter("mid", V(m["mid"])); r.SetShaderParameter("edge", V(m["edge"]));
        mesh.SurfaceSetMaterial(0, r);
        var world = World(p["world"].Floats);
        var n = p["at"].Count; var to = new float[n * 20]; var size = world.Basis.Scale.X; var box = new Aabb();
        for (var i = 0; i < n; i++)
        {
            J f = p["at"][i], w = p["way"][i], all = p["whole"][i];
            Vector3 foot = world * V(f), mid = world * V(all);
            box = i == 0 ? new(foot, Vector3.Zero) : box.Expand(foot);
            ReadOnlySpan<float> row = [1, 0, 0, foot.X, 0, 1, 0, foot.Y, 0, 0, 1, foot.Z, mid.X, mid.Y, mid.Z, all[3].F * size, w[0].F * size, w[1].F * size, w[2].F, f[3].F];
            row.CopyTo(to.AsSpan(i * 20));
        }
        return new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = n, Buffer = to },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = box.Grow(4)
        };
    }

    MultiMeshInstance3D Puffs(J p, J m)
    {
        var r = new ShaderMaterial { Shader = Shaders.File("puffs") };
        r.SetShaderParameter("light", V(m["light"])); r.SetShaderParameter("shade", V(m["shade"]));
        if (m.Has("fog")) r.SetShaderParameter("hazy", 0f);
        var world = World(p["world"].Floats);
        var n = p["at"].Count; var to = new float[n * 20]; var size = world.Basis.Scale.X; var box = new Aabb();
        for (var i = 0; i < n; i++)
        {
            J f = p["at"][i], g = p["go"][i], w = p["when"][i];
            var at = world * V(f); var go = world.Basis * V(g); var s = f[3].F * size;
            box = i == 0 ? new(at, Vector3.Zero) : box.Expand(at);
            box = box.Expand(at + go * 1.3f);
            ReadOnlySpan<float> row = [s, 0, 0, at.X, 0, s, 0, at.Y, 0, 0, s, at.Z, go.X, go.Y, go.Z, g[3].F * size, w[0].F, w[1].F, w[2].F, 0];
            row.CopyTo(to.AsSpan(i * 20));
        }
        return new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new QuadMesh { Size = new(2, 2), Material = r }, InstanceCount = n, Buffer = to },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = box.Grow(6)
        };
    }

    /// <summary>Everything a sky shader wants: also for water and glass that mirror it.</summary>
    public static void Heaven(ShaderMaterial r, J m)
    {
        foreach (var k in "sun horizon low high top warm".Split(' ')) r.SetShaderParameter(k, V(m[k]));
        r.SetShaderParameter("glow", m["glow"].FOr(1));
    }

    MeshInstance3D Sky(J m)
    {
        var r = new ShaderMaterial { Shader = Shaders.File("sky"), RenderPriority = -20 };
        Heaven(r, m);
        if (m.Has("cloudLight")) { r.SetShaderParameter("cloud_light", V(m["cloudLight"])); r.SetShaderParameter("cloud_shade", V(m["cloudShade"])); }
        r.SetShaderParameter("amount", m["amount"].FOr(1)); r.SetShaderParameter("stars", m["stars"].F); r.SetShaderParameter("disc", m["disc"].F);
        if (m.Has("land")) { r.SetShaderParameter("land", V(m["land"])); r.SetShaderParameter("far_land", 1f); }
        var far = a.Info["far"].FOr(120) * .7f;
        return new MeshInstance3D { Mesh = new SphereMesh { Radius = far, Height = far * 2, RadialSegments = 48, Rings = 24, Material = r }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    /// <summary>The one light that throws shadows on the scenery.</summary>
    static J? Shadow(ArenaData a)
    {
        J? best = null;
        foreach (var l in a.Info["lights"]) if (l["kind"].Str == "sun" && l["shadow"].Bool && (best is null || !l["table"].Bool)) best = l;
        return best;
    }

    void Suns(Node3D root)
    {
        if (quality == 0 || Shadow(a) is not { } l) return;
        Vector3 at = V(l["at"]), to = V(l["to"]);
        var sun = new DirectionalLight3D
        {
            ShadowEnabled = true, LightSpecular = 0, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly, ShadowBias = .06f, ShadowNormalBias = 1.2f, ShadowBlur = quality > 1 ? 1.2f : 1.7f,
            DirectionalShadowMode = quality > 1 ? DirectionalLight3D.ShadowMode.Parallel4Splits : DirectionalLight3D.ShadowMode.Parallel2Splits, DirectionalShadowMaxDistance = quality > 1 ? 130 : 60,
        };
        root.AddChild(sun);
        var way = (to - at).Normalized();
        sun.Transform = new Transform3D(Basis.LookingAt(way, Math.Abs(way.Z) > .98f ? Vector3.Up : Vector3.Back), Vector3.Zero);
    }

    public static void Light(ArenaData a, ShaderMaterial r, bool plain, int quality)
    {
        var all = a.Info["lights"].ToList();
        // In the order the light was planned: those that throw shadows first.
        List<J> Of(string kind) => [.. all.Where(l => l["kind"].Str == kind).OrderBy(l => l["shadow"].Bool ? 0 : 1)];
        List<J> skies = Of("sky"), suns = Of("sun"), lamps = Of("lamp");
        List<J> Own(List<J> l) => l.Count < 2 ? l : plain ? [l[^1]] : l[..^1];
        Vector3 C(J l, string k = "color") => V(l[k]) * l["power"].F;
        var sky = Own(skies);
        if (sky.Count > 0) { r.SetShaderParameter("sky_up", sky.Aggregate(Vector3.Zero, (s, l) => s + C(l))); r.SetShaderParameter("sky_down", sky.Aggregate(Vector3.Zero, (s, l) => s + C(l, "ground"))); }
        var sun = Own(suns);
        if (!plain && quality > 0 && Shadow(a) is { } cast)
        {
            sun = [.. sun.Where(l => l.Raw != cast.Raw)];
            r.SetShaderParameter("cast_way", (V(cast["at"]) - V(cast["to"])).Normalized()); r.SetShaderParameter("cast_light", C(cast));
        }
        r.SetShaderParameter("suns", Math.Min(3, sun.Count));
        r.SetShaderParameter("sun_way", Three(sun, l => (V(l["at"]) - V(l["to"])).Normalized()));
        r.SetShaderParameter("sun_light", Three(sun, l => C(l)));
        var lamp = plain ? lamps.Take(7).ToList() : lamps.Take(8).ToList();
        r.SetShaderParameter("lamps", lamp.Count);
        var at = new Vector3[8]; var light = new Vector3[8]; var reach = new Vector3[8];
        for (var i = 0; i < lamp.Count; i++) { at[i] = V(lamp[i]["at"]); light[i] = C(lamp[i]); reach[i] = new(lamp[i]["range"].FOr(1e4f), lamp[i]["decay"].FOr(2), plain ? 0 : lamp[i]["flicker"].F); }
        r.SetShaderParameter("lamp_at", at); r.SetShaderParameter("lamp_light", light); r.SetShaderParameter("lamp_reach", reach);
        static Vector3[] Three(List<J> l, Func<J, Vector3> f) { var v = new Vector3[3]; for (var i = 0; i < Math.Min(3, l.Count); i++) v[i] = f(l[i]); return v; }
    }
}
