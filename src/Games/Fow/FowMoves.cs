using Omnigrave.Tables;

namespace Omnigrave.Games.Fow;

/// <summary>What the events between two boards say about where cards go: from one place to another, out of a deck or a hand, and which attacks land.</summary>
public static class FowMoves
{
    /// <summary>A card that goes from one key to another. Draw and discard only know the player when the card is hidden.</summary>
    public abstract record Move;
    public sealed record Goes(string From, string To) : Move;
    public sealed record Draw(int Seat, string? Key) : Move;
    public sealed record Discard(int Seat, string Key) : Move;

    /// <summary>A way over the table. Without a key at one end it starts or ends at that side's hand, where no single card can be named.</summary>
    public sealed record Way(int Side, string? From, string? To);
    /// <summary>An attack that lands. Without a target it hits the other player.</summary>
    public sealed record Strike(string From, string? To);

    static readonly HashSet<string> Open = ["field", "graveyard", "removed", "ruler", "chase"];

    public static List<Move> Read(IEnumerable<(string Kind, J Payload)> events)
    {
        List<Move> all = [];
        foreach (var (kind, p) in events)
        {
            var key = p["card"]["key"].Str;
            if (kind == "draw" && p.Has("seat") && p["seat"].Int is 0 or 1) all.Add(new Draw(p["seat"].Int, key == "" ? null : key));
            else if (kind == "discard" && p["from"].Str == "hand" && p["to"].Str == "graveyard" && p.Has("owner") && key != "") all.Add(new Discard(p["owner"].Int, key));
            else if (kind is "play" or "enter" or "move" or "discard" && Was(p) != "" && key != "" && Open.Contains(p["from"].Str)) all.Add(new Goes(Was(p), key));
        }
        return all;
    }

    /// <summary>The attacks that land in these events: battle damage between the two who fight. `now` is the battle before them.</summary>
    public static List<Strike> Strikes(IEnumerable<(string Kind, J Payload)> events, FowBattle? now)
    {
        string? from = now?.Attacker, to = now?.Blocker ?? now?.Attacked;
        var hit = false;
        List<Strike> all = [];
        foreach (var (kind, p) in events)
        {
            if (kind == "attack") { from = p["card"].Str; to = p["target"].Str; hit = false; }
            else if (kind == "block") to = p["card"].Str;
            else if (kind == "damage" && from is not null && !hit)
            {
                string hurt = p.Has("seat") ? "p" + p["seat"].Str : p["card"].Str, source = p["source"].Str;
                if (!(source == from && hurt == to || source == to && hurt == from)) continue;
                hit = true;
                all.Add(new(from, to is null or ['p', ..] ? null : to));
            }
        }
        return all;
    }

    /// <summary>The rulers that become their J-rulers in these events.</summary>
    public static List<string> Awaken(FowCatalog cards, IEnumerable<(string Kind, J Payload)> events) =>
        [.. events.Where(e => e.Kind == "enter" && cards.Get(e.Payload["card"]["id"].Str)?.JRuler == true).Select(e => e.Payload["card"]["key"].Str).Where(k => k != "")];
    /// <summary>The players who lost their last life between two boards.</summary>
    public static List<int> Fallen(FowBoard old, FowBoard now) => [.. now.Sides.Where(s => s.Life <= 0 && old.Of(s.Seat).Life > 0).Select(s => s.Seat)];

