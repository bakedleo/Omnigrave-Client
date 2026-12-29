using Godot;

namespace Omnigrave.Arenas;

// The miniature: the wood round the inn in evening rain, with its brook and who swims there. Measures are those of the full place, drawn at .06.
public sealed partial class Badger
{
    const float K = .06f, Lift = -.64f, Level = -13;
    const float FromY = -300, ToY = 360, Half = 16;
    Crowd? _ducks;
    Dictionary<(int, int), float>? _land;

    static float Bed(float y) => 238 + 15 * MathF.Sin(y * .02f + .6f) + 6 * MathF.Sin(y * .047f);
    static float Broad(float y) => 12 + 2 * MathF.Sin(y * .09f);
    static Vector3 Full(float x, float y, float z) => new(x * K, y * K, z * K + Lift);

    void Wood()
    {
        int q = _v.Quality;
        var root = _v.Put(new Node3D { Transform = new Transform3D(Basis.FromScale(Vector3.One * K), new(0, 0, Lift)) });
        root.AddChild(Brook());
        new Candles().Add(new(-5.35f, 5.92f, .295f), .4f).Show(_v);
        Air("POOL", 0xff8a2e, [(new(-5.35f, 5.92f, .01f), new(1.1f, 0, 0, 0))], .3f, order: 2);

        // The ground's height, to let the rain land on it.
        _land = [];
        foreach (var p in _v.Data.Info["parts"]) if (p["name"].Str == "land") foreach (var a in _v.Data.Meshes[p["mesh"].Int].At) { var k = ((int)MathF.Floor(a.X / 12), (int)MathF.Floor(a.Y / 12)); _land[k] = _land.TryGetValue(k, out var z) ? Math.Max(z, a.Z) : a.Z; }
        float Ground(float x, float y) => _land.TryGetValue(((int)MathF.Floor(x / K / 12), (int)MathF.Floor(y / K / 12)), out var z) ? z * K + Lift : Lift;

        // Rain, round the table and never over it or before it.
        var rain = new List<(Vector3, Vector4)>(); var rings = new List<(Vector3, Vector4)>();
        for (int i = 0, n = q switch { 0 => 120, 1 => 260, _ => 640 }; i < n; i++)
        {
            float x = (Mix(i, .618034f) - .5f) * 62, y = -14 + 48 * Mix(i, .754878f);
            if (Math.Abs(x) < 12.4f && y < 8.4f) continue;
            float high = 13, falls = .85f + .3f * Mix(i, .29f), wait = Mix(i, .5698f), z = Ground(x, y);
            rain.Add((new(x, y, z), new(wait, high, .42f + .3f * Mix(i, .381f), falls)));
            if (q > 0 && y < 16 && Math.Abs(x) < 20) rings.Add((new(x, y, z + .02f), new(wait, .1f, falls, 0)));
        }
        var m = Air("RAIN", 0xdbebff, rain, .5f, light: false, order: 5)!;
        m.SetShaderParameter("level", 0f); m.SetShaderParameter("fine", .0008f);
        Air("SPLASH", 0xdbebff, rings, .4f, light: false, order: 2);

        if (q == 0) return;
        // Mist over the water and between the trees.
        var mist = new List<(Vector3, Vector4)>();
        for (var i = 0; i < (q == 1 ? 5 : 11); i++) { var y = -60 + i * (q == 1 ? 78 : 36); mist.Add((Full(Bed(y) + 6, y, Level - 1), new(2.4f, .75f + .4f * Mix(i, .618f), Mix(i, .381f), .34f))); }
        for (var i = 0; i < (q == 1 ? 3 : 7); i++) mist.Add((Full(-250 + i * (q == 1 ? 190 : 84), 262 + 40 * Mix(i, .618f), -6), new(3.4f, .9f, Mix(i, .7f), .22f)));
        Air("MIST", 0xb9b4c8, mist, light: false, order: 4);
        // Fireflies under the trees, where it is dry.
        var flies = new List<(Vector3, Vector4)>();
        for (var i = 0; i < (q == 1 ? 14 : 34); i++)
        {
            var a = -.5f + 4.1f * Mix(i, .618f); var r = 205 + 110 * Mix(i, .381f);
            float x = MathF.Cos(a) * r, y = MathF.Sin(a) * r * .9f;
            flies.Add((new(x * K, y * K, Ground(x * K, y * K) + .35f + .5f * Mix(i, .7f)), new(Mix(i, .29f), Mix(i, .5698f), .5f, .085f)));
        }
        Air("FLY", 0xd9e85a, flies, .9f, order: 6);
        _ducks = new Crowd(_v, root, true);
        foreach (var c in root.GetChildren()) if (c is MultiMeshInstance3D g) g.CustomAabb = new Aabb(new(180, -130, -20), new(110, 310, 40));
        var look = _ducks.Look;
        look.SetShaderParameter("lit", new Vector3(1.1f, .86f, .7f)); look.SetShaderParameter("shade", new Vector3(.45f, .42f, .55f));
    }

