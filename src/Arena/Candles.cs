using Godot;

namespace Omnigrave.Arenas;

/// <summary>Still, pointed candle flames with their glow: one draw for all of them. The wax is part of the data.</summary>
public sealed class Candles
{
    readonly List<(Vector3 At, float Height)> _all = [];
    /// <summary>A flame on a wick: arena axes, `height` of the flame itself.</summary>
    public Candles Add(Vector3 wick, float height) { _all.Add((wick, height)); return this; }

    /// <summary>`glow` is how strong the light round each flame is.</summary>
    public void Show(ArenaView v, float glow = 1)
    {
        if (_all.Count == 0) return;
        var to = new float[_all.Count * 16];
        var box = new Aabb(_all[0].At, Vector3.Zero);
        for (var i = 0; i < _all.Count; i++)
        {
            var (p, h) = _all[i];
            box = box.Expand(p);
            ReadOnlySpan<float> row = [1, 0, 0, p.X, 0, 1, 0, p.Y, 0, 0, 1, p.Z, h, i * .618f % 1, glow, 0];
            row.CopyTo(to.AsSpan(i * 16));
        }
        v.Put(new MultiMeshInstance3D
        {
            Name = "Candles", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = box.Grow(6),
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh(), InstanceCount = _all.Count, Buffer = to },
            MaterialOverride = new ShaderMaterial { Shader = Shaders.File("candle"), RenderPriority = 4 }
        });
    }
}

/// <summary>Lets the lamps of an arena's data flicker: their light on everything painted, never on the cards and the cloth.</summary>
public sealed class Flicker
{
    readonly List<ShaderMaterial> _painted = [];
    readonly Vector3[] _full = new Vector3[8], _now = new Vector3[8];

    /// <summary>In a Place's Build. The numbers of the lamps are their order in arena.json, those that throw shadows first.</summary>
    public Flicker(ArenaView v)
    {
        var lamps = v.Data.Info["lights"].Where(l => l["kind"].Str == "lamp").OrderBy(l => l["shadow"].Bool ? 0 : 1).Take(8).ToList();
        for (var i = 0; i < lamps.Count; i++) { var c = lamps[i]["color"]; _full[i] = _now[i] = new Vector3(c[0].F, c[1].F, c[2].F) * lamps[i]["power"].F; }
        var seen = new HashSet<ulong>();
        void Look(Node n)
        {
            var m = n switch { MeshInstance3D { Mesh: ArrayMesh a } when a.GetSurfaceCount() > 0 => a.SurfaceGetMaterial(0), MultiMeshInstance3D { Multimesh.Mesh: ArrayMesh a } when a.GetSurfaceCount() > 0 => a.SurfaceGetMaterial(0), _ => null };
            if (m is ShaderMaterial s && s.GetShaderParameter("lamp_light").VariantType != Variant.Type.Nil && !s.Shader.Code.Contains("#define PLAIN") && seen.Add(s.GetInstanceId())) _painted.Add(s);
            foreach (var c in n.GetChildren()) Look(c);
        }
        Look(v.World);
    }

    public Vector3 this[int lamp] => _now[lamp];
    /// <summary>How strong a lamp burns now: 1 is what the data says.</summary>
    public void Set(int lamp, float k) => _now[lamp] = _full[lamp] * k;
    /// <summary>A hearth's way to burn, about 1.</summary>
    public static float Fire(double t) => 1 + .07f * (float)Math.Sin(t * 7.1) + .05f * (float)Math.Sin(t * 12.3 + 1) + .06f * (float)Math.Sin(t * 3.1);
    public void Show() { foreach (var m in _painted) m.SetShaderParameter("lamp_light", _now); }
}
