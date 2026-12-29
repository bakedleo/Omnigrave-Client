using Godot;

namespace Omnigrave.Screens;

/// <summary>Draws a QR code (ISO 18004): bytes, medium error correction, versions 1 to 15, which is up to 412 letters.</summary>
static class Qr
{
    // For medium correction: check bytes of a block, then how many blocks there are, for versions 1 to 15.
    static readonly int[] Check = [10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24], Blocks = [1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10];
    static readonly byte[] Exp = new byte[512], Log = new byte[256];

    static Qr()
    {
        for (int i = 0, x = 1; i < 255; i++) { Exp[i] = Exp[i + 255] = (byte)x; Log[x] = (byte)i; x <<= 1; if (x > 255) x ^= 0x11D; }
    }
    static byte Times(int a, int b) => a == 0 || b == 0 ? (byte)0 : Exp[Log[a] + Log[b]];

    /// <summary>Data and check modules a version has room for.</summary>
    static int Modules(int v)
    {
        var n = (16 * v + 128) * v + 64;
        if (v >= 2) { var k = v / 7 + 2; n -= (25 * k - 10) * k - 55; if (v >= 7) n -= 36; }
        return n;
    }

    /// <summary>Black and white, four modules of white around it, one pixel a module.</summary>
    public static Image Picture(string text)
    {
        var dark = Make(System.Text.Encoding.UTF8.GetBytes(text));
        var n = dark.GetLength(0);
        var image = Image.CreateEmpty(n + 8, n + 8, false, Image.Format.Rgb8);
        image.Fill(Colors.White);
        for (var y = 0; y < n; y++) for (var x = 0; x < n; x++) if (dark[x, y]) image.SetPixel(x + 4, y + 4, Colors.Black);
        return image;
    }

    public static bool[,] Make(byte[] data)
    {
        var v = 1;
        while (true)
        {
            var room = Modules(v) / 8 - Check[v - 1] * Blocks[v - 1];
            if (12 + (v > 9 ? 8 : 0) + data.Length * 8 <= room * 8) break;
            if (++v > 15) throw new ArgumentException("Too long for a QR code");
        }
        var all = Woven(Coded(data, v), v);
        var size = 17 + 4 * v;
        var dark = new bool[size, size];
        var taken = new bool[size, size];
        Frame(dark, taken, v);
        Zigzag(dark, taken, all);
        bool[,]? best = null;
        var least = int.MaxValue;
        for (var mask = 0; mask < 8; mask++)
        {
            var t = (bool[,])dark.Clone();
            for (var y = 0; y < size; y++) for (var x = 0; x < size; x++) if (!taken[x, y] && Masked(mask, x, y)) t[x, y] = !t[x, y];
            Format(t, null, mask);
            var bad = Penalty(t);
            if (bad < least) (least, best) = (bad, t);
        }
        return best!;
    }

    static byte[] Coded(byte[] data, int v)
    {
        List<bool> bits = [];
        void Put(int value, int count) { for (var i = count - 1; i >= 0; i--) bits.Add((value >> i & 1) != 0); }
        Put(4, 4);
        Put(data.Length, v > 9 ? 16 : 8);
        foreach (var b in data) Put(b, 8);
        var room = (Modules(v) / 8 - Check[v - 1] * Blocks[v - 1]) * 8;
        Put(0, Math.Min(4, room - bits.Count));
        while (bits.Count % 8 != 0) bits.Add(false);
        for (var pad = 0xEC; bits.Count < room; pad ^= 0xEC ^ 0x11) Put(pad, 8);
        var res = new byte[bits.Count / 8];
        for (var i = 0; i < bits.Count; i++) if (bits[i]) res[i / 8] |= (byte)(128 >> i % 8);
        return res;
    }

    /// <summary>Cuts the data into blocks, adds each one's check bytes and takes a byte from every block in turn.</summary>
    static byte[] Woven(byte[] data, int v)
    {
        int blocks = Blocks[v - 1], check = Check[v - 1], total = Modules(v) / 8, few = blocks - total % blocks, small = total / blocks - check;
        var maker = new byte[check];
        maker[^1] = 1;
        for (int i = 0, root = 1; i < check; i++, root = Times(root, 2))
            for (var j = 0; j < check; j++) maker[j] = (byte)(Times(maker[j], root) ^ (j + 1 < check ? maker[j + 1] : 0));
        List<(byte[] Data, byte[] Check)> parts = [];
        for (int b = 0, at = 0; b < blocks; b++)
        {
            var part = data[at..(at += small + (b < few ? 0 : 1))];
            var rest = new byte[check];
            foreach (var x in part)
            {
                var f = x ^ rest[0];
                Array.Copy(rest, 1, rest, 0, check - 1);
                rest[^1] = 0;
                for (var j = 0; j < check; j++) rest[j] ^= Times(maker[j], f);
            }
            parts.Add((part, rest));
        }
        List<byte> res = [];
        for (var i = 0; i <= small; i++) foreach (var p in parts) if (i < p.Data.Length) res.Add(p.Data[i]);
        for (var i = 0; i < check; i++) foreach (var p in parts) res.Add(p.Check[i]);
        return [.. res];
    }

