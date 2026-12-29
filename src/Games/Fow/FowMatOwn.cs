using Godot;
using Omnigrave.Tables;

namespace Omnigrave.Games.Fow;

/// <summary>Where cards of the field lie because a player put them there. Places are kept as parts of the field, 0 to 1, so they hold on every screen.</summary>
public sealed partial class FowMat
{
    public enum Landing { Back, Free, Swapped, Joined }

    /// <summary>The places of the own side, and the cards taken off the one they lie on.</summary>
    readonly Dictionary<string, Vector2> Saved = [];
    readonly HashSet<string> Split = [];
    /// <summary>The same for the other side, as its player shares it.</summary>
    readonly Dictionary<string, Vector2> _theirs = [];
    readonly HashSet<string> _theirSplit = [];
    readonly List<Piece>[] _on = [[], []];
    readonly List<Box>[] _boxesOf = [[], []];
    Dictionary<string, (int Side, string? Host)> _seen = [];
    /// <summary>The field of the wide table: half its width, top and bottom. Shared places are measured on it.</summary>
    (float Half, float Top, float Bottom) _wide;

    Vector2 Point(float x, float y) => new(Math.Clamp((x + _half) / (2 * _half), 0, 1), Math.Clamp((y - _bottom) / (_top - _bottom), 0, 1));
    Vector2 Lies(Vector2 p) => new(p.X * 2 * _half - _half, Mathf.Lerp(_bottom, _top, p.Y));

    /// <summary>Takes over what the player did, when the screen gets another shape.</summary>
    public void Take(FowMat? was)
    {
        if (was is null) return;
        foreach (var (k, p) in was.Saved) Saved[k] = p;
        foreach (var (k, p) in was._theirs) _theirs[k] = p;
        Split.UnionWith(was.Split); _theirSplit.UnionWith(was._theirSplit);
        _seen = was._seen;
    }
    public void Forget() { Saved.Clear(); Split.Clear(); _theirs.Clear(); _theirSplit.Clear(); _seen = []; }

    /// <summary>A card that left the field, changed sides or lies on another card now has no place of its own any more.</summary>
    public void Tend(List<Piece> pieces)
    {
        Dictionary<string, (int, string?)> now = [];
        foreach (var p in pieces) if (p.Zone == "field") now[p.Key] = (p.Side, p.Host);
        foreach (var k in Saved.Keys.Concat(Split).Concat(_theirs.Keys).Concat(_theirSplit).Distinct().ToList())
            if (!now.TryGetValue(k, out var n) || _seen.TryGetValue(k, out var was) && was != n) { Saved.Remove(k); Split.Remove(k); _theirs.Remove(k); _theirSplit.Remove(k); }
        _seen = now;
    }

    // ---- stacks ----
    /// <summary>All cards of the stack a card belongs to, whether they lie apart or not: the root and what is on it.</summary>
    (string Root, List<Piece> Kids) Stack(int side, string key)
    {
        Dictionary<string, Piece> all = [];
        foreach (var p in _on[side]) all.TryAdd(p.Key, p);
        if (!all.TryGetValue(key, out var card)) return (key, []);
        var root = Root(all, card);
        return (root, [.. all.Values.Where(p => p.Key != root && Root(all, p) == root)]);
    }
    /// <summary>Whether a part of a card's stack lies apart. Null: it is in no stack of the own side.</summary>
    public bool? Apart(string key) => Stack(0, key).Kids is { Count: > 0 } kids ? kids.Any(k => Split.Contains(k.Key)) : null;

    /// <summary>The cards that move with this one, the lowest first. Null for one that isn't on the own field.</summary>
    public IReadOnlyList<string>? Family(string key) => _boxesOf[0].Find(b => b.Card.Key == key || b.Under.Any(u => u.Key == key)) is { } b ? [b.Card.Key, .. b.Under.Select(u => u.Key)] : null;

    /// <summary>Lays the parts of a stack together or beside each other.</summary>
    public void Stack(string key, bool join)
    {
        Remember();
        foreach (var k in Stack(0, key).Kids) { if (join) Split.Remove(k.Key); else Split.Add(k.Key); Saved.Remove(k.Key); }
    }

    // ---- moving ----
    void Remember() { foreach (var b in _boxesOf[0]) Saved[b.Card.Key] = Point(b.X, b.Y); }
    /// <summary>Works out the field again and keeps where everything came to lie.</summary>
    public void Settle() { Field(_on[0], 1); Remember(); }

