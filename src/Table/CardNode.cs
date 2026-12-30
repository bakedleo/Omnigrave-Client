using Godot;

namespace Omnigrave.Tables;

/// <summary>Where a card is, in table axes: its middle, how it is turned, its height.</summary>
public struct Pose(Vector3 at, Quaternion turn, float size)
{
    public Vector3 At = at;
    public Quaternion Turn = turn;
    public float Size = size;
    public readonly Pose To(Pose b, float k) => new(At.Lerp(b.At, k), Turn.Slerp(b.Turn, k), Mathf.Lerp(Size, b.Size, k));
}

/// <summary>One card in the 3D world: the sheet with its picture and back, the light round it and the words beside it.</summary>
public partial class CardNode : Node3D
{
    public Piece Piece { get; private set; } = null!;
    public string Key => Piece.Key;
    /// <summary>Where it is now.</summary>
    public Pose Now;
    public bool Placed;
    /// <summary>Where it lies when nothing moves. Hands ask the table each frame.</summary>
    public Pose Rest;
    public Berth? Berth;

    // On its way.
    public Pose From;
    public double Start = -1;
    public float Time, Arc;
    /// <summary>The highest thing on its way.</summary>
    public float Over_;
    /// <summary>How far its shadow has gone: 1 while the card is only dust.</summary>
    internal float Faint;
    public bool Flying => Start >= 0;
    // A push of an attack, on top of the pose.
    public Vector3 Push, PushFrom, PushTo;
    public double PushStart = -1;
    public float PushTime;
    public Action? PushThen;
    /// <summary>How far its lowest corner reaches below its middle.</summary>
    float Dip(Quaternion q) => (Math.Abs((q * Vector3.Right).Z) * _table.Layout.Aspect + Math.Abs((q * Vector3.Up).Z)) / 2;
    /// <summary>Where it is after a part of its way. While it turns over it is lifted by as much as its edge hangs down, so that it never cuts into the table or into what lies on it.</summary>
    public Pose Way(float e)
    {
        var p = From.To(Rest, e);
        var hangs = Math.Max(0, Dip(p.Turn) - Mathf.Lerp(Dip(From.Turn), Dip(Rest.Turn), e)) * p.Size;
        // Up over what lies on the way soon, and down only at its end.
        float up = Mathf.SmoothStep(0, .22f, e), down = Mathf.SmoothStep(0, .22f, 1 - e), bow = MathF.Sin(MathF.PI * e) * Arc;
        var floor = Math.Max(p.At.Z, Math.Min(Mathf.Lerp(From.At.Z, Math.Max(Over_, From.At.Z), up), Mathf.Lerp(Rest.At.Z, Math.Max(Over_, Rest.At.Z), down)));
        p.At.Z = floor + MathF.Sqrt(bow * bow + hangs * hangs);
        return p;
    }
    /// <summary>For tests: how deep its lowest corner is under `z`.</summary>
    public float Under(float z) => z - (Now.At.Z - Dip(Now.Turn) * Now.Size);

    // Its place in the fan, as it glides.
    public float FanAt = -1, FanOf, Lift;
    /// <summary>What it looks like once it has landed, when it still shows the old.</summary>
    public Piece? Later;

    readonly TableView _table;
    public readonly MeshInstance3D Sheet;
    readonly MeshInstance3D _glow;
    readonly ShaderMaterial _look;
    Label3D? _title, _note, _marks, _steps, _name;
    Label3D? _hurt, _guard;
    bool _cut;
    string _shown = "?", _backed = "?";

    public CardNode() { _table = null!; Sheet = _glow = null!; _look = null!; }
    public CardNode(TableView table)
    {
        _table = table;
        _look = new ShaderMaterial { Shader = Shaders.File("table/card") };
        Sheet = new MeshInstance3D { Mesh = table.Sheet, MaterialOverride = _look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = 1 };
        _glow = new MeshInstance3D { Mesh = table.GlowSheet, MaterialOverride = table.GlowLook, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, SortingOffset = .1f };
        AddChild(Sheet);
        AddChild(_glow);
    }

