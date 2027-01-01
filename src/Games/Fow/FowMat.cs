using Godot;
using Omnigrave.Tables;

namespace Omnigrave.Games.Fow;

/// <summary>
/// The free table of Force of Will, from `mat` in the game's skin.json and what a small screen changes of it: cards in play fill the
/// field as large as they fit, stones lie in one row by name, every pile has its own place. A piece's zone is "field", "stone",
/// "payment", "hand", the name of a pile, or "left" and "right" for what has no place of its own.
/// </summary>
public sealed partial class FowMat : TableLayout
{
    sealed record Spot(float X, float Y, float Size, bool Rare, bool Turns);
    sealed record Rest(float X, float Y, float Step, float Size, float Room);
    /// <summary>Cards in one row before there are two: on a phone the field is so low that a second row would make them tiny.</summary>
    readonly int _line = 6;
    readonly float _top, _bottom, _high, _half, _stoneY, _stone, _stoneWide, _payY, _pay;
    readonly Dictionary<string, Spot> _piles = [];
    readonly Dictionary<string, Rest> _rest = [];
    readonly List<Slot> _boxes = [];
    /// <summary>A cost is being paid: the stones lie in piles to press.</summary>
    public bool Paying;

    public FowMat(J skin, string form = "") : base(skin, form, _ => null)
    {
        J mat = skin["mat"], own = skin["touch"][form]["mat"];
        J V(string part) => own.Has(part) ? own[part] : mat[part];
        var field = V("field");
        _wide = (4.8f, mat["field"]["top"].F, mat["field"]["bottom"].F);
        (_top, _bottom, _high, _half) = (field["top"].F, field["bottom"].F, field["size"].F, form == "" ? 4.55f : field["half"].FOr(4.85f));
        if (form is "tall" or "low") _line = form == "low" ? 10 : 9;
        var stones = V("stones");
        (_stoneY, _stone, _stoneWide) = (stones["y"].F, stones["size"].F, stones["wide"].F);
        (_payY, _pay) = (V("payment").F, V("paySize").FOr(.86f));
        foreach (var from in new[] { mat, own })
        {
            // A zone few decks have shows its outline while it holds a card.
            foreach (var (name, p) in from["piles"].Pairs) _piles[name] = new(p["x"].F, p["y"].F, p["size"].F, name is "Runes" or "Life break" or "SUB-RULER", p["turns"].Bool);
            foreach (var (name, r) in from["rest"].Pairs) _rest[name] = new(r["x"].F + (form == "" && name == "left" ? Aside : 0), r["y"].F, r["step"].F, r["size"].F, r["room"].F);
        }
        // As wide as a rested ruler, so that it covers nothing beside it.
        if (form == "" && _piles.TryGetValue("RULER", out var ruler)) _piles["RULER"] = ruler with { X = -6.4f, Size = 1.34f, Turns = true };
        // A rested ruler reaches over to the removed cards.
        if (form == "" && _piles.TryGetValue("Removed", out var out_)) _piles["Removed"] = out_ with { X = out_.X + .09f };
        // Held sideways the name of the stone deck would run into the counters of a ruler.
        if (form == "low" && _piles.TryGetValue("Stone deck", out var stack)) _piles["Stone deck"] = stack with { X = stack.X + .38f, Y = stack.Y + .04f };
        // The table asks here which zones are piles.
        foreach (var (name, p) in _piles) Zones[name] = new(name, "pile", false, p.X, p.Y, 1, 1, p.Size, 0, false, 1, true, false, []);
        foreach (var (name, b) in own.Has("boxes") ? own["boxes"].Pairs : mat["boxes"].Select(b => (b["name"].Str, b)))
            foreach (var s in Both) _boxes.Add(new(name, -1, s, b["x"].F * s, b["y"].F * s, b["w"].F, b["h"].F, Row: true));
    }
    /// <summary>The sub-ruler and what stands by lie this much nearer to the middle than on the mat: a rested ruler would cover the first letter of the name.</summary>
    const float Aside = .15f;
    static readonly float[] Lanes = [0, -1.75f, 1.75f, -3.5f, 3.5f];
    static readonly int[] Both = [1, -1];

