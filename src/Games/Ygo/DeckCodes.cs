using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Omnigrave.Screens;

namespace Omnigrave.Games.Ygo;

/// <summary>A deck that was read. Cards that are not here are named in `Unknown`. `From` is the program whose library it came out of, `Saved` the deck of an Omnigrave file.</summary>
sealed class ReadDeck { public Zones Zones = []; public List<string> Unknown = []; public string Name = "", Cover = "", From = ""; public Deck? Saved; }

/// <summary>A deck as passcodes, before the cards are known.</summary>
sealed class RawDeck { public string Name = "", Cover = ""; public List<string> Main = [], Extra = [], Side = []; public int Cards => Main.Count + Extra.Count; }

/// <summary>Decks as text: ydke:// links, .ydk files, YGO Omega's codes and lists of card names.</summary>
static partial class Codes
{
    public const string Placeholder = "YGO Omega code, ydke://, .ydk or card list", Nothing = "No deck found. Use a deck code, a .ydk file or a card list.";
    public static readonly string[] Endings = [".ydk", ".txt", ".data", ".csv", ".json"];

    // ---- reading ----
    public static ReadDeck? Read(Catalog all, string text)
    {
        var raw = Link(text) ?? File_(text) ?? Omega.Code(text);
        return raw is null ? Names(all, text) : raw.Cards > 0 ? Known(all, raw) : null;
    }

    /// <summary>All decks in the opened files. An Omnigrave file and YGO Omega's library hold many; any other holds one, named after the file.</summary>
    public static List<ReadDeck> Read(Catalog all, List<CardFile> files)
    {
        List<ReadDeck> got = [];
        foreach (var f in files)
        {
            var text = f.Text;
            if (DecksFile.Is(text)) { got.AddRange(DecksFile.Read(Catalog.Game, text).Select(d => new ReadDeck { Name = d.Name, Zones = d.Zones, Saved = d })); continue; }
            var many = Omega.Backup(text) ?? (f.Name.EndsWith(".data", StringComparison.OrdinalIgnoreCase) || f.Name.EndsWith(".bson", StringComparison.OrdinalIgnoreCase) ? Omega.Library(f.Bytes) : null);
            if (many is not null) { foreach (var m in many) { var d = Known(all, m); d.From = "YGO Omega"; got.Add(d); } continue; }
            if (Read(all, text) is not { } one) continue;
            if (one.Name == "") one.Name = Path.GetFileNameWithoutExtension(f.Name);
            got.Add(one);
        }
        return got;
    }

    static ReadDeck Known(Catalog all, RawDeck raw)
    {
        var d = new ReadDeck { Name = raw.Name, Cover = all.ByCode(raw.Cover)?.Id ?? "", Zones = new() { ["main"] = [], ["extra"] = [], ["side"] = [] } };
        foreach (var (part, codes) in new[] { ("main", raw.Main), ("extra", raw.Extra), ("side", raw.Side) })
            foreach (var code in codes)
            {
                if (all.ByCode(code) is not { } c) { var name = all.OmegaNames.GetValueOrDefault(code, code); if (!d.Unknown.Contains(name)) d.Unknown.Add(name); }
                // The file formats know no Skill, so it lies with the Main Deck there.
                else if (c.Frame == Frame.Skill) d.Zones["skill"] = [c.Id];
                // Codes and bare lists don't tell which cards belong in the Extra Deck.
                else d.Zones[part == "main" && c.Extra && raw.Extra.Count == 0 ? "extra" : part].Add(c.Id);
            }
        return d;
    }

