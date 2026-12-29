using Godot;

namespace Omnigrave.Tables;

/// <summary>
/// Many short-lived things in one draw call. Each is written once, with its birth and its life, and the shader does the rest: nothing is
/// counted out each frame. When all places are taken the oldest goes. Hidden, and free of cost, while nothing lives.
/// </summary>
sealed class Pool
{
    public readonly MultiMeshInstance3D Node;
    readonly ShaderMaterial _look;
    readonly int _size;
    int _next;
    float _until = -1;

    public Pool(Node3D under, string shader, Mesh mesh, int size, int priority)
    {
        _size = size;
        _look = new ShaderMaterial { Shader = Shaders.File("table/effects/" + shader), RenderPriority = priority };
        Node = new()
        {
            Multimesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = size },
            MaterialOverride = _look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, CustomAabb = new(new(-14, -10, -2), new(28, 20, 12)),
        };
        Reset();
        under.AddChild(Node);
    }

    /// <summary>`tint` as on the screen; its alpha is the strength. Returns the place it took.</summary>
    public int Add(Vector3 x, Vector3 y, Vector3 z, Vector3 at, Color tint, float birth, float life, float kind, float own)
    {
        var i = _next;
        _next = (_next + 1) % _size;
        Set(i, x, y, z, at, tint, birth, life, kind, own);
        return i;
    }
    public void Set(int i, Vector3 x, Vector3 y, Vector3 z, Vector3 at, Color tint, float birth, float life, float kind, float own)
    {
        var m = Node.Multimesh;
        m.SetInstanceTransform(i, new Transform3D(new Basis(x, y, z), at));
        var c = tint.SrgbToLinear();
        // Pale light looks stronger than deep: it is held back, so that no card drowns in it.
        var k = 1 - .42f * c.Luminance;
        c = new(c.R * k, c.G * k, c.B * k, tint.A);
        m.SetInstanceColor(i, c);
        m.SetInstanceCustomData(i, new(birth, life, kind, own));
        _until = Math.Max(_until, birth + life);
    }

    public void Show(float until) => _until = Math.Max(_until, until);

    public bool Tick(float now)
    {
        var lives = now < _until;
        if (Node.Visible != lives) Node.Visible = lives;
        if (lives) _look.SetShaderParameter("now", now);
        return lives;
    }

    public void Reset()
    {
        for (var i = 0; i < _size; i++) Node.Multimesh.SetInstanceCustomData(i, new(-1000, .001f, 0, 0));
        _until = -1; _next = 0; Node.Visible = false;
    }
}