    /// <summary>The zone of a piece on this table: its own place, or the side where the rest lies.</summary>
    string At(string zone) => zone is "field" or "stone" or "payment" or "hand" || _piles.ContainsKey(zone) ? zone : zone is "right" or "Deck" or "Grave" or "Removed" or "Runes" ? "right" : "left";

    protected override IEnumerable<Slot> Outlines() => _boxes.Concat(Both.SelectMany(s => _piles.Where(p => !p.Value.Rare || _used.Contains((p.Key, s))).Select(p => new Slot(p.Key, 0, s, p.Value.X * s, p.Value.Y * s, p.Value.Turns ? p.Value.Size : p.Value.Size * Aspect, p.Value.Size, Pile: true)))).Concat(_lone);
    /// <summary>The rare zones that hold a card, and the places of cards without a zone of their own.</summary>
    HashSet<(string, int)> _used = [];
    List<Slot> _lone = [];

    public override Dictionary<string, Berth> Place(IReadOnlyList<Piece> pieces, IReadOnlyList<Tables.Spot> open)
    {
        Dictionary<string, Berth> at = [];
        List<Slot> lone = [];
        foreach (var side in Both)
        {
            var mine = pieces.Where(p => p.Side == side && p.Zone != "hand").ToList();
            void Put(Piece p, float x, float y, float size, float z = .002f, bool turned = false, bool under = false) => at[p.Key] = new(x * side, y * side, z, size, turned || p.Turned, 0, y * side, under);
            // A phone has no place beside the field: a spell that finds no free lane there stands in the row.
            var row = mine.Where(p => p.Zone == "field").ToList();
            var boxes = Field(row, side);
            if (_line > 6 && mine.Where(p => p.Title == "Spell" && p.Zone != "field").ToList() is { Count: > 0 } spells
                && Lanes.Count(x => boxes.All(b => Math.Abs(x - b.X) > 1.03f + b.Size / 2 || Math.Abs(-1.46f - b.Y) > 1.14f + b.Size / 2)) < spells.Count)
            {
                mine.RemoveAll(spells.Contains);
                boxes = Field([.. row, .. spells], side);
            }
            foreach (var b in boxes)
            {
                var turned = b.Card.Turned;
                for (var j = 0; j < b.Under.Count; j++)
                {
                    var off = (b.Under.Count - j) * b.Lip;
                    Put(b.Under[j], b.X + (turned ? off : 0), b.Y + (turned ? 0 : off), b.Size, .002f + j * .012f, turned, true);
                }
                Put(b.Card, b.X, b.Y, b.Size, .002f + b.Under.Count * .012f);
                // Its counters stay apart from those of the next card.
                at[b.Card.Key] = at[b.Card.Key] with { Near = 2 * b.W - .12f };
            }
            var groups = mine.Where(p => p.Zone == "stone").GroupBy(p => p.Name).Select(g => g.ToList()).ToList();
            if (side == 1 && Paying) Pay(groups, mine.Find(p => p.Zone == "payment"), Put); else Stones(groups, Put);
            foreach (var rail in new[] { "left", "right" })
            {
                var rest = new List<Piece>();
                foreach (var p in mine.Where(p => p.Zone is not ("field" or "stone" or "payment")))
                {
                    var zone = At(p.Zone);
                    if (_piles.TryGetValue(zone, out var spot)) { if (rail == "left") Put(p, spot.X, spot.Y, spot.Size); }
                    else if (zone == rail && !(p.Title == "Spell" && Stage(p))) rest.Add(p);
                }
                // A spell shows large in the first free lane of the field, and at the side when there is none.
                bool Stage(Piece p)
                {
                    foreach (var x in Lanes)
                    {
                        if (at.Values.Any(o => Math.Abs(x * side - o.X) <= 1.03f + o.Size / 2 && Math.Abs(-1.46f * side - o.Y) <= 1.14f + o.Size / 2)) continue;
                        Put(p, x, -1.46f, 1.94f);
                        return true;
                    }
                    return false;
                }
                if (!_rest.TryGetValue(rail, out var r)) continue;
                if (r.Room > 0 && rest.Count > 0) lone.Add(new(rail, -1, side, r.X * side, r.Y * side, r.Size * Aspect + Math.Min(r.Room, (rest.Count - 1) * r.Size * .5f), r.Size));
                for (var i = 0; i < rest.Count; i++)
                    if (r.Room > 0) Put(rest[i], r.X + (i % 2 == 1 ? 1 : -1) * ((i + 1) / 2) * Math.Min(r.Size * .5f, r.Room / 2 / Math.Max(1, rest.Count / 2)), r.Y, r.Size, .002f + i * .01f);
                    else
                    {
                        // Many of them close up, so that none lies on the other player's side. The sub-ruler keeps its own place, with room for the name between.
                        int first = rest[0].Zone == "SUB-RULER" ? 1 : 0, more = rest.Count - 1 - first;
                        float from = r.Y + first * (r.Step + .07f), step = more > 0 ? Math.Min(r.Step, Math.Max(.08f, (-.52f - from) / more)) : r.Step;
                        if (step == r.Step || i < first) lone.Add(new(rail, -1, side, r.X * side, (i < first ? r.Y : from + (i - first) * step) * side, r.Size * Aspect, r.Size));
                        Put(rest[i], r.X, i < first ? r.Y : from + (i - first) * step, r.Size, .002f + (step < r.Step ? (rest.Count - i) * .01f : 0));
                    }
            }
        }
        HashSet<(string, int)> used = [.. pieces.Where(p => _piles.TryGetValue(p.Zone, out var spot) && spot.Rare).Select(p => (p.Zone, p.Side))];
        if (!used.SetEquals(_used) || !lone.SequenceEqual(_lone)) { (_used, _lone) = (used, lone); Redraw(); }
        return at;
    }

