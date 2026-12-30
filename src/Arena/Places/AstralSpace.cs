using Godot;

namespace Omnigrave.Arenas;

// What lies outside the windows: far sky, stars, the sun, the ringed planet, two moons, a world of ice and a banded giant.
public sealed partial class Astral
{
    static readonly Aabb Everywhere = new(new(-900, -900, -900), new(1800, 1800, 1800));
    /// <summary>What waits for its picture. They are large: they are read beside the game, and each thing shows once its own is there.</summary>
    readonly List<(MeshInstance3D Node, string Name, Func<ImageTexture> Read)> _late = [];

    async void Fill()
    {
        await Task.WhenAll(_late.Select(async x =>
        {
            var picture = await Task.Run(x.Read);
            // The arena may be made beside the game; what is seen changes only within it.
            Callable.From(() =>
            {
                if (!GodotObject.IsInstanceValid(x.Node)) return;
                ((ShaderMaterial)x.Node.MaterialOverride).SetShaderParameter(x.Name, picture);
                x.Node.Visible = true;
            }).CallDeferred();
        }));
        _late.Clear();
    }

    /// <summary>A picture of the sky, smaller for the lower qualities.</summary>
    static ImageTexture Picture(string name, int half, bool small = true) 
    {
        using var m = Open(name);
        for (var i = 0; i < half; i++) m.Resize(m.GetWidth() / 2, m.GetHeight() / 2, Image.Interpolation.Bilinear);
        if (small) m.GenerateMipmaps();
        return Pressed.Texture(m);
    }

    static Image Open(string name)
    {
        var m = new Image();
        m.LoadWebpFromBuffer(FileAccess.GetFileAsBytes($"res://data/arenas/astral/sky/{name}.webp"));
        return m;
    }

    /// <summary>Heights, rain, ridges and clouds of the planet in one picture.</summary>
    static ImageTexture Globe(int half) 
    {
        string[] names = ["planet-height", "planet-wet", "planet-ridge", "planet-cloud"];
        var parts = new byte[4][];
        int w = 0, h = 0;
        for (var i = 0; i < 4; i++)
        {
            using var m = Open(names[i]);
            for (var j = 0; j < half; j++) m.Resize(m.GetWidth() / 2, m.GetHeight() / 2, Image.Interpolation.Bilinear);
            m.Convert(Image.Format.R8);
            (w, h, parts[i]) = (m.GetWidth(), m.GetHeight(), m.GetData());
        }
        var to = new byte[w * h * 4];
        for (var i = 0; i < w * h; i++) for (var j = 0; j < 4; j++) to[i * 4 + j] = parts[j][i];
        using var all = Image.CreateFromData(w, h, false, Image.Format.Rgba8, to);
        all.GenerateMipmaps();
        return ImageTexture.CreateFromImage(all);
    }