    public bool FaceDown => Piece.Down;
    public bool Hand => Piece.Zone == "hand";

    public void Wear(Piece p)
    {
        Piece = p;
        _look.SetShaderParameter("dim", p.Dim ? 1f : 0f);
        _look.SetShaderParameter("finish", (float)_table.Finish);
        Front(p.Down ? "" : p.Image, p.Down ? "" : p.Small);
        Back(p.Back == "" ? _table.Back : p.Back);
        Stack();
        Light();
        Words();
    }

    /// <summary>Its height over the table, as a part of its size: a pile is as high as its cards.</summary>
    public float Thick => _table.Layout.Thin * Math.Max(1, Piece.Count);

    MultiMeshInstance3D? _stack;
    int _high = -1;
    /// <summary>
    /// A pile is made of single cards, one for each it holds, never quite straight. This one is its real top card. The cards below show the back
    /// or the picture of the top one, so nothing about them can be seen. Each keeps its place while others come and go.
    /// </summary>
    void Stack()
    {
        int n = Math.Max(1, Piece.Count), up = Piece.Down ? -1 : 1;
        var thin = _table.Layout.Thin;
        var seed = Piece.Zone.Length * 37 + Piece.Side * 11 + (Piece.Zone.Length > 0 ? Piece.Zone[0] : 0);
        Transform3D Card(int i)
        {
            float R(int k) { var h = MathF.Sin((seed + i * 7.13f + k * 31.7f) * 12.9898f) * 43758.547f; return (h - MathF.Floor(h)) * 2 - 1; }
            // Most lie well, every ninth or so sticks out a little.
            var loose = n == 1 ? 0 : R(3) > .78f ? 2.4f : 1;
            return new(new Basis(Vector3.Back, R(0) * .009f * loose), new(R(1) * .0055f * loose, R(2) * .0045f * loose, up * (i + .5f) * thin));
        }
        Sheet.Transform = Card(n - 1);
        if (_high == n * up && _stack?.Multimesh.Mesh == _table.Sheet) return;
        _high = n * up;
        if (n == 1) { if (_stack is not null) _stack.Visible = false; return; }
        if (_stack is null) AddChild(_stack = new() { MaterialOverride = _look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Multimesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true } });
        _stack.Visible = true;
        var m = _stack.Multimesh;
        m.Mesh = _table.Sheet;
        if (m.InstanceCount < n - 1) m.InstanceCount = Math.Max(n + 7, m.InstanceCount);
        m.VisibleInstanceCount = n - 1;
        for (var i = 0; i < m.InstanceCount; i++) { m.SetInstanceTransform(i, Card(i)); m.SetInstanceCustomData(i, new(MathF.Abs(MathF.Sin(i * 91.7f + seed)), 1, 0, 0)); }
    }

    async void Front(string image, string small)
    {
        var id = image + small;
        if (_shown == id && (id != "" || Piece.Down)) return;
        _shown = id;
        var fine = image != "" && (Hand || _table.Fine) ? image : small == "" ? image : small;
        var had = image == "" ? null : Art.Had(image) ?? Art.Had(small);
        // A card that is turned down keeps its picture until it has turned. An open one without a picture, such as a token, shows its name.
        if (image == "") { if (!Piece.Down) Set("front", "has_front", null); return; }
        Set("front", "has_front", had);
        if (had is null && small != "")
        {
            had = await Art.Get(small);
            if (!IsInstanceValid(this) || _shown != id) return;
            if (had is not null) Set("front", "has_front", had);
        }
        // The large one, also where the small one could not be had.
        if ((fine != small || had is null) && await Art.Get(image) is { } full && IsInstanceValid(this) && _shown == id) Set("front", "has_front", full);
    }

    async void Back(string path)
    {
        if (_backed == path) return;
        _backed = path;
        Set("back", "has_back", path == "" ? null : Art.Had(path));
        if (path != "" && await Art.Get(path) is { } t && IsInstanceValid(this) && _backed == path) Set("back", "has_back", t);
    }

    void Set(string name, string has, Texture2D? t)
    {
        _look.SetShaderParameter(has, t is null ? 0f : 1f);
        if (t is not null) _look.SetShaderParameter(name, t);
        if (name == "front") Named(t is null && !Piece.Down);
    }

    // A card without a picture shows its name.
    void Named(bool on)
    {
        if (on && Piece.Name != "")
        {
            _name ??= Word(.075f, Look.Far("cinzel", 700), new("f0cf86"), .0f);
            _name.Text = Piece.Name;
            // A long word gets smaller letters instead of a break.
            var (room, most) = (_table.Layout.Aspect * .8f, Piece.Name.Split(' ', '-').Max(w => _name.Font.GetStringSize(w + "-", fontSize: _name.FontSize).X));
            _name.PixelSize = Math.Min(.075f / _name.FontSize * 1.36f, room / most);
            _name.Width = room / _name.PixelSize;
            _name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            // At the head of the card, as on a printed one.
            _name.VerticalAlignment = VerticalAlignment.Top;
            _name.Position = new(0, .41f, Thick + .003f);
            _name.Visible = true;
        }
        else if (_name is not null) _name.Visible = false;
    }

    // ---- the light round it ----
    public bool Over { get; set { if (field != value) { field = value; Light(); } } }
    void Light()
    {
        var p = Piece;
        var (tint, power, beat) = p.Picked ? (Look.Felt("gold-hi"), 1.25f, 0f)
            : p.Attacking ? (Look.Felt("red2"), 1.1f, .6f)
            : p.Defending ? (Look.Felt("red2"), .95f, 1f)
            : p.Hint ? (Look.Felt("violet"), 1.1f, .6f)
            : p.Ready ? (Look.Felt("gold2"), Over ? 1.15f : .85f, Over ? 0 : .5f)
            : (Look.Felt("gold"), 0f, 0f);
        _glow.Visible = power > 0;
        if (power <= 0) return;
        _glow.SetInstanceShaderParameter("tint", tint);
        _glow.SetInstanceShaderParameter("power", power);
        _glow.SetInstanceShaderParameter("beat", Settings.Motion ? beat : 0);
        // Round the foot of a pile, however high it is.
        _glow.Position = new(0, 0, Piece.Count > 1 ? Piece.Down ? -.003f : .003f : Thick * (Piece.Down ? -.5f : .5f));
    }

    // ---- the words beside it ----
    Label3D Word(float tall, Font font, Color color, float line)
    {
        const int px = 48;
        var l = new Label3D { Font = font, FontSize = px, PixelSize = tall / px * 1.36f, Modulate = color, OutlineSize = line > 0 ? (int)(px * line) : 0, OutlineModulate = new(0, 0, 0, .85f), Shaded = false, DoubleSided = false, AlphaCut = Label3D.AlphaCutMode.Disabled, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, SortingOffset = .4f };
        AddChild(l);
        return l;
    }

    void Words()
    {
        var p = Piece;
        var cut = p.Engraved || _table.Layout.Zones.GetValueOrDefault(p.Zone)?.Pile == true;
        if (cut != _cut) { _cut = cut; _title?.QueueFree(); _title = null; }
        Say(ref _title, p.Zone == "hand" ? "" : p.Title.Replace(" / ", "/"), () => _table.Words(this, cut));
        Say(ref _hurt, p.Zone == "hand" ? "" : p.Hurt, () => { var l = _table.Words(this, cut); l.Modulate = Look.Felt("red2").Lightened(.15f); return l; });
        Say(ref _guard, p.Guard == 0 || p.Zone == "hand" ? "" : p.Guard.ToString(), Shield);
        Say(ref _marks, p.Down && p.Marks.Count == 0 ? "" : string.Join("   ", p.Marks), () => _table.Words(this, false, .14f));
        Say(ref _steps, p.Steps.Count == 0 ? "" : string.Join(" ", p.Steps), () => Word(.27f, Look.Far("cinzel", 700), Look.Felt("gold-hi"), .34f));
        Say(ref _note, p.Note, () => Word(.15f, Look.Far("inter", 700), Colors.White, .34f));
        if (_note is not null) _note.Modulate = p.NoteTone > 0 ? Look.Felt("green").Lightened(.3f) : p.NoteTone < 0 ? Look.Felt("red2").Lightened(.2f) : Colors.White;
    }

    /// <summary>A number on a small shield. The shield hangs on the number and goes with it.</summary>
    Label3D Shield()
    {
        var l = Word(.15f, Look.Far("inter", 800), new Color("16202c"), 0);
        l.SortingOffset = .5f;
        foreach (var (tone, grow, z) in new[] { (new Color("0c1118"), .028f, -.004f), (new Color("c8d6e6"), 0f, -.002f) })
        {
            var m = new ImmediateMesh();
            m.SurfaceBegin(Mesh.PrimitiveType.Triangles);
            // Half a shield, from the middle of its upper edge down to the point.
            Vector2[] half = [new(0, .135f), new(.055f, .118f), new(.115f, .105f), new(.112f, -.01f), new(.085f, -.075f), new(.045f, -.118f), new(0, -.145f)];
            Vector3 At(Vector2 p, int side) { var o = p + (p with { Y = p.Y + .01f }).Normalized() * grow; return new(o.X * side, o.Y, 0); }
            for (var i = 1; i < half.Length; i++)
                foreach (var side in new[] { 1, -1 })
                    foreach (var p in new[] { default, At(half[i - 1], side), At(half[i], side) }) m.SurfaceAddVertex(p);
            m.SurfaceEnd();
            l.AddChild(new MeshInstance3D
            {
                Mesh = m, Position = new(0, 0, z), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, SortingOffset = z < -.003f ? .4f : .45f,
                MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = tone, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
            });
        }
        return l;
    }
    /// <summary>The room a shield takes after the words.</summary>
    const float ShieldWide = .31f;

    static void Say(ref Label3D? l, string text, Func<Label3D> make)
    {
        if (text == "") { if (l is not null) l.Visible = false; return; }
        l ??= make();
        if (l.Text != text) l.Text = text;
        l.Visible = true;
    }

    /// <summary>Puts the node where Now says, with the words upright for the viewer beside it.</summary>
    public void Pose_()
    {
        var at = Now.At + Push;
        var turn = Now.Turn;
        if (Push != default && !Hand) turn = new Quaternion(Vector3.Back, Math.Clamp(-Push.X * .09f, -.35f, .35f)) * turn;
        Transform = new Transform3D(new Basis(turn).Scaled(Vector3.One * Now.Size), at);
        if (Berth is not { } b) { Hide(_title); Hide(_hurt); Hide(_guard); Upright(_steps, default, .02f); Hide(_note); if (_marks is not null) _marks.Visible = false; return; }
        var still = !Flying;
        if (_title is not null && Piece.Title != "")
        {
            _title.Visible = still;
            if (_hurt is not null) _hurt.Visible = still && Piece.Hurt != "";
            if (_guard is not null) _guard.Visible = still && Piece.Guard > 0;
            if (still)
            {
                var tall = _cut ? 0 : .02f;
                float x = Middle(b), y = Line(b);
                float first = Wide(_title), last = _hurt is { Visible: true } ? Wide(_hurt) : 0;
                // Numbers of cards that lie close together stay apart.
                var fit = Fit;
                (first, last) = (first * fit, last * fit);
                if (_guard is { Visible: true })
                {
                    x -= ShieldWide * fit / 2;
                    Flat(_guard, new(x + (first + last) / 2 + ShieldWide * .56f * fit, y, .012f + tall), fit);
                }
                if (_hurt is { Visible: true })
                {
                    Flat(_title, new(x - last / 2, y, .006f + tall), fit);
                    Flat(_hurt, new(x + first / 2, y, .006f + tall), fit);
                }
                else Flat(_title, new(x, y, .006f + tall), fit);
            }
        }
        var top = Thick * Now.Size + .02f;
        Upright(_steps, default, top + .03f);
        if (_note is { Visible: true }) Flat(_note, Now.At + Push + new Vector3(0, b.Size * .12f, top + .03f), Within(_note, b));
        if (_marks is not null && Piece.Marks.Count > 0)
        {
            _marks.Visible = still;
            if (still) Flat(_marks, new(b.X, Counted(b), .026f), _markFit);
        }
    }

    /// <summary>Where the words beside it have their middle: under the card, unless the screen would cut them off there.</summary>
    float Middle(Berth b) => _table.Inside(b.X, Breadth * Fit / 2);
    /// <summary>How far up the table the words beside it stand.</summary>
    float Line(Berth b)
    {
        var pile = Piece.Count > 1 || _table.Layout.Zones.GetValueOrDefault(Piece.Zone)?.Pile == true;
        var room = Math.Max(b.Room, Piece.Turned ? 0 : b.Size);
        // Words of the far side stand behind their card, a high pile hides a little more of the felt there.
        var rise = Piece.Side < 0 ? Thick * b.Size * .75f : 0;
        return (b.Room > 0 ? b.PlaceY : b.Y) - Piece.Side * ((b.Room > 0 ? room : Piece.Turned ? b.Size * _table.Layout.Aspect : b.Size) / 2 + (pile ? .16f : .135f)) + rise;
    }
    /// <summary>The room its words take: their middle and half their width. No width without words.</summary>
    public IEnumerable<Vector3> Said
    {
        get
        {
            if (Berth is not { } b) yield break;
            if (Piece.Title != "") yield return new(Middle(b), Line(b), Breadth * Fit / 2);
            if (Piece.Marks.Count > 0 && _marks is not null) { var y = Counted(b); yield return new(b.X, y, Wide(_marks) * _markFit / 2); }
        }
    }

    static void Hide(Label3D? l) { if (l is not null) l.Visible = false; }
    /// <summary>A word at a place of the table, whatever way the card is turned.</summary>
    void Flat(Label3D l, Vector3 at, float size = 1) => l.Transform = Transform.AffineInverse() * new Transform3D(Basis.Identity.Scaled(Vector3.One * size), at);
    /// <summary>How large the words beside it are, where others stand close.</summary>
    public float Fit = 1;
    /// <summary>Its words name a place, as those of every pile do.</summary>
    public bool Cut => _cut;
    /// <summary>How wide they are at their full size.</summary>
    public float Breadth => (_title is null ? 0 : Wide(_title)) + (_hurt is null || Piece.Hurt == "" ? 0 : Wide(_hurt)) + (Piece.Guard > 0 ? ShieldWide : 0);
    /// <summary>Smaller when the words on the card would run over its edge or into those on the next one.</summary>
    float Within(Label3D l, Berth b)
    {
        var (room, wide) = (Math.Min(b.Near, b.Size * (Piece.Turned ? 1 : _table.Layout.Aspect)) * .92f, l.Text.Split('\n').Max(t => l.Font.GetStringSize(t, fontSize: l.FontSize).X) * l.PixelSize);
        return Math.Clamp(room / Math.Max(wide, .01f), .4f, 1);
    }
    /// <summary>What lies on it stands on the felt across from its numbers: in words where they fit, else in signs.</summary>
    float Counted(Berth b)
    {
        // The room between it and the next one, of which it takes its half.
        var room = Math.Min(b.Near * .94f, b.Size * _table.Layout.Aspect * 1.5f);
        var text = string.Join("   ", Piece.Marks);
        float Of(string t) => _marks!.Font.GetStringSize(t, fontSize: _marks.FontSize).X * _marks.PixelSize;
        if (Piece.Brief.Count > 0 && Of(text) * .8f > room) text = string.Join("  ", Piece.Brief);
        if (_marks!.Text != text) _marks.Text = text;
        _markFit = Math.Clamp(room / Math.Max(Of(text), .01f), .4f, 1);
        return b.Y + Piece.Side * ((Piece.Turned ? b.Size * _table.Layout.Aspect : b.Size) / 2 + .11f);
    }
    float _markFit = 1;
    static float Wide(Label3D l) => l.Font.GetStringSize(l.Text, fontSize: l.FontSize).X * l.PixelSize;
    void Upright(Label3D? l, Vector3 off, float z) { if (l is { Visible: true }) Flat(l, Now.At + Push + off + new Vector3(0, 0, z)); }
}
