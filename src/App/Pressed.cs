using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using Godot;
using Vector4 = System.Numerics.Vector4;

namespace Omnigrave;

/// <summary>
/// Pictures the way graphics chips keep them pressed, at a quarter of the memory: blocks of 4 x 4 points in 16 bytes, BC7 on computers and
/// ASTC on phones and tablets. Godot can only do this in its editor, so it is done here, when a picture is loaded.
/// A block is two colours and, for each point, how far it lies between them.
/// </summary>
public static class Pressed
{
    static bool? _bc, _astc;
    /// <summary>`--pressed` does it all the same, to measure memory without a graphics card.</summary>
    static bool Able => !Settings.Weak || OS.GetCmdlineUserArgs().Contains("--pressed");
    // A processor that draws in place of a graphics chip would unpack every point again and again.
    static bool Bc => _bc ??= Able && RenderingServer.HasOsFeature("bptc");
    static bool Astc => _astc ??= Able && RenderingServer.HasOsFeature("astc");

    /// <summary>The picture as a texture, pressed where the device can. Works off the main thread; the picture may be thrown away afterwards.</summary>
    public static ImageTexture Texture(Image from)
    {
        using var made = Press(from);
        return ImageTexture.CreateFromImage(made ?? from);
    }

    /// <summary>How many bytes a picture of that size takes with its smaller copies.</summary>
    public static int Size(int wide, int high) => wide * high * (Bc || Astc ? 1 : 4) / 3 * 4;

    /// <summary>Null when it stays as it is.</summary>
    public static Image? Press(Image from, bool? astc = null)
    {
        int w = from.GetWidth(), h = from.GetHeight();
        if (w * h < 64 * 64 || astc is null && !Bc && !Astc || from.IsCompressed()) return null;
        // Direct3D wants whole blocks.
        if ((w % 4 | h % 4) != 0 && RenderingServer.GetCurrentRenderingDriverName() == "d3d12") return null;
        var each = from.GetFormat() switch { Image.Format.Rgb8 => 3, Image.Format.Rgba8 => 4, _ => 0 };
        if (each == 0) return null;
        var phone = astc ?? !Bc;
        var small = from.HasMipmaps();
        var data = from.GetData();
        var levels = 1;
        if (small) for (var (x, y) = (w, h); x > 1 || y > 1; levels++) (x, y) = (Math.Max(1, x / 2), Math.Max(1, y / 2));
        var total = 0;
        for (var i = 0; i < levels; i++) total += Blocks(w >> i) * Blocks(h >> i) * 16;
        // The pool never lets go of what it lent, so it lends only for cards.
        var pooled = total <= 1 << 21;
        var to = pooled ? ArrayPool<byte>.Shared.Rent(total) : new byte[total];
        try
        {
            var at = 0;
            for (var i = 0; i < levels; i++)
            {
                int lw = Math.Max(1, w >> i), lh = Math.Max(1, h >> i), wide = Blocks(lw), start = at, offset = (int)from.GetMipmapOffset(i);
                void Row(int y)
                {
                    Span<Vector4> p = stackalloc Vector4[16];
                    for (var x = 0; x < wide; x++)
                    {
                        for (var k = 0; k < 16; k++)
                        {
                            var o = offset + (Math.Min(lh - 1, y * 4 + k / 4) * lw + Math.Min(lw - 1, x * 4 + k % 4)) * each;
                            p[k] = new(data[o], data[o + 1], data[o + 2], each == 4 ? data[o + 3] : 255);
                        }
                        Block(p, to.AsSpan(start + (y * wide + x) * 16, 16), phone);
                    }
                }
                // Large ones on two workers; cards come several at a time anyway.
                if (lw * lh > 1 << 20) Parallel.For(0, Blocks(lh), new ParallelOptions { MaxDegreeOfParallelism = 3 }, Row);
                else for (var y = 0; y < Blocks(lh); y++) Row(y);
                at += wide * Blocks(lh) * 16;
            }
            return Image.CreateFromData(w, h, small, phone ? Image.Format.Astc4X4 : Image.Format.BptcRgba, to.AsSpan(0, total));
        }
        finally { if (pooled) ArrayPool<byte>.Shared.Return(to); }
    }

    static int Blocks(int points) => (Math.Max(1, points) + 3) / 4;

    static void Block(ReadOnlySpan<Vector4> p, Span<byte> to, bool astc)
    {
        Vector4 low = p[0], high = p[0], middle = default;
        foreach (var v in p) { low = Vector4.Min(low, v); high = Vector4.Max(high, v); middle += v; }
        middle /= 16;
        var clear = low.W < 255;
        Vector4 a = low, b = high;
        if (high != low)
        {
            // The line the colours lie along: from corner to corner first, then turned towards where they really spread.
            Vector4 way = high - low, rx = default, ry = default, rz = default, rw = default;
            foreach (var v in p) { var d = v - middle; rx += d * d.X; ry += d * d.Y; rz += d * d.Z; rw += d * d.W; }
            // Start with the part that varies most.
            var most = 0f;
            void Try(Vector4 row, float own) { if (own > most) (most, way) = (own, row); }
            Try(rx, rx.X); Try(ry, ry.Y); Try(rz, rz.Z); Try(rw, rw.W);
            for (var i = 0; i < 4; i++)
            {
                way = new(Vector4.Dot(rx, way), Vector4.Dot(ry, way), Vector4.Dot(rz, way), Vector4.Dot(rw, way));
                most = Math.Max(Math.Max(Math.Abs(way.X), Math.Abs(way.Y)), Math.Max(Math.Abs(way.Z), Math.Abs(way.W)));
                if (most < 1e-6f) { way = high - low; break; }
                way /= most;
            }
            way = Vector4.Normalize(way);
            float from = float.MaxValue, until = float.MinValue;
            foreach (var v in p) { var t = Vector4.Dot(v - middle, way); from = Math.Min(from, t); until = Math.Max(until, t); }
            a = Within(middle + way * from); b = Within(middle + way * until);
            // Once more, with the ends that fit the points best at the steps there are.
            var steps = !astc ? 15 : clear ? 3 : 7;
            var line = b - a; var length = line.LengthSquared();
            if (length > 1)
            {
                float aa = 0, ab = 0, bb = 0; Vector4 ax = default, bx = default;
                foreach (var v in p)
                {
                    var t = MathF.Round(Math.Clamp(Vector4.Dot(v - a, line) / length, 0, 1) * steps) / steps; var s = 1 - t;
                    aa += s * s; ab += s * t; bb += t * t; ax += v * s; bx += v * t;
                }
                var det = aa * bb - ab * ab;
                if (det > 1e-3f) { a = Within((ax * bb - bx * ab) / det); b = Within((bx * aa - ax * ab) / det); }
            }
        }
        if (astc) Astc4(p, a, b, clear, to); else Bc7(p, a, b, clear, to);
    }