    /// <summary>The player let a card go here: on a free place, on a part of its own stack, or past the middle of another card, whose place it takes. Short of that it goes back.</summary>
    public Landing Let(string key, Vector2 to)
    {
        if (_boxesOf[0].Find(b => b.Card.Key == key) is not { } box) return Landing.Back;
        Remember();
        var (fromX, fromY) = (box.X, box.Y);
        float x = Math.Clamp(to.X, box.W - _half, Math.Max(box.W - _half, _half - box.W)), y = Math.Clamp(to.Y, _bottom + box.Down, Math.Max(_bottom + box.Down, _top - box.Up));
        if (Math.Abs(x - fromX) + Math.Abs(y - fromY) < 1e-4f) return Landing.Back;
        var near = _boxesOf[0].Where(b => b != box && box.Clash(x, y, b)).OrderBy(b => (b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y)).FirstOrDefault();
        if (near is null) { Saved[key] = Point(x, y); return Landing.Free; }
        var other = near.Card.Key;
        if ((Split.Contains(key) || Split.Contains(other)) && (box.Card.Host == other || near.Card.Host == key) && Math.Sqrt((near.X - x) * (near.X - x) + (near.Y - y) * (near.Y - y)) < .55)
        {
            if (box.Card.Host is null) Saved[key] = Point(near.X, near.Y);
            Stack(key, true);
            return Landing.Joined;
        }
        float dx = near.X - fromX, dy = near.Y - fromY;
        var past = Math.Abs(dx) / (near.W + box.W) >= Math.Abs(dy) / (near.Down + box.Up) ? (to.X - near.X) * Math.Sign(dx) : (to.Y - near.Y) * Math.Sign(dy);
        if (past <= 1e-5f) return Landing.Back;
        (Saved[key], Saved[other]) = (Point(near.X, near.Y), Point(fromX, fromY));
        return Landing.Swapped;
    }

    /// <summary>Puts the own cards in even rows again, in the order they lie, by type, or the upright ones first.</summary>
    public void Tidy(string by, Func<string, string> type)
    {
        var now = _boxesOf[0].ToList();
        List<Box> order = by == "ready" ? [.. now.OrderBy(b => b.Card.Turned)] : by == "type" ? [.. now.OrderBy(b => type(b.Card.Key), StringComparer.Ordinal)] : [.. now.OrderBy(b => b.X)];
        Saved.Clear();
        var places = Field(_on[0], 1).Select(b => Point(b.X, b.Y)).ToList();
        for (var i = 0; i < order.Count && i < places.Count; i++) Saved[order[i].Card.Key] = places[i];
    }

    public Dictionary<string, Vector2> Capture() => _boxesOf[0].ToDictionary(b => b.Card.Key, b => Point(b.X, b.Y));
    public void Recall(Dictionary<string, Vector2> places) => Restore(0, places.Select(p => (p.Key, p.Value)), Saved, Split);

    // A place for a card that belongs to a stack tells that it lies apart.
    void Restore(int side, IEnumerable<(string Key, Vector2 At)> places, Dictionary<string, Vector2> saved, HashSet<string> split)
    {
        saved.Clear(); split.Clear();
        foreach (var (key, at) in places)
        {
            if (_on[side].Find(p => p.Key == key) is not { } p || !float.IsFinite(at.X) || !float.IsFinite(at.Y) || at.X is < 0 or > 1 || at.Y is < 0 or > 1) continue;
            saved[key] = at;
            if (p.Host is not null && Stack(side, key) is var s && s.Root != key) split.Add(key);
        }
    }

    // ---- sharing: in the measure both apps use ----
    const float Wide = 9.6f, Low = -2.83f, High = 2.54f;
    public List<(string Key, Vector2 At)> Shared() => [.. _on[0].Where(p => Saved.ContainsKey(p.Key)).Take(64).Select(p =>
    {
        var s = Saved[p.Key];
        return (p.Key, new Vector2(Math.Clamp((s.X * 2 * _wide.Half - _wide.Half + Wide / 2) / Wide, 0, 1), Math.Clamp((Mathf.Lerp(_wide.Bottom, _wide.Top, s.Y) - Low) / High, 0, 1)));
    })];
    public void Theirs(List<(string Key, Vector2 At)> places) => Restore(1, places.Select(p => (p.Key, new Vector2(Math.Clamp((p.At.X * Wide - Wide / 2 + _wide.Half) / (2 * _wide.Half), 0, 1), Math.Clamp((p.At.Y * High + Low - _wide.Bottom) / (_wide.Top - _wide.Bottom), 0, 1)))), _theirs, _theirSplit);
}