    static RawDeck? Link(string text)
    {
        var at = text.IndexOf("ydke://", StringComparison.OrdinalIgnoreCase);
        if (at < 0) return null;
        var parts = text[(at + 7)..].Split('!');
        if (parts.Length < 3) return null;
        var d = new RawDeck();
        foreach (var (list, code) in new[] { (d.Main, parts[0]), (d.Extra, parts[1]), (d.Side, parts[2]) })
        {
            var bytes = new byte[code.Length];
            if (!Convert.TryFromBase64String(code.Trim(), bytes, out var n)) return null;
            for (var i = 0; i + 4 <= n; i += 4) list.Add(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i)).ToString());
        }
        return d;
    }

    static RawDeck? File_(string text)
    {
        var lines = text.Split('\n').Select(l => l.Trim()).Where(l => l != "").ToList();
        var d = new RawDeck();
        // Nothing but passcodes is a Main Deck.
        var bare = lines.Count > 0 && lines.All(l => l.Length is >= 3 and <= 10 && l.All(char.IsAsciiDigit));
        var at = bare ? d.Main : null;
        foreach (var line in lines)
        {
            if (line[0] is '#' or '!')
            {
                var word = line[1..];
                if (word.StartsWith("main", StringComparison.OrdinalIgnoreCase)) at = d.Main;
                else if (word.StartsWith("extra", StringComparison.OrdinalIgnoreCase)) at = d.Extra;
                else if (word.StartsWith("side", StringComparison.OrdinalIgnoreCase)) at = d.Side;
                else if (word.StartsWith("name ")) d.Name = word[5..].Trim();
            }
            else if (at is not null && long.TryParse(string.Concat(line.TakeWhile(char.IsAsciiDigit)), out var code)) at.Add(code.ToString());
        }
        return at is null ? null : d;
    }

    static string Loose(string name) => string.Concat(CardText.Plain(name).Where(char.IsLetterOrDigit));
    [GeneratedRegex(@"^(main|extra|side|monsters?|spells?|traps?)(\s+deck)?\s*(\(\d+\))?\s*:?\s*\d*$", RegexOptions.IgnoreCase)] private static partial Regex Heading();
    [GeneratedRegex(@"^(\d{1,2})\s*[x×]?\s+(.+)$", RegexOptions.IgnoreCase)] private static partial Regex Before();
    [GeneratedRegex(@"^(.+?)\s+[x×]\s*(\d{1,2})$", RegexOptions.IgnoreCase)] private static partial Regex After();
    [GeneratedRegex(@"\s*[(\[][^)\]]*[)\]]\s*$")] private static partial Regex Note();

    /// <summary>A card on each line: "3 Dark Magician", "Dark Magician x3" or the bare name, under Main, Extra and Side.</summary>
    static ReadDeck? Names(Catalog all, string text)
    {
        var byName = new Dictionary<string, Card>();
        foreach (var c in all.Names) byName.TryAdd(Loose(c.Name), c);
        var d = new ReadDeck { Zones = new() { ["main"] = [], ["extra"] = [], ["side"] = [] } };
        var side = false;
        foreach (var whole in text.Split('\n'))
        {
            var line = whole.Trim().TrimStart('•', '*', '-', ' ', '\t');
            if (line == "" || line[0] == '#' || line.StartsWith("//") || new[] { "total", "deck name", "created" }.Any(w => line.StartsWith(w, StringComparison.OrdinalIgnoreCase) && (line.Length == w.Length || !char.IsLetterOrDigit(line[w.Length])))) continue;
            if (Heading().Match(line) is { Success: true } head) { side = head.Groups[1].Value.StartsWith("side", StringComparison.OrdinalIgnoreCase); continue; }
            // A number may belong to the name ("7 Colored Fish"), so the whole line comes first.
            List<(string Name, int Copies)> tries = [(line, 1)];
            if (Before().Match(line) is { Success: true } b) tries.Add((b.Groups[2].Value, int.Parse(b.Groups[1].Value)));
            if (After().Match(line) is { Success: true } a) tries.Add((a.Groups[1].Value, int.Parse(a.Groups[2].Value)));
            Card? hit = null;
            var copies = 0;
            foreach (var (name, n) in tries)
                if (hit is null && (byName.TryGetValue(Loose(name), out hit) || byName.TryGetValue(Loose(Note().Replace(name, "")), out hit))) copies = Math.Clamp(n, 1, 3);
            if (hit is null) { if (!d.Unknown.Contains(tries[^1].Name)) d.Unknown.Add(tries[^1].Name); continue; }
            for (var i = 0; i < copies; i++) d.Zones.Part(side && hit.Home != "skill" ? "side" : hit.Home).Add(hit.Id);
        }
        return d.Zones.Cards > 0 ? d : null;
    }

    // ---- writing ----
    static IEnumerable<string> Part(Zones z, string part) => (part == "main" ? z.GetValueOrDefault("skill") ?? [] : []).Concat(z.GetValueOrDefault(part) ?? []);

    public static string Ydk(Zones z, string name)
    {
        var b = new StringBuilder("#created by Omnigrave\n");
        if (name != "") b.Append("#name ").Append(name).Append('\n');
        foreach (var (head, part) in new[] { ("#main", "main"), ("#extra", "extra"), ("!side", "side") }) { b.Append(head).Append('\n'); foreach (var id in Part(z, part)) b.Append(id).Append('\n'); }
        return b.ToString();
    }

    public static string Ydke(Zones z) => "ydke://" + string.Concat(new[] { "main", "extra", "side" }.Select(p => Convert.ToBase64String(Numbers(Part(z, p))) + "!"));

    internal static byte[] Numbers(IEnumerable<string> ids)
    {
        var list = ids.Select(id => uint.TryParse(id, out var n) ? n : 0).ToList();
        var bytes = new byte[list.Count * 4];
        for (var i = 0; i < list.Count; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), list[i]);
        return bytes;
    }
}

