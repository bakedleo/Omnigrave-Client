using Godot;

namespace Omnigrave.Tables;

/// <summary>A drawn place: its middle and size in table units.</summary>
public sealed record Slot(string Zone, int Index, int Side, float X, float Y, float W, float H, bool Pile = false, bool Mark = false, bool Row = false, bool Above = false, bool Gap = false)
{
    public bool Is(Spot s) => s.Zone == Zone && s.Index == Index && (Side == 0 || s.Side == Side);
    public bool Holds(Vector3 p) { var r = Math.Max(W, H) / 2; return Math.Abs(p.X - X) <= r && Math.Abs(p.Y - Y) <= H / 2; }
}

/// <summary>Where a card lies: its middle, its height, turned or not. `Room` is the height of its place, for the words beside it.</summary>
public sealed record Berth(float X, float Y, float Z, float Size, bool Turned, float Room, float PlaceY, bool Under = false)
{
    /// <summary>In a flow row: how far the closest neighbour's middle is.</summary>
    public float Near { get; init; } = 99;
}

/// <summary>
/// Where the zones of a game lie, read from its skin.json (or a changed copy of it): `grid` gives the card height and the distances,
/// `zones` the rows, flow rows and piles. Positions are in table units, the viewer at the bottom.
/// </summary>
public class TableLayout
{
    public sealed record Zone(string Id, string Draw, bool Shared, float X, float Row, int Slots, float Pitch, float Size, float Turns, bool Flow, float Grow, bool Bare, bool Above, int[] Marks)
    {
        public bool Pile => Draw == "pile";
    }

    public readonly float Size, Dx, Dy, Lip, Fan, RowRoom, Radius;
    /// <summary>Width over height of a card.</summary>
    public readonly float Aspect;
    /// <summary>
    /// How thick one card is, as a part of its height. Trading cards are printed on 12 point stock, 0.305 mm, whatever the game; the layout may say
    /// otherwise with card.mm = { height, thick }. A game without that gives its card's height in <see cref="Tall"/>.
    /// </summary>
    public float Thin => _thick / _tall;
    public float Tall { init => _tall = _given ? _tall : value; }
    readonly float _thick = .305f, _tall = 88;
    readonly bool _given;
    readonly float? _close;
    readonly bool _within;
    public readonly Dictionary<string, Zone> Zones = [];
    /// <summary>What a phone's camera shows: half the width, the top and the bottom.</summary>
    public readonly Vector3? Box;

    /// <summary>`form` is one of the skin's own sizes for small screens ("tall", "low", "wide"), or empty.</summary>
    public TableLayout(J skin, string form = "", Func<Zone, Zone?>? change = null)
    {
        J touch = skin["touch"][form], own = touch["grid"], grid = skin["grid"];
        float G(string name, float other) => own[name].FOr(grid[name].FOr(other));
        (Size, Dx, Dy, Lip, Fan, RowRoom) = (G("size", 1.28f), G("dx", 1.55f), G("dy", 1.69f), G("lip", .13f), G("fan", .26f), G("room", .62f));
        _close = own.Has("close") ? own["close"].F : grid.Has("close") ? grid["close"].F : null;
        _within = own["within"].Bool || grid["within"].Bool;
        var card = skin["card"];
        Aspect = card.None ? .717f : card["width"].F / card["height"].F;
        Radius = card["radius"].FOr(.04f);
        if (card["mm"] is { None: false } mm) { _given = true; _tall = mm["height"].FOr(_tall); _thick = mm["thick"].FOr(_thick); }
        foreach (var z in skin["zones"])
        {
            var o = touch["zones"][z["id"].Str];
            J V(string name) => o.Has(name) ? o[name] : z[name];
            if (z["draw"].Str is not ("row" or "pile")) continue;
            var zone = new Zone(z["id"].Str, z["draw"].Str, z["side"].Str == "shared", V("x").F, V("row").F, V("slots").IntOr(1), V("pitch").FOr(1), V("size").FOr(1), V("turns").F, V("flow").Bool, V("grow").FOr(1), V("bare").Bool, V("above").Bool, [.. V("marks").Select(m => m.Int)]);
            if (change is not null) zone = change(zone);
            if (zone is not null) Zones[zone.Id] = zone;
        }
        if (touch["room"] is { None: false } room) Box = new(room["wide"].F / 2, room["half"].F + room["far"].F, -room["half"].F - room["own"].FOr(room["near"].F));
    }

