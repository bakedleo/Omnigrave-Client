using Godot;

namespace Omnigrave.Arenas;

/// <summary>
/// Where an arena is drawn for the first time, unseen and very small, a few things in each frame. The device makes its drawing programs and takes the
/// shapes and pictures then, which would hold up everything else if it all came at once. Afterwards the arena stands on the table without a wait.
/// </summary>
static class Backstage
{
    static readonly HashSet<ulong> Seen = [];
    static bool _table;
    /// <summary>An arena is being drawn for the first time.</summary>
    public static bool Busy => _busy > 0;
    static int _busy;

    public static async Task Rehearse(ArenaView v)
    {
        if (App.It is not { } app || !app.IsInsideTree() || DisplayServer.GetName() == "headless") return;
        var stage = new SubViewport { Size = new(64, 64), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, HandleInputLocally = false, GuiDisableInput = true, AudioListenerEnable3D = false };
        ArenaView.Shape(stage, v.Quality);
        ArenaView.Shadows(v.Quality);
        // So far up that the whole room lies before it.
        stage.AddChild(new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 900, Near = 1, Far = 4000, Position = new(0, 1500, 0), RotationDegrees = new(-90, 0, 0), Current = true });
        var things = Things(v).Where(t => t.Visible).OrderBy(t => Look(t)?.GetInstanceId() ?? 0).ToList();
        var drawn = things.ToDictionary(t => t, Look);
        foreach (var t in things) t.Visible = false;
        // The device begins on the drawing programs of everything that has a shape, seen or not: so each gets its shape back with its turn.
        Dictionary<GeometryInstance3D, Resource> shapes = [];
        foreach (var t in things)
            if (t is MeshInstance3D { Mesh: { } m } i) { shapes[t] = m; i.Mesh = null; }
            else if (t is MultiMeshInstance3D { Multimesh: { } all } many) { shapes[t] = all; many.Multimesh = null; }
        void Enter(GeometryInstance3D t)
        {
            if (!shapes.Remove(t, out var shape)) return;
            if (t is MeshInstance3D i) i.Mesh = (Mesh)shape; else ((MultiMeshInstance3D)t).Multimesh = (MultiMesh)shape;
        }
        v.ProcessMode = Node.ProcessModeEnum.Disabled;
        v.Unseen = true;
        stage.AddChild(v);
        app.AddChild(stage);
        _busy++;
        try
        {
            var (room, began) = (0, Engine.GetProcessFrames());
            Stages.Tell("arena", $"{things.Count} parts, {drawn.Values.Distinct().Count()} looks");
            // As many at once as the device takes without a slower frame.
            var (many, looks, first, quick, at) = (6, 1, 0, double.MaxValue, System.Diagnostics.Stopwatch.GetTimestamp());
            foreach (var t in things)
            {
                var news = drawn[t] is { } look && Seen.Add(look.GetInstanceId());
                if (news) first++;
                if (first > looks || ++room > many)
                {
                    if (!await Frame(app, v)) return;
                    var took = System.Diagnostics.Stopwatch.GetElapsedTime(at).TotalMilliseconds;
                    at = System.Diagnostics.Stopwatch.GetTimestamp();
                    quick = Math.Min(quick, took);
                    (many, looks) = took < quick * 1.5 + 4 ? (Math.Min(many * 2, 48), Math.Min(looks + 1, 4)) : (6, 1);
                    (room, first) = (1, news ? 1 : 0);
                }
                Enter(t);
                t.Visible = true;
            }
            if (!_table)
            {
                _table = true;
                foreach (var t in Table()) { stage.AddChild(t); if (!await Frame(app, v)) return; }
            }
            for (var i = 0; i < 3; i++) if (!await Frame(app, v)) return;
            Stages.Tell("arena", $"drawn once in {Engine.GetProcessFrames() - began} frames");
        }
        finally
        {
            _busy--;
            if (GodotObject.IsInstanceValid(v))
            {
                stage.RemoveChild(v);
                foreach (var t in things) { Enter(t); t.Visible = true; }
                v.ProcessMode = Node.ProcessModeEnum.Inherit;
                v.Unseen = false;
            }
            stage.QueueFree();
        }
    }

    static async Task<bool> Frame(App app, ArenaView v)
    {
        await app.ToSignal(app.GetTree(), SceneTree.SignalName.ProcessFrame);
        return GodotObject.IsInstanceValid(v);
    }

    static IEnumerable<GeometryInstance3D> Things(Node n) => n.GetChildren().SelectMany(k => k is GeometryInstance3D g ? Things(k).Prepend(g) : Things(k));

    static Shader? Look(GeometryInstance3D g) => ((g.MaterialOverride ?? g switch
    {
        MeshInstance3D { Mesh: { } m } i when m.GetSurfaceCount() > 0 => i.GetActiveMaterial(0),
        MultiMeshInstance3D { Multimesh.Mesh: { } m } when m.GetSurfaceCount() > 0 => m.SurfaceGetMaterial(0),
        _ => null
    }) as ShaderMaterial)?.Shader;

    /// <summary>What every table and battle draws with, so that the first card and the first strike find it ready.</summary>
    public static IEnumerable<GeometryInstance3D> Table()
    {
        yield return new Label3D { Name = "Words", Text = "1", OutlineSize = 9, Shaded = false, DoubleSided = false, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
        foreach (var name in "card coin glow mat shade slots tracery effects/curtain effects/ghost effects/lens effects/ribbon effects/shards effects/sign effects/spark effects/veil effects/battle effects/swell effects/solid".Split(' '))
        {
            var look = new ShaderMaterial { Shader = Shaders.File("table/" + name) };
            if (name is not ("shade" or "slots" or "tracery" or "effects/spark" or "effects/sign" or "effects/battle" or "effects/swell" or "effects/ribbon" or "effects/curtain")) yield return new MeshInstance3D { Mesh = new QuadMesh(), MaterialOverride = look };
            else
            {
                var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, UseColors = name is not ("shade" or "slots"), Mesh = new QuadMesh(), InstanceCount = 1 };
                many.SetInstanceTransform(0, Transform3D.Identity);
                yield return new MultiMeshInstance3D { Multimesh = many, MaterialOverride = look };
            }
        }
    }
}