    void Space()
    {
        var q = _v.Quality;
        var half = q == 0 ? 1 : 0;
        ShaderMaterial Of(Shader shader, int order)
        {
            var m = new ShaderMaterial { Shader = shader, RenderPriority = order };
            m.SetShaderParameter("sun", Sun);
            _sky.Add(m);
            return m;
        }
        void Late(MeshInstance3D node, string name, Func<ImageTexture> read) { node.Visible = false; _late.Add((node, name, read)); }
        MeshInstance3D Show(Mesh mesh, ShaderMaterial m) => _v.Put(new MeshInstance3D { Mesh = mesh, MaterialOverride = m, CustomAabb = Everywhere, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        var sky = Of(Shaders.File("arenas/astral_sky"), -40);
        Late(Show(new SphereMesh { Radius = 1, Height = 2, RadialSegments = 24, Rings = 12 }, sky), "sky", () => Picture("sky", q < 2 ? 1 : 0, false));
        Stars(Of(Shaders.File("arenas/astral_stars"), -39), q switch { 0 => 260, 1 => 700, 2 => 1300, _ => 2000 });
        Show(Cap(Sun, .6f, 3), Of(Shaders.File("arenas/astral_sun"), -38));

        void Ball(string map, Vector3 at, float size, Vector3 pole, float spin, Vector3 air, int order, bool ringed = false)
        {
            var m = Of(Shaders.File("arenas/astral_world"), order);
            m.SetShaderParameter("centre", at); m.SetShaderParameter("size", size); m.SetShaderParameter("spin", spin); m.SetShaderParameter("air", air); m.SetShaderParameter("ringed", ringed ? 1f : 0f);
            m.SetShaderParameter("globe", Upright(pole.Normalized()).Transposed());
            Late(Show(Cap(at, size * 1.5f, 3), m), "map", () => Picture(map, half));
        }
        Vector3 giant = At(-2.25f, .2f), tilt = new Vector3(.3f, .25f, .92f).Normalized();
        Ball("giant", giant, .25f, tilt, .0011f, new(.95f, .62f, .36f), -37, true);
        Ring(giant / .25f, tilt, 1.32f, 1.95f, new(1.68f, 1.5f), 2, .7f, -36);
        Ball("ice", At(2.85f, .17f), .085f, new(.2f, -.3f, .9f), .002f, new(.35f, .75f, 1), -35);
        Ball("moon", At(.62f, .13f), .062f, new(.1f, .2f, .95f), .0008f, Vector3.Zero, -35);
        Ball("moon", At(.86f, .3f), .021f, new(-.5f, .2f, .8f), .0016f, Vector3.Zero, -35);

        var planet = Of(Shaders.Get("arenas/astral_planet", "unshaded,cull_disabled,depth_draw_never,shadows_disabled,fog_disabled", "QUALITY=" + q), -34);
        planet.SetShaderParameter("centre", Planet); planet.SetShaderParameter("dist", Far);
        planet.SetShaderParameter("globe", Upright(Pole).Transposed());
        Late(Show(Cap(Planet, .86f, 10), planet), "map", () => Globe(half));
        Ring(Planet * Far, Pole, 1.32f, 2.12f, new(1.75f, 1.97f), 1, .88f, -33);
        Fill();

        void Ring(Vector3 centre, Vector3 pole, float inner, float outer, Vector2 gaps, float seed, float strength, int order)
        {
            var m = Of(Shaders.File("arenas/astral_ring"), order);
            m.SetShaderParameter("centre", centre); m.SetShaderParameter("inner", inner); m.SetShaderParameter("outer", outer); m.SetShaderParameter("gaps", gaps); m.SetShaderParameter("seed", seed); m.SetShaderParameter("strength", strength);
            Show(Annulus(centre, pole, inner, outer), m);
        }
    }

    /// <summary>Axes that stand on a pole.</summary>
    static Basis Upright(Vector3 pole)
    {
        var x = pole.Cross(new(0, 1, 0)).Normalized();
        return new(x, pole.Cross(x), pole);
    }

    static ArrayMesh Made(Vector3[] at, int[] index)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = at;
        arrays[(int)Mesh.ArrayType.Index] = index;
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return m;
    }

    /// <summary>All ways to look that are less than `angle` from one: a cap of the sky.</summary>
    static ArrayMesh Cap(Vector3 middle, float angle, int rings)
    {
        const int N = 40;
        var b = Upright(middle);
        var at = new List<Vector3> { middle };
        var index = new List<int>();
        // A little more, so that the straight sides of the cap don't cut its edge.
        angle *= 1.01f;
        for (var j = 1; j <= rings; j++) for (var i = 0; i < N; i++)
        {
            float a = i * MathF.Tau / N, r = angle * j / rings;
            at.Add(b * new Vector3(MathF.Cos(a) * MathF.Sin(r), MathF.Sin(a) * MathF.Sin(r), MathF.Cos(r)));
            int here = (j - 1) * N + 1, k = (i + 1) % N;
            if (j == 1) index.AddRange([0, here + i, here + k]);
            else index.AddRange([here - N + i, here + i, here + k, here - N + i, here + k, here - N + k]);
        }
        return Made([.. at], [.. index]);
    }

    static ArrayMesh Annulus(Vector3 centre, Vector3 pole, float inner, float outer)
    {
        const int N = 160;
        var b = Upright(pole);
        var at = new Vector3[N * 2];
        var index = new List<int>();
        for (var i = 0; i < N; i++)
        {
            var a = i * MathF.Tau / N;
            var w = b * new Vector3(MathF.Cos(a), MathF.Sin(a), 0);
            at[i * 2] = centre + w * inner * .985f; at[i * 2 + 1] = centre + w * outer * 1.002f;
            var k = (i + 1) % N;
            index.AddRange([i * 2, i * 2 + 1, k * 2 + 1, i * 2, k * 2 + 1, k * 2]);
        }
        return Made(at, [.. index]);
    }

    void Stars(ShaderMaterial m, int n)
    {
        var rand = new Random(41);
        float R() => rand.NextSingle();
        var pole = new Vector3(.42f, -.33f, .85f).Normalized();
        var to = new float[n * 16];
        for (var i = 0; i < n; i++)
        {
            Vector3 d;
            do { d = new(R() * 2 - 1, R() * 2 - 1, R() * 2 - 1); } while (d.LengthSquared() is > 1 or < .01f || R() > .45f + .55f * MathF.Exp(-MathF.Pow(d.Normalized().Dot(pole) / .25f, 2)));
            d = d.Normalized();
            // The first ones are the great ones, so that every quality has them.
            var rank = i / 2000f;
            var great = i < 36;
            float size = great ? .010f + .016f * R() * R() : .0007f + .0011f * MathF.Pow(R(), 3), light = great ? .6f + .4f * R() : .25f + .65f * R() * (1 - rank * .5f), warm = R();
            var c = new Vector3(.66f, .80f, 1).Lerp(new(1, .78f, .52f), warm > .7f ? .4f + .6f * R() : warm * .6f) * light;
            ReadOnlySpan<float> row = [size, 0, 0, d.X, 0, size, 0, d.Y, 0, 0, size, d.Z, MathF.Sqrt(c.X), MathF.Sqrt(c.Y), MathF.Sqrt(c.Z), R()];
            row.CopyTo(to.AsSpan(i * 16));
        }
        _v.Put(new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new QuadMesh { Size = new(2, 2) }, InstanceCount = n, Buffer = to },
            MaterialOverride = m, CustomAabb = Everywhere, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }
}