    /// <summary>
    /// The ways of all cards between two tables. Told moves come first; what is left over goes by count, and only where there is one
    /// answer: a deck that gave cards to a hand, a field that went to a grave. A hidden card is never told apart by its name or picture.
    /// </summary>
    public static List<Way> Plan(List<Piece> before, List<Piece> after, FowBoard was, FowBoard now, List<Move> told)
    {
        List<Way> ways = [], hands = [];
        Dictionary<string, Piece> old = [], next = [];
        foreach (var p in before) old.TryAdd(p.Key, p);
        foreach (var p in after) next.TryAdd(p.Key, p);
        void Add(string from, string to)
        {
            if (from != to && old.TryGetValue(from, out var a) && next.ContainsKey(to) && !ways.Any(w => w.From == from && w.To == to)) ways.Add(new(a.Side, from, to));
        }
        // A card can go through several places between two boards.
        Dictionary<string, string> via = [];
        foreach (var g in told.OfType<Goes>()) via[g.From] = g.To;
        foreach (var g in told.OfType<Goes>())
        {
            var to = g.To;
            for (var i = 0; i < via.Count && via.TryGetValue(to, out var on); i++) to = on;
            Add(PlaceOf(was, g.From), PlaceOf(now, to));
        }
        foreach (var side in (int[])[1, -1])
        {
            var deck = before.FirstOrDefault(p => p.Side == side && p.Key.EndsWith("-Deck"))?.Key;
            if (deck is null || !next.ContainsKey(deck)) continue;
            var seat = deck[0] - '0';
            var grave = seat + "-Grave";
            List<string> lost = [], got = [];
            foreach (var p in before.Where(p => p.Side == side))
            {
                if (!next.TryGetValue(p.Key, out var n)) { lost.Add(p.Key); continue; }
                for (var i = 0; i < Math.Min(Math.Abs(n.Count - p.Count), before.Count + after.Count); i++) (n.Count > p.Count ? got : lost).Add(p.Key);
            }
            got.AddRange(after.Where(p => p.Side == side && !old.ContainsKey(p.Key)).Select(p => p.Key));
            foreach (var w in ways) { lost.Remove(w.From!); got.Remove(w.To!); }

            string ZoneNow(string k) => next.TryGetValue(k, out var p) ? p.Zone : "";
            string ZoneWas(string k) => old.TryGetValue(k, out var p) ? p.Zone : "";
            var draws = told.OfType<Draw>().Where(d => d.Seat == seat).ToList();
            var drops = told.OfType<Discard>().Where(d => d.Seat == seat && now.Of(seat).Grave.Any(c => c.Key == d.Key)).ToList();
            var slots = got.Where(k => ZoneNow(k) == "hand").ToList();
            var backs = new Queue<string>(slots.Where(k => k.StartsWith("back-")));
            var empty = !before.Any(p => p.Side == side && p.Zone is "hand" or "payment");
            var unseen = 0;
            foreach (var d in draws)
            {
                var slot = d.Key ?? (backs.Count > 0 ? backs.Dequeue() : null);
                lost.Remove(deck);
                if (slot is not null && slots.Contains(slot) && got.Remove(slot)) Add(deck, slot); else unseen++;
            }
            // Drawn and discarded at once: it never lay in the hand.
            var through = empty && drops.Count == 1 && draws.Count == slots.Count + 1 && told.LastIndexOf(draws[^1]) < told.IndexOf(drops[0]);
            foreach (var _ in drops)
            {
                if (!got.Remove(grave)) continue;
                var from = lost.Where(k => ZoneWas(k) == "hand").ToList();
                if (through && unseen > 0) { hands.Add(new(side, deck, grave)); unseen--; }
                else if (from.Count == 1 && drops.Count == 1 && draws.Count == 0 && lost.Count == 1) { lost.Remove(from[0]); Add(from[0], grave); }
                else hands.Add(new(side, null, grave));
            }
            for (var i = 0; i < unseen; i++) hands.Add(new(side, deck, null));
            if (drops.Count > 0 && lost.Any(k => ZoneWas(k) == "hand") || lost.Count == 0 || got.Count == 0) continue;

            if (lost.All(k => k == deck) && got.All(k => ZoneNow(k) == "hand"))
            {
                if (lost.Count >= got.Count) foreach (var k in got) Add(deck, k);
                continue;
            }
            if (lost.Count != got.Count) continue;
            if (got.All(k => k == grave) && lost.Distinct().Count() == lost.Count && lost.All(k => ZoneWas(k) is "field" or "stone")) foreach (var k in lost) Add(k, grave);
            else if (lost.All(k => k == lost[0]) && got.Distinct().Count() == got.Count && got.Select(ZoneNow).Distinct().Count() == 1) foreach (var k in got) Add(lost[0], k);
        }
        return [.. ways, .. hands];
    }

    /// <summary>The key a card had before it went: a card gets a new one with each place.</summary>
    public static string Was(J p) => p["fromKey"].Str is { Length: > 0 } key ? key : p["was"]["key"].Str;
    /// <summary>Where a card shows on the table: itself, or the pile it lies in.</summary>
    public static string PlaceOf(FowBoard b, string key)
    {
        foreach (var s in b.Sides)
        {
            if (s.Grave.Any(c => c.Key == key)) return s.Seat + "-Grave";
            if (s.Removed.Any(c => c.Key == key)) return s.Seat + "-Removed";
        }
        return key;
    }
}