    static void Frame(bool[,] dark, bool[,] taken, int v)
    {
        var n = dark.GetLength(0);
        void Set(int x, int y, bool on) { if (x < 0 || y < 0 || x >= n || y >= n) return; dark[x, y] = on; taken[x, y] = true; }
        for (var i = 0; i < n; i++) { Set(6, i, i % 2 == 0); Set(i, 6, i % 2 == 0); }
        if (v > 1)
        {
            var count = v / 7 + 2;
            var step = (v * 4 + count * 2 + 1) / (count * 2 - 2) * 2;
            List<int> at = [6];
            for (var p = n - 7; at.Count < count; p -= step) at.Insert(1, p);
            for (var i = 0; i < count; i++) for (var j = 0; j < count; j++)
            {
                if (i == 0 && j == 0 || i == 0 && j == count - 1 || i == count - 1 && j == 0) continue;
                for (var y = -2; y <= 2; y++) for (var x = -2; x <= 2; x++) Set(at[i] + x, at[j] + y, Math.Max(Math.Abs(x), Math.Abs(y)) != 1);
            }
        }
        foreach (var (cx, cy) in new[] { (3, 3), (n - 4, 3), (3, n - 4) })
            for (var y = -4; y <= 4; y++) for (var x = -4; x <= 4; x++) Set(cx + x, cy + y, Math.Max(Math.Abs(x), Math.Abs(y)) is not (2 or 4));
        Format(dark, taken, 0);
        if (v < 7) return;
        var rest = v;
        for (var i = 0; i < 12; i++) rest = rest << 1 ^ (rest >> 11) * 0x1F25;
        var bits = v << 12 | rest;
        for (var i = 0; i < 18; i++) { var on = (bits >> i & 1) != 0; Set(n - 11 + i % 3, i / 3, on); Set(i / 3, n - 11 + i % 3, on); }
    }

    static void Format(bool[,] dark, bool[,]? taken, int mask)
    {
        // Medium correction is 00, so the mask is all there is to say.
        var rest = mask;
        for (var i = 0; i < 10; i++) rest = rest << 1 ^ (rest >> 9) * 0x537;
        var bits = (mask << 10 | rest) ^ 0x5412;
        var n = dark.GetLength(0);
        void Set(int x, int y, int i) { dark[x, y] = i < 0 || (bits >> i & 1) != 0; if (taken is not null) taken[x, y] = true; }
        for (var i = 0; i <= 5; i++) Set(8, i, i);
        Set(8, 7, 6); Set(8, 8, 7); Set(7, 8, 8);
        for (var i = 9; i < 15; i++) Set(14 - i, 8, i);
        for (var i = 0; i < 8; i++) Set(n - 1 - i, 8, i);
        for (var i = 8; i < 15; i++) Set(8, n - 15 + i, i);
        Set(8, n - 8, -1);
    }

    static void Zigzag(bool[,] dark, bool[,] taken, byte[] all)
    {
        int n = dark.GetLength(0), i = 0;
        for (var right = n - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (var k = 0; k < n; k++) for (var j = 0; j < 2; j++)
            {
                var x = right - j;
                var y = (right + 1 & 2) == 0 ? n - 1 - k : k;
                if (taken[x, y] || i >= all.Length * 8) continue;
                dark[x, y] = (all[i >> 3] >> 7 - (i & 7) & 1) != 0;
                i++;
            }
        }
    }

    static bool Masked(int mask, int x, int y) => mask switch
    {
        0 => (x + y) % 2 == 0, 1 => y % 2 == 0, 2 => x % 3 == 0, 3 => (x + y) % 3 == 0, 4 => (x / 3 + y / 2) % 2 == 0,
        5 => x * y % 2 + x * y % 3 == 0, 6 => (x * y % 2 + x * y % 3) % 2 == 0, _ => ((x + y) % 2 + x * y % 3) % 2 == 0
    };

    static int Penalty(bool[,] t)
    {
        int n = t.GetLength(0), bad = 0, black = 0;
        bool[] finder = [true, false, true, true, true, false, true];
        for (var turn = 0; turn < 2; turn++)
            for (var a = 0; a < n; a++)
            {
                bool At(int b) => turn == 0 ? t[b, a] : t[a, b];
                var run = 1;
                for (var b = 1; b <= n; b++)
                {
                    if (b < n && At(b) == At(b - 1)) { run++; continue; }
                    if (run >= 5) bad += run - 2;
                    run = 1;
                }
                for (var b = 0; b + 7 <= n; b++)
                {
                    if (!finder.Select((on, i) => At(b + i) == on).All(same => same)) continue;
                    bool White(int from) => Enumerable.Range(from, 4).All(i => i < 0 || i >= n || !At(i));
                    if (White(b - 4) || White(b + 7)) bad += 40;
                }
            }
        for (var y = 0; y < n; y++) for (var x = 0; x < n; x++)
        {
            if (t[x, y]) black++;
            if (x + 1 < n && y + 1 < n && t[x, y] == t[x + 1, y] && t[x, y] == t[x, y + 1] && t[x, y] == t[x + 1, y + 1]) bad += 3;
        }
        return bad + Math.Abs(black * 20 - n * n * 10) / (n * n) * 10;
    }
}
