using Godot;
using Omnigrave.Duel;
using Omnigrave.Tables;

namespace Omnigrave.Games.Ygo;

/// <summary>Where the cards of a board lie on the table.</summary>
static class Ground
{
    /// <summary>The path of a card's picture, in the style the player has chosen.</summary>
    public static string Art(string key, string size = "full") => key == "" ? "" : Screens.DeckArt.CardPath("ygo", key, size);

    /// <summary>The place of a key from the viewer's seat. With three columns the server's zones are the middle ones.</summary>
    public static Spot? Of(string key, int me, int columns)
    {
        if (At.Read(key) is not { } k) return null;
        int side = k.Seat == me ? 1 : -1, first = columns == 3 ? 1 : 0;
        return k.Zone switch
        {
            // The Extra Monster Zones are shared: one seat's left is the other's right.
            'M' when k.Index >= 5 => new("emz", (k.Index - 5) ^ (side == 1 ? 0 : 1), side),
            'M' => new("monster", k.Index - first, side),
            'S' when k.Index == 5 => new("fieldspell", 0, side),
            'S' => new("spell", k.Index == 6 ? 0 : k.Index == 7 ? columns - 1 : k.Index - first, side),
            'K' => new("skill", 0, side),
            _ => null
        };
    }

    public static string KeyOf(Spot s, int me, int columns)
    {
        int seat = s.Side == 1 ? me : 1 - me, i = s.Index + (columns == 3 ? 1 : 0);
        return s.Zone switch { "monster" => $"{seat}M{i}", "emz" => $"{seat}M{5 + (s.Index ^ (s.Side == 1 ? 0 : 1))}", "spell" => $"{seat}S{i}", "fieldspell" => $"{seat}S5", _ => "" };
    }

    public static string PileOf(string key) => At.Read(key) is { } k ? k.Zone switch { 'G' => $"{k.Seat}-grave", 'R' => $"{k.Seat}-banished", 'E' => $"{k.Seat}-extra", 'D' => $"{k.Seat}-deck", _ => "" } : "";

    /// <summary>The table of a format: three columns or five, and the zones only some rules know.</summary>
    public static TableLayout Layout(J skin, string form, Board b)
    {
        var three = b.Columns == 3;
        // What lies beside the rows moves in with them; a phone's table keeps its width.
        float Near(TableLayout.Zone z) => three && z.X != 0 && z.Slots == 1 && form is "" or "wide" && three && z.X != 0 ? z.X - Math.Sign(z.X) * .75f : z.X;
        var skill = b.Sides.Any(s => s.Skill is not null);
        var all = new TableLayout(skin, form, z => z.Id == "emz" && !b.ExtraZones ? null : z with { X = Near(z), Slots = three && z.Slots == 5 ? 3 : z.Slots, Marks = z.Marks.Length == 0 || !b.PendulumZones ? [] : three ? [0, 2] : z.Marks }) { Tall = 86 };
        if (skill)
        {
            var o = skin["touch"][form]["zones"]["skill"];
            all.Zones["skill"] = new("skill", "row", false, o["x"].FOr(three ? -3.03f : -3.78f), o["row"].FOr(1), 1, 1, o["size"].FOr(1), 0, false, 1, false, false, []);
        }
        return all;
    }

    static readonly Dictionary<string, string> Names = new() { ["deck"] = "Deck", ["extra"] = "Extra", ["grave"] = "GY", ["banished"] = "Banished" };