    static float Middle(Zone z, int index) => z.X + (index - (z.Slots - 1) / 2f) * z.Pitch;

    // ---- the places ----
    List<Slot>? _slots;
    /// <summary>The outlines on the felt.</summary>
    public IReadOnlyList<Slot> Slots => _slots ??= [.. Outlines()];

    protected void Redraw() => _slots = null;

    protected virtual IEnumerable<Slot> Outlines()
    {
        foreach (var z in Zones.Values)
        {
            if (z.Bare) continue;
            if (z.Flow)
            {
                foreach (var side in new[] { 1, -1 }) yield return new(z.Id, -1, side, z.X * Dx * side, -z.Row * Dy * side, z.Slots * z.Pitch * Dx, Size * z.Size * z.Grow + RowRoom, Row: true);
                continue;
            }
            float h = Size * z.Size, w = Math.Max(h * Aspect, z.Turns);
            foreach (var side in z.Shared ? [0] : new[] { 1, -1 })
                for (var i = 0; i < (z.Pile ? 1 : z.Slots); i++)
                {
                    var s = side == 0 ? 1 : side;
                    yield return new(z.Id, i, side, Middle(z, i) * Dx * s, -z.Row * Dy * s, w, h, z.Pile, z.Marks.Contains(i), Above: z.Above);
                }
        }
    }

    /// <summary>The open places between the cards of flow rows, which move with them.</summary>
    public List<Slot> Gaps(IReadOnlyList<Piece> pieces, IReadOnlyList<Spot> open)
    {
        var all = new List<Slot>();
        foreach (var z in Zones.Values.Where(z => z.Flow))
            foreach (var side in new[] { 1, -1 })
                if (open.Any(o => o.Zone == z.Id && o.Side == side))
                    foreach (var (gap, _, x, y, size, _, _) in Flow(z, side, InRow(pieces, z.Id, side), pieces, open).Where(p => p.Piece is null))
                        all.Add(new(z.Id, gap, side, x, y, size * Aspect, size, Gap: true));
        return all;
    }

    static bool Lies(IReadOnlyList<Piece> all, Piece p) => p.Host is not null && all.Any(o => o.Key == p.Host && o.Zone == p.Zone);
    static List<Piece> Under(IReadOnlyList<Piece> all, Piece p) => [.. all.Where(o => o.Host == p.Key && o.Zone == p.Zone)];
    static List<Piece> InRow(IReadOnlyList<Piece> all, string zone, int side) => [.. all.Where(p => p.Zone == zone && p.Side == side && !Lies(all, p)).OrderBy(p => p.Slot)];

    // A flow row has no fixed places: its cards close up around the middle. Up to `Slots` fit at their size, more get smaller together, fewer larger.
    List<(int Gap, Piece? Piece, float X, float Y, float Size, float Lip, float Near)> Flow(Zone z, int side, List<Piece> cards, IReadOnlyList<Piece> all, IReadOnlyList<Spot> open)
    {
        var line = new List<(int Gap, Piece? Piece)>();
        var gaps = open.Where(o => o.Zone == z.Id && o.Side == side && o.On is null).Select(o => o.Index).Order().ToList();
        for (var i = 0; i <= cards.Count; i++)
        {
            line.AddRange(gaps.Where(g => Math.Min(cards.Count, g) == i).Select(g => (g, (Piece?)null)));
            if (i < cards.Count) line.Add((0, cards[i]));
        }
        if (line.Count == 0) return [];
        float h = Size * z.Size, pitch = z.Pitch * Dx, narrow = Aspect * h / 2;
        // How far each reaches to its owner's left and right: a turned card needs its height, and what lies under it.
        var reach = line.Select(l => l.Piece is { Turned: true } p ? (L: h / 2, R: h / 2 + Under(all, p).Count * Lip) : (L: narrow, R: narrow)).ToList();
        var tight = _close is not null && line.Count > z.Slots;
        float wide = z.Slots * pitch, bare = tight ? reach.Sum(r => r.L + r.R + _close!.Value) : 0, air = tight ? _close!.Value + Math.Max(0, wide - bare) / line.Count : .4f;
        var at = new List<float> { 0 };
        for (var i = 1; i < line.Count; i++) at.Add(at[^1] + Math.Max(tight ? 0 : pitch, reach[i - 1].R + reach[i].L + air));
        float last = at[^1] + (tight ? reach[^1].R - reach[0].L : 0), width = tight ? Math.Max(bare, wide) : last + pitch, share = Math.Min(z.Grow, wide / width);
        return [.. line.Select((l, i) => (l.Gap, l.Piece, (z.X * Dx + (at[i] - last / 2) * share) * side, -z.Row * Dy * side, h * share, Lip * share, Near(i) * share))];
        // How far the closest neighbour's middle is.
        float Near(int i) => Math.Min(i > 0 ? at[i] - at[i - 1] : 99, i + 1 < at.Count ? at[i + 1] - at[i] : 99);
    }

