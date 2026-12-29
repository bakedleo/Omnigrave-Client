using Godot;

namespace Omnigrave.Arenas;

/// <summary>
/// Astral Meridian: the mess of a spaceship that turns slowly in the sky of a ringed planet, and as a miniature an outpost on its moon.
/// The sky has axes of its own; <see cref="Tick"/> turns it, and with it the sunlight that walks through the room.
/// </summary>
public sealed partial class Astral : Place
{
    public override Dictionary<string, string> Surfaces
    {
        get
        {
            Dictionary<string, string> r = new() { ["deck"] = "arenas/astral_deck" };
            foreach (var shape in "box pad rod ring ball bead mast line barrel".Split(' ')) foreach (var m in "plate vinyl metal bare".Split(' ')) r[$"{shape}-{m}"] = "arenas/astral_enamel";
            (r["fish-body"], r["fish-fin"], r["dino-body"], r["dino-head"], r["dino-chin"]) = ("arenas/astral_fish", "arenas/astral_fin", "arenas/astral_dino", "arenas/astral_dino_head", "arenas/astral_dino_head");
            return r;
        }
    }

    /// <summary>One turn of the ship takes ten minutes.</summary>
    const double Round = 600;
    static Vector3 At(float around, float up) => new(MathF.Sin(around) * MathF.Cos(up), MathF.Cos(around) * MathF.Cos(up), MathF.Sin(up));
    static readonly Vector3 Sun = At(1.72f, .42f), Planet = At(-.15f, -.5f), Pole = new Vector3(.62f, -.2f, .76f).Normalized();
    const float Far = 1.8f;

    ArenaView _v = null!;
    bool _mini;
    readonly List<ShaderMaterial> _sky = [], _room = [], _lit = [];
    Vector3[] _lamps = [];

    public override void Build(ArenaView v)
    {
        _v = v;
        _mini = v.Data.Mini;
        Space();
        Traffic();
        if (!_mini) Cabin();
        Dust();
        new Reach().Passing(0x2a4f86).Motes(8, Reach.Down(.9f), .03f, 0x5f86c8, 0xcfe2ff, .55f).Show(v);
        Tick(v.Time);
    }

    public override void Tick(double time)
    {
        var a = (float)(time % Round / Round * Math.Tau);
        var turn = _mini ? new Basis(new Vector3(1, 0, 0), .75f) : new Basis(new Vector3(1, 0, 0), .1f * MathF.Sin(a)) * new Basis(new Vector3(0, 1, 0), .07f * MathF.Sin(a * 2)) * new Basis(new Vector3(0, 0, 1), -a);
        foreach (var m in _sky) m.SetShaderParameter("turn", turn);
        Fly(time, turn);
        if (_mini) return;
        Vector3 sun = turn * Sun, planet = turn * Planet;
        var eye = _v.GetViewport()?.GetCamera3D()?.GlobalPosition ?? new(0, 6.6f, 13.5f);
        foreach (var m in _room) { m.SetShaderParameter("sun", sun); m.SetShaderParameter("planet", planet); m.SetShaderParameter("seat_eye", new Vector3(eye.X, -eye.Z, eye.Y)); }
        // The planet's own light comes in where the planet is.
        if (_lamps.Length > 5)
        {
            var way = new Vector2(planet.X, planet.Y).Normalized() * 27;
            _lamps[5] = new(way.X, way.Y, 2);
            foreach (var m in _lit) m.SetShaderParameter("lamp_at", _lamps);
        }
    }

    // ---- The room ----

    void Cabin()
    {
        var info = _v.Data.Info;
        _lamps = new Vector3[8];
        var i = 0;
        foreach (var l in info["lights"]) if (l["kind"].Str == "lamp" && i < 8) _lamps[i++] = V(l["at"]);
        foreach (var m in Painted(_v.World))
        {
            var code = m.Shader.Code;
            if (code.Contains("astral_deck") || code.Contains("astral_enamel")) _room.Add(m);
            if (code.Contains("paint.gdshaderinc") && !code.Contains("define PLAIN")) _lit.Add(m);
        }

        var screens = info["own"]["screens"].ToList();
        var to = new List<float>();
        var k = 0;
        foreach (var s in screens)
        {
            Vector3 x = V(s["x"]), y = V(s["y"]);
            Row(to, new Transform3D(x, y, x.Cross(y).Normalized(), V(s["at"])), null, new(s["kind"].F == 2 && k % 3 == 0 ? 5 : s["kind"].F, s["hue"].F, s["seed"].F, 1));
            k++;
        }
        _v.Put(Set(new QuadMesh(), new() { Shader = Shaders.File("arenas/astral_screens") }, to, false, screens.Count));

        var blink = info["own"]["blinkers"];
        to.Clear();
        k = 0;
        foreach (var b in blink["list"])
        {
            var n = b.Floats;
            Row(to, new Transform3D(new(n[0], n[1], n[2]), new(n[3], n[4], n[5]), new(n[6], n[7], n[8]), new(n[9], n[10], n[11])), Root(n[12], n[13], n[14]), new(.25f + .4f * (k * .61f % 1), .4f + .25f * (k * .37f % 1), k * .43f % 1, 0));
            k++;
        }
        _v.Put(Set(new BoxMesh(), new() { Shader = Shaders.File("arenas/astral_lights") }, to, true, k));
    }

    static IEnumerable<ShaderMaterial> Painted(Node root)
    {
        foreach (var n in root.FindChildren("*", "GeometryInstance3D", true, false))
        {
            var mesh = n switch { MeshInstance3D a => a.Mesh, MultiMeshInstance3D b => b.Multimesh.Mesh, _ => null };
            if (mesh is ArrayMesh && mesh.SurfaceGetMaterial(0) is ShaderMaterial m) yield return m;
        }
    }

    static Vector3 V(J v) => new(v[0].F, v[1].F, v[2].F);
    static Color Root(float r, float g, float b) => new(MathF.Sqrt(r), MathF.Sqrt(g), MathF.Sqrt(b));

    static void Row(List<float> to, Transform3D t, Color? c, Color own)
    {
        var b = t.Basis;
        to.AddRange([b.X.X, b.Y.X, b.Z.X, t.Origin.X, b.X.Y, b.Y.Y, b.Z.Y, t.Origin.Y, b.X.Z, b.Y.Z, b.Z.Z, t.Origin.Z]);
        if (c is { } k) to.AddRange([k.R, k.G, k.B, k.A]);
        to.AddRange([own.R, own.G, own.B, own.A]);
    }

    static MultiMeshInstance3D Set(Mesh mesh, ShaderMaterial m, List<float> to, bool colours, int n, int order = 0) => new()
    {
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = colours, UseCustomData = true, Mesh = mesh, InstanceCount = n, Buffer = [.. to] },
        MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new(-90, -90, -30), new(180, 180, 90))
    };
}