    MeshInstance3D Brook()
    {
        const int Across = 8, Steps = 132;
        var at = new Vector3[(Steps + 1) * (Across + 1)]; var on = new Vector2[at.Length]; var tint = new Color[at.Length]; var index = new List<int>();
        for (var j = 0; j <= Steps; j++)
        {
            float y = Mathf.Lerp(FromY, ToY, j / (float)Steps), x = Bed(y);
            var way = new Vector2(Bed(y - 1) - x, -1).Normalized() * .5f;
            for (var i = 0; i <= Across; i++)
            {
                var k = j * (Across + 1) + i; var s = (i / (float)Across * 2 - 1) * Half;
                at[k] = new(x + s, y, Level); on[k] = new(s, y); tint[k] = new Color(Broad(y) / 16, way.X + .5f, way.Y + .5f);
                if (i < Across && j < Steps) index.AddRange([k, k + Across + 1, k + 1, k + 1, k + Across + 1, k + Across + 2]);
            }
        }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = at; arrays[(int)Mesh.ArrayType.TexUV] = on; arrays[(int)Mesh.ArrayType.Color] = tint; arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        var m = new ShaderMaterial { Shader = Shaders.Get("arenas/badger_brook", "unshaded,cull_disabled,shadows_disabled", _v.Quality > 0 ? ["RINGS"] : []) };
        m.SetShaderParameter("stones", Stones());
        foreach (var x in _v.Data.Info["materials"]) if (x["shader"].Str == "sky") ArenaBuilder.Heaven(m, x);
        return new MeshInstance3D { Name = "Brook", Mesh = mesh, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    // Where the water breaks: red round each stone and the pillars of the bridge, green in its wake.
    ImageTexture Stones()
    {
        const int W = 32, H = 1024;
        var to = new byte[W * H * 2];
        void Stone(float s, float y, float r)
        {
            int j0 = (int)((y - 26 - FromY) / (ToY - FromY) * H), j1 = (int)((y + r + 5 - FromY) / (ToY - FromY) * H);
            for (var j = Math.Max(0, j0); j <= Math.Min(H - 1, j1); j++) for (var i = 0; i < W; i++)
            {
                float a = (i + .5f) / W * 32 - 16 - s, b = (j + .5f) / H * (ToY - FromY) + FromY - y, l = MathF.Sqrt(a * a + b * b);
                var o = (j * W + i) * 2;
                to[o] = Math.Max(to[o], (byte)(255 * Math.Clamp(1 - Math.Max(0, l - r) / 2.4f, 0, 1)));
                // The water runs toward -y.
                if (b < 0) to[o + 1] = Math.Max(to[o + 1], (byte)(255 * Math.Clamp(1 - Math.Abs(Math.Abs(a) - r * .8f + b * .07f) / 1.5f, 0, 1) * Math.Clamp(1 + b / 24, 0, 1)));
            }
        }
        foreach (var p in _v.Data.Info["parts"])
        {
            if (p["kind"].Str != "many" || !p["name"].Str.StartsWith("rock")) continue;
            var n = p["many"][1].Int; var rows = _v.Data.Read<float>(p["many"][0].Int, n * 16);
            for (var i = 0; i < n; i++)
            {
                float x = rows[i * 16 + 3], y = rows[i * 16 + 7], s = x - Bed(y);
                if (Math.Abs(s) < Broad(y) + 3) Stone(s, y, .8f * new Vector2(rows[i * 16], rows[i * 16 + 4]).Length());
            }
        }
        foreach (var s in (float[])[-11, 11]) Stone(s, 34, 5);
        return ImageTexture.CreateFromImage(Image.CreateFromData(W, H, false, Image.Format.Rg8, to));
    }

    void Outside(double time)
    {
        if (_ducks is null) return;
        var c = _ducks;
        c.Begin();
        // A slow round between the bridge and the shallows, the small ones in a row behind their mother.
        for (var i = 0; i < 5; i++) Swim(62, 142, (float)time * 2.7f - (i == 0 ? 0 : 1.9f + 4.8f * i), i == 0 ? 2.9f : 1.6f, i == 0, i * 1.7f);
        // A pair below the bridge, he after her.
        for (var i = 0; i < 2; i++) Swim(-82, -2, (float)time * 3 + i * 9.6f, 2.9f, true, i * 5.3f, i == 0);
        c.End();

        void Swim(float from, float to, float s, float k, bool old, float beat, bool drake = false)
        {
            float t = (float)time + beat;
            Vector3 p = Lap(from, to, s) + new Vector3(0, 0, .12f * MathF.Sin(t * 2)), d = Lap(from, to, s + .5f) - Lap(from, to, s - .5f);
            Duck(c, p, MathF.Atan2(d.Y, d.X) + .06f * MathF.Sin(t * 3), k, old, t, drake);
        }
    }

    // A lap down one side of the brook and up the other, clear of the stones by the banks, always at the same speed.
    static Vector3 Lap(float from, float to, float s)
    {
        const float R = 4;
        float along = to - from - 2 * R, bend = MathF.PI * R, x, y;
        s = Mathf.PosMod(s, 2 * (along + bend));
        var back = s >= along + bend; if (back) s -= along + bend;
        if (s < along) (x, y) = (R, s - along / 2); else (x, y) = (R * MathF.Cos((s - along) / R), along / 2 + R * MathF.Sin((s - along) / R));
        if (back) (x, y) = (-x, -y);
        y += (from + to) / 2;
        return new(Bed(y) + x, y, Level);
    }

    static void Duck(Crowd c, Vector3 at, float yaw, float k, bool old, float t, bool drake = false)
    {
        var q = new Basis(new Vector3(0, 0, 1), yaw);
        // Now and then it looks under water.
        float dip = Math.Max(0, MathF.Sin(t * .37f) - .93f) * 14, nod = .05f * MathF.Sin(t * 4);
        void Ball(uint col, float x, float y, float z, float a, float b, float h) => c.Round(col, at + q * new Vector3(x, y, z) * k, new Vector3(a, b, h) * k, q);
        uint coat = old ? 0x8a6a4cu : 0xe8c65au, dark = old ? 0x5d4432u : 0xb98f3cu;
        c.Shade(at + new Vector3(0, 0, .08f), 3.4f * k, 2 * k, .7f);
        Ball(coat, 0, 0, .3f, 1, .58f, .5f); Ball(coat, -.85f, 0, .55f, .4f, .26f, .2f); Ball(old ? 0xb89672u : 0xf3dd8au, .5f, 0, .35f, .5f, .45f, .42f);
        foreach (var s in (int[])[-1, 1]) Ball(dark, -.15f, .46f * s, .48f, .68f, .16f, .28f);
        float hx = .78f + .3f * dip, hz = 1.12f - 1.1f * dip + nod;
        if (drake) { coat = 0xb9b2aa; Ball(0xf1ece2, .7f, 0, .74f, .24f, .24f, .08f); Ball(0x7a4630, .55f, 0, .4f, .5f, .47f, .42f); }
        c.Rod(drake ? 0x2f6f52u : coat, at + q * new Vector3(.6f, 0, .5f) * k, at + q * new Vector3(hx, 0, hz) * k, .2f * k);
        Ball(drake ? 0x2f6f52u : old ? 0x6f5540u : 0xf0d468u, hx, 0, hz, .32f, .28f, .29f); Ball(0xe59a2e, hx + .38f, 0, hz - .06f, .24f, .13f, .07f);
        foreach (var s in (int[])[-1, 1]) Ball(0x1d1418, hx + .16f, .24f * s, hz + .07f, .05f, .04f, .06f);
    }
}
