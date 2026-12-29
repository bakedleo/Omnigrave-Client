using System.Runtime.InteropServices;
using Godot;

namespace Omnigrave.Arenas;

/// <summary>Draws people, animals and goods from a few shared shapes: one draw for each shape, filled anew every frame. Places are in the town's own measure.</summary>
sealed class Crowd
{
    sealed class Batch
    {
        public required MultiMesh Mesh;
        public required float[] To;
        public int N, Shown = -1;
    }
    readonly Batch _round, _rod, _box, _shade;
    readonly Dictionary<uint, Vector3> _roots = [];
    readonly bool _fine;
    public readonly ShaderMaterial Look;

    /// <summary>`few`: only enough for a few small animals.</summary>
    public Crowd(ArenaView v, Node3D under, bool few = false)
    {
        _fine = v.Quality > 0;
        Look = new ShaderMaterial { Shader = Shaders.File("arenas/lanternwick_folk") };
        var (around, up) = v.Quality switch { 0 => (7, 4), 1 => (10, 6), _ => (14, 8) };
        var box = new Aabb(new(-14, -13, -2), new(28, 26, 5));
        Batch Make(Mesh shape, Material m, int room)
        {
            var b = new Batch { Mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = shape, InstanceCount = room }, To = new float[room * 20] };
            under.AddChild(new MultiMeshInstance3D { Multimesh = b.Mesh, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = box });
            return b;
        }
        _shade = Make(new QuadMesh { Size = new(1, 1) }, new ShaderMaterial { Shader = Shaders.File("arenas/lanternwick_shade"), RenderPriority = 1 }, few ? 2 : 40);
        _round = Make(new SphereMesh { Radius = 1, Height = 2, RadialSegments = around, Rings = up - 1 }, Look, few ? 100 : 760);
        _rod = Make(new CylinderMesh { TopRadius = .88f, BottomRadius = 1, Height = 1, RadialSegments = _fine ? 8 : 6, Rings = 0 }, Look, few ? 24 : 420);
        _box = Make(new BoxMesh { Size = Vector3.One }, Look, few ? 4 : 90);
    }

    public void Begin() => _round.N = _rod.N = _box.N = _shade.N = 0;

    public void End()
    {
        foreach (var b in (Batch[])[_round, _rod, _box, _shade])
        {
            if (b.N > 0) RenderingServer.MultimeshSetBuffer(b.Mesh.GetRid(), b.To);
            if (b.Shown != b.N) b.Mesh.VisibleInstanceCount = b.Shown = b.N;
        }
    }

    /// <summary>The root of a picture's colour, the way the shaders want it.</summary>
    Vector3 Root(uint c)
    {
        if (_roots.TryGetValue(c, out var r)) return r;
        var k = Color.Color8((byte)(c >> 16), (byte)(c >> 8), (byte)c).SrgbToLinear();
        return _roots[c] = new(MathF.Sqrt(k.R), MathF.Sqrt(k.G), MathF.Sqrt(k.B));
    }

    void Put(Batch b, Vector3 c, Vector3 at, Vector3 x, Vector3 y, Vector3 z, float glow, float skin)
    {
        var o = b.N * 20;
        if (o >= b.To.Length) return;
        b.N++;
        ReadOnlySpan<float> row = [x.X, y.X, z.X, at.X, x.Y, y.Y, z.Y, at.Y, x.Z, y.Z, z.Z, at.Z, c.X, c.Y, c.Z, 1, glow, skin, 0, 0];
        row.CopyTo(b.To.AsSpan(o));
    }

    static readonly Basis Straight = Basis.Identity;
    public void Round(uint c, Vector3 at, Vector3 size, Basis? turn = null, float skin = 0) { var q = turn ?? Straight; Put(_round, Root(c), at, q.X * size.X, q.Y * size.Y, q.Z * size.Z, 0, skin); }
    public void Round(uint c, Vector3 at, float r) => Round(c, at, new Vector3(r, r, r));
    public void Box(uint c, Vector3 at, Vector3 size, Basis? turn = null) { var q = turn ?? Straight; Put(_box, Root(c), at, q.X * size.X, q.Y * size.Y, q.Z * size.Z, 0, 0); }
    /// <summary>Something that shines by itself, `level` from 0 to 1.</summary>
    public void Glow(uint c, Vector3 at, Vector3 size, float level = 1) => Put(_round, Root(c), at, new(size.X, 0, 0), new(0, size.Y, 0), new(0, 0, size.Z), level, 0);
    /// <summary>The soft dark under a thing.</summary>
    public void Shade(Vector3 at, float w, float d, float strength = 1) => Put(_shade, new(strength, strength, strength), at, new(w, 0, 0), new(0, d, 0), new(0, 0, 1), 0, 0);
    public void Rod(uint c, Vector3 a, Vector3 b, float r)
    {
        var y = b - a;
        var l = y.Length();
        if (l < 1e-4f) return;
        var up = y / l;
        var x = up.Cross(Math.Abs(up.Z) < .9f ? new Vector3(0, 0, 1) : new Vector3(1, 0, 0)).Normalized();
        Put(_rod, Root(c), (a + b) / 2, x * r, y, x.Cross(up) * r, 0, 0);
    }

    static Basis Turned(float yaw) => new(new Vector3(0, 0, 1), yaw);

    /// <summary>Something a person can carry, standing at a place.</summary>
    public void Thing(Thing what, Vector3 p, float yaw = 0)
    {
        var q = Turned(yaw);
        Vector3 At(float x, float y, float z) => q * new Vector3(x, y, z) + p;
        switch (what)
        {
            case Arenas.Thing.Crate:
                Box(0xa8703e, At(0, 0, .16f), new(.34f, .32f, .3f), q);
                foreach (var z in (float[])[.06f, .26f]) Box(0x6e4324, At(0, 0, z), new(.36f, .34f, .045f), q);
                break;
            case Arenas.Thing.Barrel:
                Rod(0x96562d, At(0, 0, 0), At(0, 0, .38f), .17f);
                foreach (var z in (float[])[.08f, .29f]) Rod(0x3f3936, At(0, 0, z), At(0, 0, z + .035f), .18f);
                break;
            case Arenas.Thing.Sack: Round(0xc9ac7c, At(0, 0, .14f), new Vector3(.18f, .16f, .17f)); Round(0xb08f5f, At(0, 0, .32f), new Vector3(.07f, .07f, .06f)); break;
            case Arenas.Thing.Pumpkin:
                foreach (var x in (float[])[-.07f, .07f, 0]) Round(x == 0 ? 0xf08a2cu : 0xd8701fu, At(x, 0, .12f), new Vector3(.11f, .14f, .13f));
                Rod(0x557034, At(0, 0, .22f), At(.02f, 0, .31f), .025f);
                break;
            case Arenas.Thing.Mug: Rod(0xaf7139, At(0, 0, 0), At(0, 0, .15f), .07f); Round(0xffedd4, At(0, 0, .16f), new Vector3(.075f, .075f, .035f)); break;
            case Arenas.Thing.Log: Rod(0x6a4128, At(-.2f, 0, .06f), At(.2f, 0, .06f), .065f); Rod(0xd9a86c, At(.2f, 0, .06f), At(.205f, 0, .06f), .055f); break;
            case Arenas.Thing.Basket:
                Rod(0xa87b45, At(0, 0, 0), At(0, 0, .13f), .12f);
                Round(0x799739, At(-.05f, 0, .15f), .055f); Round(0xca8b1c, At(.05f, 0, .15f), .055f);
                break;
        }
    }

    const uint Wool = 0xe5c9a6, Shoe = 0x382623, Brass = 0xc99449;

    public void Person(Walker p, float ground, float cheer = 0)
    {
        var look = p.Look;
        var k = look.Size;
        float step = p.Stride, speed = p.Speed, lean = p.Now.Lean;
        var q = Turned(p.Yaw);
        var off = new Vector3(p.At.X, p.At.Y, ground + p.Z);
        Vector3 P(float a, float b, float h) => q * (new Vector3(a, b, h) * k) + off;
        void Ball(uint c, float a, float b, float h, float w, float d, float l, float skin = 0) => Round(c, P(a, b, h), new Vector3(w, d, l) * k, q, skin);
        Shade(P(.03f, -.015f, .012f), .89f, .64f);
        float hip = .434f + .017f * speed * MathF.Cos(2 * step) - .067f * lean, neck = hip + .366f - .11f * lean;
        Vector3 hand = default;
        foreach (var side in (int[])[-1, 1])
        {
            var a = step + (side == 1 ? 0 : MathF.PI);
            float along = -.143f * MathF.Sin(a) * speed, lift = .098f * speed * Math.Max(0, MathF.Cos(a));
            Vector3 top = P(.084f * side, 0, hip), ankle = P(.094f * side, along, .065f + lift), shin = ankle - top;
            // The knee gives way forward by what the leg is too long.
            var knee = top.Lerp(ankle, .5f) + shin.Cross(q.X).Normalized() * MathF.Sqrt(Math.Max(0, k * k * .0437f - shin.LengthSquared() * .25f));
            Rod(0x42373a, top, knee, .068f * k); Rod(0x5e4636, knee, ankle, .057f * k);
            Ball(Shoe, .094f * side, along - .033f, .061f + lift, .069f, .112f, .062f);
            float doing = Math.Max(p.Now.Both, side == 1 ? p.Now.Reach : 0), high = side == -1 ? Math.Max(p.Now.Wave, cheer) : cheer * .8f * (1 - doing);
            var swing = speed * MathF.Sin(a) * (1 - doing);
            // A waving hand goes to and fro.
            var wag = high > .3f ? .05f * MathF.Sin(p.Sweep) * high : 0;
            Vector3 shoulder = P(.157f * side, -.13f * lean, neck - .061f),
                elbow = P(side * (.194f + .074f * high), -.055f - .19f * lean - .119f * doing + .09f * swing, hip + .16f + .16f * high + .075f * doing),
                wrist = P(side * (.183f + .12f * high - .05f * doing) + wag, -.1f - .246f * lean - .25f * doing + .142f * swing, hip + .045f + .21f * doing + .48f * high);
            Rod(look.Coat, shoulder, elbow, .075f * k); Rod(Wool, elbow, wrist, .057f * k);
            Round(look.Skin, wrist, new Vector3(.061f, .061f, .061f) * k, null, 1);
            hand = wrist;
        }
        var y = -.18f * lean;
        Rod(look.Coat, P(0, 0, hip - .026f), P(0, -.13f * lean, neck - .036f), .182f * k); Rod(Shoe, P(0, -.026f * lean, hip + .033f), P(0, -.031f * lean, hip + .08f), .18f * k);
        Ball(look.Coat, 0, -.12f * lean, neck - .075f, .186f, .17f, .075f);
        if (look.Apron != 0) Box(look.Apron, P(0, -.156f - .085f * lean, hip + .082f), new Vector3(.254f, .052f, .316f) * k, q);
        Ball(Wool, 0, -.135f * lean, neck - .036f, .15f, .14f, .051f);
        Ball(look.Skin, 0, y, neck + .122f, .158f, .156f, .192f, 1); Ball(look.Hair, 0, y + .039f, neck + .203f, .175f, .169f, .149f); Ball(look.Skin, 0, y - .156f, neck + .1f, .035f, .04f, .038f, 1);
        if (_fine) foreach (var s in (int[])[-1, 1]) Ball(0x36252c, s * .061f, y - .142f, neck + .145f, .016f, .014f, .019f);
        if (look.Beard) Ball(look.Hair, 0, y - .106f, neck, .121f, .109f, .12f);
        switch (look.Hat)
        {
            case Hat.Cap: Ball(look.Coat, 0, y, neck + .274f, .19f, .182f, .118f); Ball(Wool, 0, y, neck + .395f, .068f, .067f, .067f); break;
            case Hat.Wizard:
                Ball(look.Coat, 0, y, neck + .279f, .32f, .29f, .046f);
                for (var i = 0; i < 5; i++) Ball(look.Coat, i * i * .009f, y, neck + .34f + .073f * i, .177f - i * .031f, .164f - i * .03f, .093f);
                Ball(Brass, .15f, y, neck + .704f, .046f, .046f, .046f);
                break;
            case Hat.Cook: for (var i = -1; i <= 1; i++) Ball(0xffefda, i * .109f, y, neck + .361f, .11f, .163f, .117f); break;
            case Hat.Pack: Ball(look.Coat, 0, 0, hip - .034f, .244f, .211f, .16f); Box(0x6c3929, P(0, .176f, neck - .147f), new Vector3(.327f, .21f, .34f) * k, q); Ball(0xa07754, 0, .206f, neck + .02f, .215f, .105f, .083f); break;
            case Hat.Brim: Ball(0xc28b49, 0, y, neck + .26f, .269f, .245f, .036f); Ball(0xe3ad5c, 0, y, neck + .32f, .165f, .158f, .099f); break;
            case Hat.Bun: Ball(look.Hair, 0, y + .15f, neck + .261f, .102f, .106f, .103f); break;
        }
        if (p.Holds != Arenas.Thing.None) Thing(p.Holds, p.Holds is Arenas.Thing.Mug or Arenas.Thing.Basket ? hand + new Vector3(0, 0, -.03f) : P(0, -.36f, hip + .1f), p.Yaw);
        p.Tool?.Invoke(p, hand);
    }
}