    static Vector4 Within(Vector4 v) => Vector4.Clamp(v, Vector4.Zero, new(255));

    /// <summary>BC7, its mode with one pair of colours and sixteen steps.</summary>
    static void Bc7(ReadOnlySpan<Vector4> p, Vector4 a, Vector4 b, bool clear, Span<byte> to)
    {
        // Seven bits for each part of a colour and a last bit that all four share.
        static (Vector4 Q, int Last) Fit(Vector4 v, bool clear)
        {
            Vector4 Of(int last) => Vector4.Clamp(Floor((v - new Vector4(last)) / 2 + new Vector4(.5f)), Vector4.Zero, new(127));
            var one = Of(1); if (!clear) return (one, 1);
            var none = Of(0);
            return (one * 2 + Vector4.One - v).LengthSquared() <= (none * 2 - v).LengthSquared() ? (one, 1) : (none, 0);
        }
        var (qa, la) = Fit(a, clear); var (qb, lb) = Fit(b, clear);
        Vector4 ra = qa * 2 + new Vector4(la), rb = qb * 2 + new Vector4(lb), line = rb - ra;
        var length = line.LengthSquared();
        Span<int> k = stackalloc int[16];
        if (length > 0) for (var i = 0; i < 16; i++) k[i] = (int)(Math.Clamp(Vector4.Dot(p[i] - ra, line) / length, 0, 1) * 15 + .5f);
        // The first point has no top bit: then the colours change places.
        if (k[0] > 7) { (qa, qb, la, lb) = (qb, qa, lb, la); for (var i = 0; i < 16; i++) k[i] = 15 - k[i]; }
        ulong lo = 0x40, hi = 0; var bit = 7;
        void Put(ulong v, int n) { if (bit < 64) { lo |= v << bit; if (bit + n > 64) hi |= v >> (64 - bit); } else hi |= v << (bit - 64); bit += n; }
        for (var c = 0; c < 4; c++) { Put((ulong)qa[c], 7); Put((ulong)qb[c], 7); }
        Put((ulong)la, 1); Put((ulong)lb, 1);
        Put((ulong)k[0], 3);
        for (var i = 1; i < 16; i++) Put((ulong)k[i], 4);
        BinaryPrimitives.WriteUInt64LittleEndian(to, lo); BinaryPrimitives.WriteUInt64LittleEndian(to[8..], hi);
    }

    static Vector4 Floor(Vector4 v) => new(MathF.Floor(v.X), MathF.Floor(v.Y), MathF.Floor(v.Z), MathF.Floor(v.W));

    /// <summary>ASTC 4 x 4: eight steps between two colours, or four steps where the block is see-through somewhere.</summary>
    static void Astc4(ReadOnlySpan<Vector4> p, Vector4 a, Vector4 b, bool clear, Span<byte> to)
    {
        a = Floor(a + new Vector4(.5f)); b = Floor(b + new Vector4(.5f));
        // The brighter one comes second, else the chip reads the colours another way.
        if (a.X + a.Y + a.Z > b.X + b.Y + b.Z) (a, b) = (b, a);
        var bits = clear ? 2 : 3; var steps = (1 << bits) - 1;
        // How the grid is told: 4 x 4 points with four or eight steps.
        ulong lo = clear ? 0x42u : 0x53u, hi = 0; var bit = 13;
        void Put(ulong v, int n) { if (bit < 64) { lo |= v << bit; if (bit + n > 64) hi |= v >> (64 - bit); } else hi |= v << (bit - 64); bit += n; }
        Put(clear ? 12u : 8u, 4);
        for (var c = 0; c < (clear ? 4 : 3); c++) { Put((ulong)a[c], 8); Put((ulong)b[c], 8); }
        var line = b - a; var length = line.LengthSquared();
        // The steps stand at the far end, back to front.
        for (var i = 0; i < 16; i++)
        {
            var k = length > 0 ? (int)(Math.Clamp(Vector4.Dot(p[i] - a, line) / length, 0, 1) * steps + .5f) : 0;
            for (var j = 0; j < bits; j++) if ((k >> j & 1) != 0) { var at = 127 - i * bits - j; if (at >= 64) hi |= 1ul << (at - 64); else lo |= 1ul << at; }
        }
        BinaryPrimitives.WriteUInt64LittleEndian(to, lo); BinaryPrimitives.WriteUInt64LittleEndian(to[8..], hi);
    }
}