    // ---- the cards ----
    /// <summary>Where every card of the field lies. Hands are not in it.</summary>
    public virtual Dictionary<string, Berth> Place(IReadOnlyList<Piece> pieces, IReadOnlyList<Spot> open)
    {
        var at = new Dictionary<string, Berth>();
        void Lay(Piece p, float x, float y, float size, float lip, float room, float near = 99)
        {
            var under = Under(pieces, p);
            if (room > 0 && _within && under.Count > 0)
            {
                // On a phone what lies under a card stays inside its place as well.
                float turns = Zones[p.Zone].Turns, full = p.Turned && turns > 0 ? Math.Min(size, turns) : size, k = full / (full + under.Count * lip);
                size = full * k; lip *= k;
                if (p.Turned) x -= under.Count * lip * p.Side / 2; else y -= under.Count * lip * p.Side / 2;
            }
            for (var j = 0; j < under.Count; j++)
            {
                var off = (under.Count - j) * lip * p.Side;
                at[under[j].Key] = new(x + (p.Turned ? off : 0), y + (p.Turned ? 0 : off), .004f + j * .012f, size, p.Turned, room, y, true);
            }
            at[p.Key] = new(x, y, .004f + under.Count * .012f, size, p.Turned, room, y) { Near = near };
        }
        foreach (var side in new[] { 1, -1 })
            foreach (var z in Zones.Values)
            {
                if (z.Flow) { foreach (var (_, p, x, y, size, lip, near) in Flow(z, side, InRow(pieces, z.Id, side), pieces, open)) if (p is not null) Lay(p, x, y, size, lip, 0, near); continue; }
                var here = pieces.Where(p => p.Side == side && p.Zone == z.Id && !Lies(pieces, p)).ToList();
                if (here.Count == 0) continue;
                float s = z.Shared ? 1 : side, h = Size * z.Size, y0 = -z.Row * Dy * s;
                if (z.Pile) 
                {
                    // A second pile here lies on the first.
                    var high = .004f;
                    for (var i = 0; i < here.Count; i++) { at[here[i].Key] = new(Middle(z, 0) * Dx * s, y0 + i * Fan * side, high, h, here[i].Turned, h, y0); high += Math.Max(1, here[i].Count) * Thin * h + .004f; }
                    continue;
                }
                foreach (var p in here) Lay(p, Middle(z, Math.Clamp(p.Slot, 0, z.Slots - 1)) * Dx * s, y0, h, Lip, h, z.Slots > 1 ? z.Pitch * Dx : 99);
            }
        return at;
    }

    /// <summary>The viewer's own half, for a card that may go anywhere on it.</summary>
    public Slot OwnSide
    {
        get
        {
            var mine = Slots.Where(s => s.Side == 1 && !s.Pile && s.Y < -.3f).ToList();
            if (mine.Count == 0) return new("table", 0, 1, 0, -2.4f, 9.4f, 4.4f);
            float l = mine.Min(s => s.X - s.W / 2), r = mine.Max(s => s.X + s.W / 2), b = mine.Min(s => s.Y - s.H / 2), t = mine.Max(s => s.Y + s.H / 2);
            return new("table", 0, 1, (l + r) / 2, (b + t) / 2, r - l, t - b);
        }
    }
}
