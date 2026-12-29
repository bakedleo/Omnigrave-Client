using System.Collections.Concurrent;
using System.Globalization;
using Godot;

namespace Omnigrave.Arenas;

/// <summary>
/// The place on the table's edge: its light on the band about the cards, and motes that drift over the rim and go out there. Nothing of it reaches
/// the cards. In a Place's Build:
/// <code>new Reach().Fire(-6.6f, 5.6f, 0x5a1c06, 2.6f).Sparks(8, -1, 3.6f).Show(v);</code>
/// Colours are written as in a picture (0xrrggbb). One draw for all the light and one for each kind of mote.
/// </summary>
public sealed class Reach
{
    /// <summary>What a mote looks like. A Leaf is best with `solid`.</summary>
    public enum Shape { Dot, Ring, Star, Leaf }

    readonly List<string> _lights = [];
    readonly List<(int N, string Path, float Rate, uint A, uint B, float Size, Shape Shape, bool Solid, int Level)> _motes = [];

    /// <summary>Firelight that licks about a place.</summary>
    public Reach Fire(float x, float y, uint color, float r = 3.4f) => Light($"c += {C(color)} * licks(p, {P(x, y)}, {F(r)});");
    /// <summary>A steady lamp that hardly stirs.</summary>
    public Reach Lamp(float x, float y, uint color, float r = 2.6f) => Light($"c += {C(color)} * glows(p, {P(x, y)}, {F(r)});");
    /// <summary>A tall window with rain on it.</summary>
    public Reach Pane(float x, float y, uint color) => Light($"c += {C(color)} * rains(p, {P(x, y)});");
    /// <summary>A leaded window of small diamonds.</summary>
    public Reach Lattice(float x, float y, uint color, float r = 3.4f) => Light($"c += {C(color)} * leads(p, {P(x, y)}, {F(r)});");
    /// <summary>Light that comes down between leaves and moves as they do.</summary>
    public Reach Leaves(float x, float y, uint color, float r = 5) => Light($"c += {C(color)} * shades(p, {P(x, y)}, {F(r)});");
    /// <summary>Light broken by moving water.</summary>
    public Reach Water(uint color) => Light($"c += {C(color)} * ripples(p);");
    /// <summary>The glow of slow lava on both sides.</summary>
    public Reach Embers(uint color) => Light($"c += {C(color)} * smoulders(p);");
    /// <summary>Sun through the rigging of a ship that rolls.</summary>
    public Reach Rigging(float x, float y, uint color, float r = 6) => Light($"c += {C(color)} * ropes(p, {P(x, y)}, {F(r)});");
    /// <summary>The light of a planet that passes by, every so many seconds.</summary>
    public Reach Passing(uint color, float every = 46) => Light($"c += {C(color)} * passes(p, {F(every)});");
    /// <summary>A light of your own: shader text that adds to `vec3 c` at the place `vec2 p` of the table. Has arena_time, g_noise and all of shaders/reach.</summary>
    public Reach Light(string code) { _lights.Add(code); return this; }

    /// <summary>
    /// Motes. `path` is shader text that sets `vec3 q`, the place, from `float f` (0 to 1, its way) and `vec3 r` (three random numbers); it may dim with `k`.
    /// `a` to `b` are the colours from fading to full. `solid` is paint, not light. `level` is the lowest quality that shows them.
    /// </summary>
    public Reach Motes(int n, string path, float rate, uint a, uint b, float size = 1, Shape shape = Shape.Dot, bool solid = false, int level = 0)
    { _motes.Add((n, path, rate, a, b, size, shape, solid, level)); return this; }

    /// <summary>A way down along both sides, outside the cards.</summary>
    public static string Down(float wide = .7f) => $"float s = r.z < .5 ? -1. : 1.; q = vec3(s * (8.15 + {F(wide)} * r.y + .12 * sin(f * 9. + r.x * 20.)), 6.2 - f * 8.5, .35 + .3 * (1. - f));";
    /// <summary>A way up from the wood of both sides.</summary>
    public static string Up(float high = 2.4f) => $"float s = r.z < .5 ? -1. : 1.; q = vec3(s * (8.3 + .6 * r.y + .08 * sin(f * 14. + r.x * 20.)), -3. + 8.6 * fract(r.x * 7.3 + r.y * 3.), -.1 + f * {F(high)});";
    /// <summary>A way through the air beyond the far rim and beside the table: up when `rise` is above 0, else down.</summary>
    public static string Around(float rise) => "float s = r.x < .5 ? -1. : 1., x = fract(r.x * 2.), h = fract(r.y * 9.); q = r.y < .45 ? vec3(s * 10. * x, 7.2 + 1.6 * h, 0.) : vec3(s * (8.7 + 2.2 * x), mix(-6., 7., fract(r.y * 13.)), 0.); "
        + $"q.z = {(rise > 0 ? $"-.45 + {F(rise)} * f" : $"2.4 - {F(-rise)} * f")}; q.x += .35 * sin(arena_time * .8 + r.y * 40.) + .5 * f;";

