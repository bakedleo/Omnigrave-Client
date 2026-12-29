using Godot;

namespace Omnigrave.Screens;

/// <summary>A real coin in a small stage of its own: thick, with a milled edge, gold on the first player's side and silver on the other's. It is thrown when <see cref="At"/> starts to grow.</summary>
public partial class Coin : Control
{
    /// <summary>How much of its flight is over, 0 to 1. After that <see cref="Rest"/> tells for how long it has lain there.</summary>
    public float At, Rest;
    readonly string _a, _b;
    readonly int _winner;
    SubViewport _stage = null!;
    Node3D _coin = null!;

    public Coin() : this("", "", 0) { }
    public Coin(string a, string b, int winner)
    {
        (_a, _b, _winner) = (a, b, winner);
        CustomMinimumSize = new(124, 172); SizeFlagsVertical = SizeFlags.ShrinkCenter; MouseFilter = MouseFilterEnum.Ignore;
    }

    static ShaderMaterial Metal(Color tint, bool struck)
    {
        var m = new ShaderMaterial { Shader = Shaders.File("table/coin") };
        m.SetShaderParameter("tint", tint);
        m.SetShaderParameter("struck", struck ? 1f : 0f);
        return m;
    }

    public override void _Ready()
    {
        _stage = new() { TransparentBg = true, OwnWorld3D = true, HandleInputLocally = false, GuiDisableInput = true, AudioListenerEnable3D = false, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        _stage.AddChild(new Camera3D { Fov = 26, Near = .5f, Far = 30, Position = new(0, 0, 7.4f), Current = true });
        _stage.AddChild(_coin = Make(_a, _b));
        AddChild(_stage);
        AddChild(new TextureRect { Texture = _stage.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore }.Fill());
        Fit();
        Resized += Fit;
        Turn();
    }

    void Fit()
    {
        // As many dots as the screen shows it with.
        var scale = GetViewport().GetScreenTransform().Scale.X * GetGlobalTransformWithCanvas().Scale.X;
        _stage.Size = new Vector2I(Math.Max(16, (int)(Size.X * scale)), Math.Max(16, (int)(Size.Y * scale)));
    }

    public static Node3D Make(string a, string b)
    {
        var coin = new Node3D();
        Color gold = new("e6ad3c"), silver = new("b4c0ce");
        var mesh = new ArrayMesh();
        Face(mesh, 1); Edge(mesh); Face(mesh, -1);
        mesh.SurfaceSetMaterial(0, Metal(gold, true)); mesh.SurfaceSetMaterial(1, Metal(gold, false)); mesh.SurfaceSetMaterial(2, Metal(silver, true));
        coin.AddChild(new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        foreach (var (name, side) in new[] { (a, 1), (b, -1) })
        {
            if (name == "") continue;
            var letter = new TextMesh { Text = name[..1].ToUpperInvariant(), Font = Look.Display(800), FontSize = 64, PixelSize = .0135f, Depth = .05f, CurveStep = 1, Material = Metal(side > 0 ? new("6e4510") : new("3a4657"), false) };
            // It is thrown over its upper edge: what is up on the back is down on the front.
            coin.AddChild(new MeshInstance3D { Mesh = letter, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = new(0, 0, side * (High + .012f)), Rotation = new(side > 0 ? 0 : Mathf.Pi, 0, 0) });
        }
        return coin;
    }

    const float High = .070f, Lip = .105f;
    const int Round = 128;
    static void Face(ArrayMesh to, int side)
    {
        // From the middle out: the field, the step up to the lip, the lip, its rounded shoulder.
        (float R, float Z, float Out)[] line = [(0, High, 0), (.80f, High, 0), (.80f, High, -.75f), (.835f, Lip, -.75f), (.835f, Lip, 0), (.945f, Lip, 0), (.975f, Lip - .012f, .6f), (1, Lip - .04f, 1.4f)];
        Lathe(to, line, side, false);
    }
    static void Edge(ArrayMesh to) => Lathe(to, [(1, Lip - .04f, 9), (1, -Lip + .04f, 9)], 1, true);

    static void Lathe(ArrayMesh to, (float R, float Z, float Out)[] line, int side, bool milled)
    {
        var (at, turn, index) = (new List<Vector3>(), new List<Vector3>(), new List<int>());
        var steps = milled ? Round * 2 : Round;
        for (var i = 0; i < steps; i++)
            for (var end = 0; end < 2; end++)
            {
                var a = (i + end) * Mathf.Tau / steps;
                // The grooves of the edge: every other strip leans the other way.
                var lean = milled ? a + (i % 2 == 0 ? .55f : -.55f) : a;
                foreach (var (r, z, slope) in line)
                {
                    at.Add(new(r * MathF.Cos(a), r * MathF.Sin(a), z * side));
                    turn.Add(new Vector3(slope * MathF.Cos(lean), slope * MathF.Sin(lean), milled ? 0 : side).Normalized());
                }
            }
        var n = line.Length;
        for (var i = 0; i < steps; i++)
            for (var k = 0; k + 1 < n; k++)
            {
                int p = i * 2 * n + k, q = p + n;
                index.AddRange(side > 0 ? [p, q, p + 1, q, q + 1, p + 1] : [p, p + 1, q, q, p + 1, q + 1]);
            }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = at.ToArray(); arrays[(int)Mesh.ArrayType.Normal] = turn.ToArray(); arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        to.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    }

    /// <summary>Puts it where its flight is now.</summary>
    public void Turn()
    {
        if (_coin is null) return;
        // Up and down as gravity has it; it turns evenly in the air and comes down flat, with a last tremble.
        var up = 4 * At * (1 - At);
        var turn = At * (Mathf.Tau * 5 + _winner * Mathf.Pi);
        var shake = At >= 1 ? MathF.Exp(-Rest * 7) * MathF.Sin(Rest * 34) * .30f : 0;
        var sway = .16f * MathF.Sin(At * Mathf.Pi);
        _coin.Transform = new(new Basis(new Quaternion(Vector3.Back, sway) * new Quaternion(Vector3.Up, sway * 1.4f + shake * .7f) * new Quaternion(Vector3.Left, turn + shake)),
            new(0, -.42f + .74f * up, .8f * up));
        QueueRedraw();
    }

    // Its shadow, on the panel under it.
    public override void _Draw()
    {
        var up = 4 * At * (1 - At);
        for (var i = 0; i < 4; i++)
        {
            DrawSetTransform(new(Size.X / 2, Size.Y - 13), 0, new(1 - .35f * up - i * .08f, .15f - i * .015f));
            DrawCircle(Vector2.Zero, 46, Colors.Black.A(.13f * (1 - .55f * up)), true, -1, true);
        }
    }
}