    /// <summary>Every card this seat may see at its place, piles with their top card, backs for the rest.</summary>
    public static List<Piece> Pieces(Board b, Catalog cards, int me, bool watching, HashSet<string> live, Func<string, bool> picked, HashSet<string> hint, Dictionary<string, (string, int)> notes)
    {
        var all = new List<Piece>();
        var glow = live.Select(PileOf).Where(p => p != "").ToHashSet();
        var steps = b.Chain.GroupBy(c => c.Key).ToDictionary(g => g.Key, g => (IReadOnlyList<int>)[.. g.Select(c => c.Link)]);
        Piece Card(BoardCard c, string zone, int side, bool under = false)
        {
            // A material has no position of its own: known, it lies open.
            var open = c.Id != "" && (under || c.Up || zone is "hand" or "grave");
            var card = open ? cards.Get(c.Id) : null;
            var art = card?.Image ?? "";
            var note = notes.GetValueOrDefault(c.Key);
            return new(c.Key, zone, side)
            {
                Name = open ? card?.Name ?? "Token" : "", Image = Art(art), Small = Art(art, "small"),
                Down = !open, Turned = zone != "hand" && c.Sideways, Title = c.HasStats && open && zone != "hand" ? c.Link > 0 ? $"{c.Atk} / LINK-{c.Link}" : $"{c.Atk} / {c.Def}" : "",
                Ready = live.Contains(c.Key), Picked = picked(c.Key), Hint = hint.Contains(c.Key), Steps = steps.GetValueOrDefault(c.Key) ?? [],
                Attacking = b.Attack?.From == c.Key, Defending = b.Attack?.To == c.Key, Marks = [.. c.Counters.Where(n => n > 0).Select(n => n == 1 ? "1 Counter" : $"{n} Counters")], Brief = [.. c.Counters.Where(n => n > 0).Select(n => $"{n}◉")], Note = note.Item1 ?? "", NoteTone = note.Item2
            };
        }
        foreach (var s in b.Sides)
        {
            var side = s.Seat == me ? 1 : -1;
            for (var i = 0; i < s.Hand.Count; i++)
            {
                var c = s.Hand[i];
                all.Add(side == 1 && !watching || c.Id != "" && c.Revealed ? Card(c, "hand", side) with { Slot = i } : new Piece($"back-{s.Seat}-{i}", "hand", side) { Down = true, Slot = i });
            }
            foreach (var c in s.Monsters.Concat(s.Spells).Append(s.Skill))
            {
                if (c is null || Of(c.Key, me, b.Columns) is not { } at) continue;
                all.Add(Card(c, at.Zone, side) with { Slot = at.Index });
                foreach (var u in c.Under) all.Add(Card(u, at.Zone, side, true) with { Slot = at.Index, Host = c.Key, Down = u.Id == "", Turned = c.Sideways, Title = "" });
            }
            void Pile(string name, string zone, int count, BoardCard? top, string key, int? said = null)
            {
                if (count == 0) return;
                var p = top is not null ? Card(top, zone, side) : new Piece(key, zone, side) { Down = true };
                all.Add(p with { Key = key, Count = count, Title = said == 0 ? "" : $"{Names[name]} {said ?? count}", Ready = glow.Contains($"{s.Seat}-{name}"), Picked = false, Turned = false, Attacking = false, Defending = false });
            }
            Pile("deck", "deck", s.Deck, null, $"{s.Seat}-deck");
            List<BoardCard> down = [.. s.Extra.Where(c => !c.Up)], up = [.. s.Extra.Where(c => c.Up)];
            Pile("extra", "extra", down.Count, null, $"{s.Seat}-extra", up.Count > 0 ? 0 : null);
            if (up.Count > 0) Pile("extra", "extra", up.Count, up[^1], $"{s.Seat}-extraup", s.Extra.Count);
            Pile("grave", "grave", s.Grave.Count, s.Grave.LastOrDefault(), $"{s.Seat}-grave");
            Pile("banished", "banished", s.Banished.Count, s.Banished.LastOrDefault() is { Up: true } t ? t : null, $"{s.Seat}-banished");
        }
        return all;
    }

    /// <summary>Names of the places nothing lies on; a pile brings its own.</summary>
    public static IEnumerable<ZoneName> Blanks(Board b, int me)
    {
        foreach (var s in b.Sides)
        {
            var side = s.Seat == me ? 1 : -1;
            if (s.Spells.ElementAtOrDefault(5) is null) yield return new("fieldspell", side, "Field");
            if (s.Grave.Count == 0) yield return new("grave", side, "GY 0");
            if (s.Banished.Count == 0) yield return new("banished", side, "Banished 0");
        }
    }

    /// <summary>The pictures of the Field Spells that lie face up.</summary>
    public static IEnumerable<Playmat> Mats(Board b, Catalog cards, int me)
    {
        foreach (var s in b.Sides)
            if (s.Spells.ElementAtOrDefault(5) is { Id: not "", Up: true } c && cards.Get(c.Id) is { Image: not "" } card)
                yield return new("/content/art/ygo/full/" + Api.Part(card.Image), s.Seat == me ? 1 : -1, cards.Rush(card) ? new(.07f, .14f, .86f, .565f) : new(.12f, .185f, .76f, .52f));
    }

    static readonly System.Text.RegularExpressions.Regex Stays = new("cannot be destroyed by battle", System.Text.RegularExpressions.RegexOptions.IgnoreCase), Pierces = new("this card attacks[^.]*piercing battle damage", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>How the attack being declared would end against each monster it may pick, by the numbers on the table and both cards' own text.</summary>
    public static Dictionary<string, (string, int)> Ends(Board b, IEnumerable<string> targets, int me, Catalog cards)
    {
        var all = new Dictionary<string, (string, int)>();
        if (b.Attacker == "" || b.Find(b.Attacker) is not { HasStats: true } mine) return all;
        string Text(BoardCard c) => cards.Get(c.Id) is { } card ? cards.TextOf(card, b.Format) : "";
        int force = mine.Sideways ? mine.Def : mine.Atk;
        bool mineStays = Stays.IsMatch(Text(mine)), pierces = Pierces.IsMatch(Text(mine));
        foreach (var key in targets)
        {
            if (key.Length == 0 || key[0] - '0' == me || At.Read(key) is not { Zone: 'M' } || b.Find(key) is not { } c) continue;
            if (!c.Up || !c.HasStats) { all[key] = ("?", 0); continue; }
            var lying = c.Sideways;
            int by = force - (lying ? c.Def : c.Atk);
            var theirs = Stays.IsMatch(Text(c));
            if (by > 0) { var hurt = !lying || pierces ? by.ToString("N0") : ""; all[key] = theirs ? (hurt == "" ? "No Damage" : $"{hurt} Damage", hurt == "" ? 0 : 1) : (hurt == "" ? "Win" : $"Win · {hurt}", 1); }
            else if (by < 0) all[key] = (lying || mineStays ? $"You Take {-by:N0}" : $"Lose · {-by:N0}", -1);
            // Two monsters with 0 ATK do nothing to each other.
            else all[key] = lying || force == 0 || mineStays && theirs ? ("No Damage", 0) : mineStays ? ("Win", 1) : theirs ? ("Lose", -1) : ("Both Destroyed", 0);
        }
        return all;
    }
}