    /// <summary>Sparks that come over the rim from one side (-1 left, 1 right), by a fire at `y`.</summary>
    public Reach Sparks(int n, int side, float y) => Motes(n, $"q = vec3({F(side * 10.4f)} - ({F(side)}) * f * (2.4 + 1.2 * r.y), {F(y)} + (r.z - .5) * 3. + .3 * sin(arena_time * 1.3 + r.x * 20.), .25 + 1.5 * f * (1. - f) + .4 * r.y * (1. - f));", .036f, 0xff4a0d, 0xffcc66);

    /// <summary>Puts it all into the arena.</summary>
    public void Show(ArenaView v)
    {
        if (_lights.Count > 0)
            v.Put(new MeshInstance3D
            {
                Name = "Reach", Mesh = Band(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new ShaderMaterial { Shader = Written(LightHead + string.Join("\n\t", _lights) + "\n\tALBEDO = laid(c * band(p));\n}\n"), RenderPriority = 2 }
            });
        var j = 0;
        foreach (var m in _motes)
        {
            var from = j++ * .31f;
            if (m.Level > v.Quality) continue;
            // Low has a third of them, Cinematic half as many again.
            var n = v.Quality switch { 0 => Math.Max(2, m.N / 3), 1 => Math.Max(2, m.N * 2 / 3), 3 => m.N * 3 / 2, _ => m.N };
            var to = new float[n * 16];
            for (var i = 0; i < n; i++)
            {
                var o = i * 16;
                (to[o], to[o + 5], to[o + 10]) = (1, 1, 1);
                (to[o + 12], to[o + 13], to[o + 14], to[o + 15]) = ((i + from) * .618f % 1, (i * .381f + from * .55f) % 1, (i * .237f + from * 1.3f) % 1, 1);
            }
            var shape = m.Shape.ToString().ToLowerInvariant();
            var code = $"shader_type spatial;\nrender_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never{(m.Solid ? "" : ", blend_add")};\n#include \"res://shaders/reach.gdshaderinc\"\n"
                + "varying float full;\nvarying float turn;\nvoid vertex() {\n\tvec3 r = INSTANCE_CUSTOM.xyz, q = vec3(0.);\n"
                + $"\tfloat f = fract(r.x + arena_time * {F(m.Rate)} * (.7 + .6 * r.y)), k = smoothstep(0., .12, f) * (1. - f * f);\n\tturn = arena_time * (1. + r.z) + r.x * 40.;\n\t{m.Path}\n\tfull = k;\n"
                // As large on the screen as a point would be, so that they stay fine from every seat.
                + $"\tfloat size = {F(m.Size)} * (.7 + .6 * r.z) * .133 / abs(PROJECTION_MATRIX[1][1]) * 2. * step(.004, k);\n\tVERTEX = (VIEW_MATRIX * vec4(to_godot(q), 1.)).xyz + vec3(VERTEX.xy * size, 0.);\n\tMODELVIEW_MATRIX = mat4(1.);\n}}\n"
                + $"void fragment() {{\n\tfloat s = {shape}_shape(UV - .5, turn);\n\tvec3 c = mix({C(m.A)}, {C(m.B)}, full);\n"
                + (m.Solid ? "\tALBEDO = c * (.75 + .25 * s);\n\tALPHA = min(1., s * 1.4) * min(1., full * 2.);\n}\n" : "\tALBEDO = laid(c * full * s * 1.6);\n}\n");
            v.Put(new MultiMeshInstance3D
            {
                Name = "Motes" + j, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new(-16, -12, -8), new(32, 28, 24)),
                Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = Dot, InstanceCount = n, Buffer = to },
                MaterialOverride = new ShaderMaterial { Shader = Written(code), RenderPriority = 5 }
            });
        }
    }

    const string LightHead = "shader_type spatial;\nrender_mode unshaded, blend_add, cull_disabled, shadows_disabled, depth_draw_never;\n#include \"res://shaders/reach.gdshaderinc\"\nvarying vec2 p;\nvoid vertex() { p = VERTEX.xy; }\nvoid fragment() {\n\tvec3 c = vec3(0.);\n\t";
    static readonly QuadMesh Dot = new();
    static readonly ConcurrentDictionary<string, Shader> Made = new();
    static Shader Written(string code) => Made.GetOrAdd(code, c => new Shader { Code = c });

    /// <summary>Only the band itself, so that nothing is drawn over the cards' place, not even black.</summary>
    static ArrayMesh Band()
    {
        const float X = 8.22f, Y = 5.42f, IX = 7.8f, IY = 4.8f, Z = .008f;
        Vector3[] at = [new(-X, -Y, Z), new(X, -Y, Z), new(X, Y, Z), new(-X, Y, Z), new(-IX, -IY, Z), new(IX, -IY, Z), new(IX, IY, Z), new(-IX, IY, Z)];
        var index = new List<int>();
        for (var i = 0; i < 4; i++) { var k = (i + 1) % 4; index.AddRange([i, k, k + 4, i, k + 4, i + 4]); }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = at;
        arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return m;
    }

    /// <summary>A number, a place and a colour as a shader reads them.</summary>
    public static string F(float v) => v.ToString("0.0####", CultureInfo.InvariantCulture);
    public static string P(float x, float y) => $"vec2({F(x)}, {F(y)})";
    public static string C(uint c) { var k = Color.Color8((byte)(c >> 16), (byte)(c >> 8), (byte)c).SrgbToLinear(); return $"vec3({F(k.R)}, {F(k.G)}, {F(k.B)})"; }
}