    delegate void Lay(Piece p, float x, float y, float size, float z = .002f, bool turned = false, bool under = false);

    /// <summary>One row, by name, the rested ones beside the upright ones of their name. It closes up when it would grow too wide.</summary>
    void Stones(List<List<Piece>> groups, Lay put)
    {
        var line = groups.SelectMany((g, i) => g.OrderBy(c => c.Turned).Select(c => (Card: c, Group: i))).ToList();
        if (line.Count == 0) return;
        List<float> at = [0];
        for (var i = 1; i < line.Count; i++)
        {
            var (a, b) = (line[i - 1], line[i]);
            // A turned card is as wide as it is tall, so the step into the turned ones is longer.
            at.Add(at[^1] + _stone * (a.Group != b.Group ? a.Card.Turned || b.Card.Turned ? 1.2f : .95f : a.Card.Turned != b.Card.Turned ? .94f : .52f));
        }
        var k = Math.Min(1, (_stoneWide - _stone) / Math.Max(at[^1], 1e-6f));
        for (var i = 0; i < line.Count; i++) put(line[i].Card, (at[i] - at[^1] / 2) * k, _stoneY, _stone, .001f + i * .008f);
    }

    /// <summary>The card that is paid for, then the stones in piles by name with the used ones beside them.</summary>
    void Pay(List<List<Piece>> groups, Piece? staged, Lay put)
    {
        const float Step = .28f, Base = 2.25f;
        var wide = Math.Min(9.35f, _stoneWide + .9f);
        // Where that is too much for the table, as on a phone, a pile takes no more room than its cards need: they stay large enough for a finger.
        var tight = groups.Sum(g => Base + (g.Count - 1) * Step) + (staged is null ? 0 : 1.65f) > wide;
        float Room(List<Piece> g) => (!tight ? Base : g.Any(c => c.Turned) ? g.All(c => c.Turned) ? 1.2f : 1.95f : .95f) + (g.Count - 1) * Step;
        float stage = staged is null ? 0 : tight ? 1.15f : 1.65f, total = groups.Sum(Room) + stage, scale = Math.Min(tight ? 1.1f : 1, wide / Math.Max(total, .1f)), start = stage;
        if (staged is not null) put(staged, (stage / 2 - total / 2) * scale, _payY, _pay * scale);
        foreach (var g in groups)
        {
            float span = Room(g), middle = (start + span / 2 - total / 2) * scale;
            List<Piece> up = [.. g.Where(c => !c.Turned)], spent = [.. g.Where(c => c.Turned)];
            var n = 0;
            foreach (var row in new[] { up, spent })
            {
                var off = up.Count == 0 || spent.Count == 0 ? 0 : row == up ? -.53f - (spent.Count - 1) * Step / 2 : .4f + (up.Count - 1) * Step / 2;
                for (var i = 0; i < row.Count; i++) put(row[i], middle + (off + (i - (row.Count - 1) / 2f) * Step) * scale, _payY, _pay * scale, .001f + n++ * .008f);
            }
            start += span;
        }
    }