/// <summary>What YGO Omega writes: deck codes, its library (Player.data) and its backup list (Decks_latest.csv).</summary>
static class Omega
{
    const int Most = 64 << 20;

    static byte[]? Unpack(byte[] bytes, bool gzip = false)
    {
        try
        {
            using var from = new MemoryStream(bytes);
            using Stream open = gzip ? new GZipStream(from, CompressionMode.Decompress) : new DeflateStream(from, CompressionMode.Decompress);
            using var to = new MemoryStream();
            var part = new byte[1 << 16];
            for (int n; (n = open.Read(part)) > 0;) { to.Write(part, 0, n); if (to.Length > Most) return null; }
            return to.ToArray();
        }
        catch (InvalidDataException) { return null; }
    }

    /// <summary>Base64 of packed bytes: how many cards in Main and Extra together, how many in Side, then their passcodes and the cover's.</summary>
    public static RawDeck? Code(string text)
    {
        var code = string.Concat(text.Where(c => !char.IsWhiteSpace(c))).Replace('-', '+').Replace('_', '/').TrimEnd('=');
        if (code.Length < 16 || code.Length > 8000 || code.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('+' or '/'))) return null;
        code = code.PadRight((code.Length + 3) / 4 * 4, '=');
        var packed = new byte[code.Length];
        if (!Convert.TryFromBase64String(code, packed, out var length) || Unpack(packed[..length]) is not { Length: >= 6 } raw || (raw.Length - 2) % 4 != 0) return null;
        int main = raw[0], side = raw[1], count = (raw.Length - 2) / 4;
        if (main == 0 || count - main - side is not (0 or 1)) return null;
        var ids = Enumerable.Range(0, count).Select(i => BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(2 + i * 4))).ToList();
        if (ids.Take(main + side).Any(id => id <= 0)) return null;
        return new() { Main = [.. ids.Take(main).Select(i => i.ToString())], Side = [.. ids.Skip(main).Take(side).Select(i => i.ToString())], Cover = count > main + side && ids[^1] > 0 ? ids[^1].ToString() : "" };
    }

    public static string Write(Zones z, string cover)
    {
        List<string> main = [.. z.GetValueOrDefault("main") ?? [], .. z.GetValueOrDefault("extra") ?? []], side = z.GetValueOrDefault("side") ?? [];
        if (main.Count > 255 || side.Count > 255) return "";
        using var to = new MemoryStream();
        using (var pack = new DeflateStream(to, CompressionLevel.Optimal, true)) { pack.Write([(byte)main.Count, (byte)side.Count]); pack.Write(Codes.Numbers([.. main, .. side, cover != "" ? cover : main.FirstOrDefault("0")])); }
        return Convert.ToBase64String(to.ToArray());
    }

    /// <summary>The backup list: "Name,Hash,Tags" on each line, the hash being a deck code. Null for any other text.</summary>
    public static List<RawDeck>? Backup(string text)
    {
        var lines = text.Split('\n');
        if (!lines[0].Replace("\"", "").StartsWith("name,hash", StringComparison.OrdinalIgnoreCase)) return null;
        List<RawDeck> got = [];
        foreach (var line in lines.Skip(1)) if (Fields(line.TrimEnd('\r')) is { Count: > 1 } f && Code(f[1]) is { } d) { d.Name = f[0].Trim(); got.Add(d); }
        return got;
    }

    static List<string> Fields(string line)
    {
        List<string> got = [];
        var b = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"') { if (quoted && i + 1 < line.Length && line[i + 1] == '"') { b.Append('"'); i++; } else quoted = !quoted; }
            else if (c == ',' && !quoted) { got.Add(b.ToString()); b.Clear(); }
            else b.Append(c);
        }
        got.Add(b.ToString());
        return got;
    }

    /// <summary>Every deck of Player.data: BSON, packed or not, with DeckList, a name, and in it MD, ED, SD and DC (the cover).</summary>
    public static List<RawDeck>? Library(byte[] bytes)
    {
        try
        {
            var plain = bytes.Length > 5 && BinaryPrimitives.ReadInt32LittleEndian(bytes) == bytes.Length && bytes[^1] == 0;
            var open = plain ? bytes : Unpack(bytes, bytes is [0x1f, 0x8b, ..]);
            if (open is null) return null;
            var at = 0;
            if (Document(open, ref at, 0).GetValueOrDefault("DeckList") is not Dictionary<string, object?> list) return null;
            static List<string> Codes(object? v) => v is Dictionary<string, object?> d ? [.. d.Values.Select(Number).Where(n => n > 0).Select(n => n.ToString())] : [];
            List<RawDeck> got = [];
            foreach (var (name, v) in list)
            {
                if (v is not Dictionary<string, object?> d) continue;
                var cover = Number(d.GetValueOrDefault("DC"));
                var deck = new RawDeck { Name = name, Main = Codes(d.GetValueOrDefault("MD")), Extra = Codes(d.GetValueOrDefault("ED")), Side = Codes(d.GetValueOrDefault("SD")), Cover = cover > 0 ? cover.ToString() : "" };
                if (deck.Cards > 0) got.Add(deck);
            }
            return got;
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { return null; }
    }
    static long Number(object? v) => v switch { long l => l, double d => (long)d, string s when long.TryParse(s, out var n) => n, _ => 0 };

    static Dictionary<string, object?> Document(byte[] b, ref int at, int depth)
    {
        var end = at + BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at)) - 1;
        if (depth > 32 || end < at + 4 || end >= b.Length) throw new InvalidDataException();
        at += 4;
        var doc = new Dictionary<string, object?>();
        while (at < end)
        {
            var kind = b[at++];
            var stop = Array.IndexOf(b, (byte)0, at);
            if (stop < 0 || stop > end) throw new InvalidDataException();
            var key = Encoding.UTF8.GetString(b, at, stop - at);
            at = stop + 1;
            object? value = null;
            int Length(ref int p) { var n = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(p)); p += 4; return n < 0 || p + n > end ? throw new InvalidDataException() : n; }
            switch (kind)
            {
                case 0x01: value = BinaryPrimitives.ReadDoubleLittleEndian(b.AsSpan(at)); at += 8; break;
                case 0x02: { var n = Length(ref at); value = Encoding.UTF8.GetString(b, at, Math.Max(0, n - 1)); at += n; break; }
                case 0x03 or 0x04: value = Document(b, ref at, depth + 1); break;
                case 0x05: { var n = Length(ref at); at += n + 1; break; }
                case 0x07: at += 12; break;
                case 0x08: at++; break;
                case 0x09 or 0x11 or 0x12: value = BinaryPrimitives.ReadInt64LittleEndian(b.AsSpan(at)); at += 8; break;
                case 0x10: value = (long)BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at)); at += 4; break;
                case 0x0a: break;
                default: throw new InvalidDataException();
            }
            doc[key] = value;
        }
        at = end + 1;
        return doc;
    }
}
