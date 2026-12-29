using Godot;

namespace Omnigrave.Duel;

/// <summary>Writes a moving GIF, picture by picture: one palette for all, and of each picture only what changed. No thread of its own: call it away from the main one.</summary>
public sealed class Gif(int wide, int high)
{
    // Colours are told apart by 5 bits each; the last place of the palette is "as before".
    const int Same = 255;
    readonly MemoryStream _out = new();
    readonly byte[] _near = new byte[1 << 15];
    readonly byte[] _palette = new byte[768];
    byte[]? _shown;
    byte[]? _waiting;
    (int X, int Y, int W, int H) _place;
    int _delay;

    /// <summary>Chooses the colours from some of the pictures (RGB, 3 bytes a point). Call it once, before the first <see cref="Add"/>.</summary>
    public void Colors(IEnumerable<byte[]> samples)
    {
        var (count, sums) = (new long[1 << 15], new long[3 << 15]);
        foreach (var p in samples)
            for (var i = 0; i + 2 < p.Length; i += 3)
            {
                var k = Key(p, i);
                count[k]++; sums[k * 3] += p[i]; sums[k * 3 + 1] += p[i + 1]; sums[k * 3 + 2] += p[i + 2];
            }
        var used = Enumerable.Range(0, 1 << 15).Where(k => count[k] > 0).ToArray();
        // Rare colours count too, or a small bright card loses its own to a large dark table.
        double Weight(int k) => Math.Sqrt(count[k]);
        double Part(int k, int c) => sums[k * 3 + c] / (double)count[k];
        (double Worth, int Way) Look(int[] keys)
        {
            var best = (0.0, 0);
            for (var c = 0; c < 3; c++)
            {
                double w = 0, m = 0, s = 0;
                foreach (var k in keys) { var (a, v) = (Weight(k), Part(k, c)); w += a; m += a * v; s += a * v * v; }
                var spread = s - m * m / w;
                if (spread > best.Item1) best = (spread, c);
            }
            return best;
        }
        var boxes = new PriorityQueue<(int[] Keys, int Way), double>();
        var done = new List<int[]>();
        if (used.Length > 0) { var (worth, way) = Look(used); boxes.Enqueue((used, way), -worth); }
        while (boxes.Count > 0 && boxes.Count + done.Count < Same)
        {
            var (keys, way) = boxes.Dequeue();
            if (keys.Length < 2) { done.Add(keys); continue; }
            Array.Sort(keys, (a, b) => Part(a, way).CompareTo(Part(b, way)));
            double all = keys.Sum(Weight), mean = keys.Sum(k => Weight(k) * Part(k, way)) / all;
            var cut = Math.Clamp(Array.FindIndex(keys, k => Part(k, way) > mean), 1, keys.Length - 1);
            foreach (var half in new[] { keys[..cut], keys[cut..] }) { var (worth, next) = Look(half); boxes.Enqueue((half, next), -worth); }
        }
        done.AddRange(boxes.UnorderedItems.Select(b => b.Element.Keys));
        for (var n = 0; n < done.Count; n++)
        {
            var total = done[n].Sum(k => count[k]);
            for (var c = 0; c < 3; c++) _palette[n * 3 + c] = (byte)(done[n].Sum(k => sums[k * 3 + c]) / total);
        }
        for (var k = 0; k < 1 << 15; k++)
        {
            int r = (k >> 10) * 255 / 31, g = (k >> 5 & 31) * 255 / 31, b = (k & 31) * 255 / 31, least = int.MaxValue;
            for (var n = 0; n < done.Count; n++)
            {
                int x = r - _palette[n * 3], y = g - _palette[n * 3 + 1], z = b - _palette[n * 3 + 2], far = 3 * x * x + 5 * y * y + 2 * z * z;
                if (far < least) { least = far; _near[k] = (byte)n; }
            }
        }
        _out.Write("GIF89a"u8);
        Two(wide); Two(high);
        _out.Write([0xF7, 0, 0]);
        _out.Write(_palette);
        // For ever.
        _out.Write([0x21, 0xFF, 11]); _out.Write("NETSCAPE2.0"u8); _out.Write([3, 1, 0, 0, 0]);
    }

    static int Key(byte[] p, int i) => p[i] >> 3 << 10 | p[i + 1] >> 3 << 5 | p[i + 2] >> 3;
    void Two(int n) { _out.WriteByte((byte)n); _out.WriteByte((byte)(n >> 8)); }

    /// <summary>One more picture, shown for `hundredths` of a second.</summary>
    public void Add(byte[] rgb, int hundredths)
    {
        var next = new byte[wide * high];
        for (var i = 0; i < next.Length; i++) next[i] = _near[Key(rgb, i * 3)];
        if (_shown is null) { Flush(); _waiting = next; _place = (0, 0, wide, high); _shown = next; _delay = hundredths; return; }
        int left = wide, top = high, right = -1, low = -1;
        for (var y = 0; y < high; y++)
            for (var x = 0; x < wide; x++)
                if (next[y * wide + x] != _shown[y * wide + x]) { left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); low = y; }
        // Nothing to see: the picture before stays longer.
        if (right < 0) { _delay += hundredths; return; }
        Flush();
        _place = (left, top, right - left + 1, low - top + 1);
        _waiting = new byte[_place.W * _place.H];
        for (var y = 0; y < _place.H; y++)
            for (var x = 0; x < _place.W; x++)
            {
                var at = (top + y) * wide + left + x;
                _waiting[y * _place.W + x] = next[at] == _shown[at] ? (byte)Same : next[at];
            }
        _shown = next;
        _delay = hundredths;
    }

    void Flush()
    {
        if (_waiting is null) return;
        _out.Write([0x21, 0xF9, 4, 0x05]); Two(Math.Min(_delay, 65535)); _out.WriteByte(Same); _out.WriteByte(0);
        _out.WriteByte(0x2C); Two(_place.X); Two(_place.Y); Two(_place.W); Two(_place.H); _out.WriteByte(0);
        Pack(_waiting);
        _waiting = null;
    }

    /// <summary>LZW with codes of 9 to 12 bits, in blocks of 255 bytes.</summary>
    void Pack(byte[] points)
    {
        const int clear = 256, end = 257;
        _out.WriteByte(8);
        var block = new byte[255];
        int held = 0, bits = 0, filled = 0, size = 9, next = end + 1;
        var known = new Dictionary<int, int>();
        void Put(int code)
        {
            held |= code << bits; bits += size;
            while (bits >= 8) { block[filled++] = (byte)held; held >>= 8; bits -= 8; if (filled == 255) Send(); }
        }
        void Send() { if (filled == 0) return; _out.WriteByte((byte)filled); _out.Write(block, 0, filled); filled = 0; }
        Put(clear);
        int word = points[0];
        for (var i = 1; i < points.Length; i++)
        {
            var longer = word << 8 | points[i];
            if (known.TryGetValue(longer, out var code)) { word = code; continue; }
            Put(word);
            if (next == 4096) { Put(clear); known.Clear(); size = 9; next = end + 1; }
            else { if (next == 1 << size) size++; known[longer] = next++; }
            word = points[i];
        }
        Put(word);
        if (next == 1 << size && size < 12) size++;
        Put(end);
        if (bits > 0) { block[filled++] = (byte)held; if (filled == 255) Send(); }
        Send();
        _out.WriteByte(0);
    }

    public byte[] End() { Flush(); _out.WriteByte(0x3B); return _out.ToArray(); }
}