    // ---- the field ----
    new sealed class Box
    {
        public required Piece Card;
        public required List<Piece> Under;
        public float Size, Lip, W, Up, Down, HomeX, HomeY, X, Y;
        public bool Clash(float x, float y, Box o) => Math.Abs(x - o.X) < W + o.W - 1e-4f && y - Down < o.Y + o.Up - 1e-4f && y + Up > o.Y - o.Down + 1e-4f;
    }

    static string Root(Dictionary<string, Piece> all, Piece p)
    {
        HashSet<string> seen = [];
        var c = p;
        while (c.Host is { } h && all.TryGetValue(h, out var on)) { if (!seen.Add(c.Key)) return p.Key; c = on; }
        return c.Key;
    }

    /// <summary>The cards in play, in one row up to `_line`, then in more, as large as they fit. A card the player moved lies where it was put, or at the nearest free place.</summary>
    List<Box> Field(List<Piece> field, int side)
    {
        var (saved, split) = side > 0 ? (Saved, Split) : (_theirs, _theirSplit);
        _on[side > 0 ? 0 : 1] = field;
        Dictionary<string, Piece> byKey = [];
        foreach (var p in field) byKey.TryAdd(p.Key, p);
        Dictionary<string, List<Piece>> under = [];
        foreach (var p in field)
        {
            var root = split.Contains(p.Key) ? p.Key : Root(byKey, p);
            if (!under.TryGetValue(root, out var l)) under[root] = l = [];
            if (root != p.Key) l.Add(p);
        }
        var roots = field.Where(p => under.ContainsKey(p.Key)).ToList();
        var n = roots.Count;
        if (n == 0) return _boxesOf[side > 0 ? 0 : 1] = [];
        int rows = n <= _line ? 1 : Math.Clamp((int)MathF.Ceiling(MathF.Sqrt(n / 5f)), 2, 5), cols = (n + rows - 1) / rows;
        float dx = 2 * _half / cols, dy = (_top - _bottom) / rows, step = roots.Any(c => c.Turned && under[c.Key].Count > 0) ? dx : Math.Min(dx, 2.45f);
        var boxes = roots.Select((card, i) =>
        {
            var kids = under[card.Key];
            float lip = Math.Min(.23f, .48f / Math.Max(1, kids.Count)), extra = lip * kids.Count, width = card.Turned ? 1 + 2 * extra : .717f, height = card.Turned ? .717f : 1 + extra;
            var size = Math.Min(card.Turned ? 1.76f : _high, Math.Min((dx - .19f) / width, (dy - .42f) / Math.Max(1, height)));
            float half = size * (card.Turned ? .717f : 1) / 2, words = Math.Min(size < 1.65f ? 1.07f : 1.29f, dx - .19f);
            int row = i / cols, count = Math.Min(cols, n - row * cols);
            var b = new Box { Card = card, Under = kids, Size = size, Lip = lip * size, W = Math.Max(width * size, words) / 2 + .09f, Down = half + .31f, Up = half + .05f + (card.Turned ? 0 : extra * size) };
            b.HomeX = b.X = (i % cols - (count - 1) / 2f) * step;
            b.HomeY = b.Y = _top - (row + .5f) * dy + (b.Down - b.Up) / 2;
            return b;
        }).ToList();
        // Rows stand half a step apart, so that a card's numbers lie in the open between the cards of the next row.
        if (rows > 1 && cols > 1)
        {
            float wide = 2 * boxes.Max(b => b.W), room = 2 * _half - wide;
            step = Math.Min(step, Math.Max(wide, room / (cols - .5f)));
            // A last row that is an odd number short stands between the places of a full one by itself.
            var shift = rows == 2 && (rows * cols - n) % 2 == 1 ? 0 : Math.Clamp((room - (cols - 1) * step) / 2, 0, step / 4);
            for (var i = 0; i < n; i++)
            {
                int row = i / cols, count = Math.Min(cols, n - row * cols);
                boxes[i].HomeX = boxes[i].X = (i % cols - (count - 1) / 2f) * step + (row % 2 == 1 ? 1 : -1) * ((cols - count) % 2 != 0 ? -1 : 1) * shift;
            }
        }
        // Turned cards take the room they need from the upright ones, so that all in a row keep one size.
        if (rows == 1 && boxes.Max(b => b.Size) > boxes.Min(b => b.Size) * 1.03f)
        {
            float Breadth(Box b) => b.Card.Turned ? 1 + 2 * b.Lip / b.Size * b.Under.Count : .717f;
            float all = boxes.Sum(Breadth), size = Math.Min(boxes.Max(b => b.Size), (2 * _half - .19f * n) / all);
            float gap = Math.Min(2 * _half - all * size, 2.45f * n - all * size) / n, x = -(all * size + gap * n) / 2;
            foreach (var b in boxes)
            {
                float tall = b.Lip / b.Size * b.Under.Count, own = Math.Min(size, (dy - .42f) / (b.Card.Turned ? 1 : 1 + tall)), cell = Breadth(b) * size + gap, half = own * (b.Card.Turned ? .717f : 1) / 2;
                b.W = Math.Max(Breadth(b) * size, Math.Min(size < 1.65f ? 1.07f : 1.29f, cell - .19f)) / 2 + .09f;
                (b.Lip, b.Size) = (b.Lip / b.Size * own, own);
                (b.Down, b.Up) = (half + .31f, half + .05f + (b.Card.Turned ? 0 : tall * own));
                b.HomeX = b.X = x + cell / 2;
                b.HomeY = b.Y = _top - dy / 2 + (b.Down - b.Up) / 2;
                x += cell;
            }
        }
        else if (rows > 1 && boxes.Where(b => b.Under.Count == 0).Select(b => b.Size).DefaultIfEmpty(0).Min() is > 0 and var least)
            foreach (var b in boxes.Where(b => b.Under.Count == 0)) b.Size = least;
        bool Put(Box b) => saved.ContainsKey(b.Card.Key);
        foreach (var b in boxes.Where(Put)) { var p = Lies(saved[b.Card.Key]); (b.X, b.Y) = (p.X, p.Y); }
        List<Box> taken = [];
        foreach (var b in boxes.OrderByDescending(Put))
        {
            // The first grid is sure to hold every card.
            if (Free(b, taken) is not { } p) { foreach (var o in boxes) (o.X, o.Y) = (o.HomeX, o.HomeY); break; }
            (b.X, b.Y) = (p.X, p.Y);
            taken.Add(b);
        }
        return _boxesOf[side > 0 ? 0 : 1] = boxes;
    }

    /// <summary>The nearest place without a card. It lies at the wish, at an edge of another card, or where two edges cross.</summary>
    Vector2? Free(Box b, List<Box> taken)
    {
        float lo = b.W - _half, hi = _half - b.W, min = _bottom + b.Down, max = _top - b.Up;
        float x = Math.Max(lo, Math.Min(hi, b.X)), y = Math.Max(min, Math.Min(max, b.Y));
        if (!taken.Any(o => b.Clash(x, y, o))) return new(x, y);
        List<float> xs = [x], ys = [y];
        foreach (var o in taken) { xs.Add(o.X - o.W - b.W); xs.Add(o.X + o.W + b.W); ys.Add(o.Y - o.Down - b.Up); ys.Add(o.Y + o.Up + b.Down); }
        var best = float.MaxValue;
        Vector2? at = null;
        foreach (var u in xs)
            foreach (var v in ys)
            {
                var d = (u - x) * (u - x) + (v - y) * (v - y);
                if (d >= best || u < lo - 1e-4f || u > hi + 1e-4f || v < min - 1e-4f || v > max + 1e-4f || taken.Any(o => b.Clash(u, v, o))) continue;
                (best, at) = (d, new(u, v));
            }
        return at;
    }
}
