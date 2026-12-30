using Omnigrave.Screens;
using Omnigrave.Tables;

namespace Omnigrave.Games.Fow;

/// <summary>The viewer's own state, which goes on the pieces but not into the board.</summary>
public sealed record FowLook(int Me, bool Watching = false, bool OpenHand = true)
{
    public HashSet<string> Live = [], Picked = [];
    public List<string> Hint = [];
    public bool CanCall;
    public FowPay? Pay;
}

public static class FowPieces
{
    /// <summary>The board as pieces for the table, which card each one shows, and the piles that open.</summary>
    public static (List<Piece> Items, Dictionary<string, FowSeen> Shown, Dictionary<string, (int Seat, string Pile)> Piles) Of(FowCatalog cards, FowBoard b, FowLook v)
    {
        var pay = v.Watching ? null : v.Pay;
        List<Piece> items = [];
        HashSet<string> spent = [.. pay?.Spent ?? []];
        Dictionary<string, FowSeen> shown = [];
        Dictionary<string, (int, string)> piles = [];
        Dictionary<string, List<int>> chase = [];
        for (var i = 0; i < b.Chase.Count; i++)
        {
            var e = b.Chase[i];
            if (e.Card.Key == "") continue;
            if (!chase.TryGetValue(e.Card.Key, out var steps)) chase[e.Card.Key] = steps = [];
            steps.Add(i + 1);
        }
        Piece Lay(FowSeen? c, int seat, string zone, string title = "", string? key = null, int count = 1)
        {
            key ??= c!.Key;
            var p = new Piece(key, zone, seat == v.Me ? 1 : -1) { Title = title, Count = count, Slot = zone == "hand" ? items.Count : 0, Picked = spent.Contains(key), Turned = spent.Contains(key), Down = c is null };
            if (c is null) return p;
            shown[key] = c;
            var image = cards.Get(c.Id)?.Image ?? "";
            return p with
            {
                Name = c.Name, Image = image == "" ? "" : DeckArt.CardPath("fow", image, "full"), Small = image == "" ? "" : DeckArt.CardPath("fow", image, "small"),
                Turned = p.Turned || c.Rested, Host = c.Added, Hint = v.Hint.Contains(c.Key), Ready = v.Live.Contains(c.Key) && !p.Picked, Picked = p.Picked || v.Picked.Contains(c.Key),
                Attacking = b.Battle?.Attacker == c.Key, Defending = b.Battle is not null && (b.Battle.Blocker ?? b.Battle.Attacked) == c.Key,
                Steps = chase.TryGetValue(c.Key, out var steps) ? steps : [], Links = steps is null ? [] : [.. steps.SelectMany(n => b.Chase[n - 1].Targets)], Marks = zone is "field" or "stone" or "RULER" or "SUB-RULER" ? [.. c.Marks.Select(m => $"{m.Count} {m.Name}")] : [], Brief = [.. c.Marks.Select(FowSeen.Short)]
            };
        }

        var under = Stacks(cards, b.Field);
        foreach (var c in b.Field)
        {
            var card = cards.Get(c.Id);
            var stone = card?.Stone == true;
            items.Add(Lay(c, c.Controller, stone ? "stone" : "field", !stone && (card?.Def is not null || c.Atk != 0 || c.Def != 0) ? $"{c.Atk} / " : "") with { Host = under.GetValueOrDefault(c.Key) });
            if (items[^1].Title != "") items[^1] = c.Damage > 0 ? items[^1] with { Hurt = Math.Max(0, c.Def - c.Damage).ToString() } : items[^1] with { Title = $"{c.Atk} / {c.Def}" };
        }
        foreach (var s in b.Sides)
        {
            var own = s.Seat == v.Me;
            // Someone watching a duel sees backs. A replay shows the hand of its own seat.
            if (own && v.OpenHand)
            {
                foreach (var c in s.Hand) if (c.Key != pay?.Card.Key) items.Add(Lay(c, s.Seat, "hand"));
                if (pay is not null && !shown.ContainsKey(pay.Card.Key)) items.Add(Lay(pay.Card, s.Seat, "payment", pay.Remaining + " Left") with { Ready = true });
            }
            else for (var i = 0; i < Math.Min(60, s.HandCount); i++) items.Add(Lay(null, s.Seat, "hand", "", (own ? "back-home-" : "back-") + i));
            // A pile without cards is still here: cards go to it. The table draws only its outline and its name.
            void Pile(string name, int count, FowSeen? top = null, bool open = false)
            {
                var key = s.Seat + "-" + name;
                var p = Lay(top, s.Seat, name, name switch { "Stone deck" => "Stone Deck", "Life break" => "Life Break", _ => name } + " " + count, key, count);
                if (open) piles[key] = (s.Seat, name);
                items.Add(p with { Ready = p.Ready || own && name == "Stone deck" && v.CanCall, Engraved = name == "Standby" });
            }
            foreach (var c in s.Rulers) items.Add(Lay(c, s.Seat, cards.Get(c.Id)?.SubRuler == true ? "SUB-RULER" : "RULER", cards.Get(c.Id)?.SubRuler == true ? "Sub-Ruler" : "Ruler") with { Engraved = true });
            Pile("Stone deck", s.StoneDeck, null, own && b.StonesLeft is not null);
            Pile("Grave", s.Grave.Count, s.Grave.LastOrDefault(), s.Grave.Count > 0);
            Pile("Deck", s.Deck, s.DeckTop, own && b.DeckLeft is not null);
            Pile("Removed", s.Removed.Count, s.Removed.LastOrDefault(), s.Removed.Count > 0);
            if (s.Runes > 0) Pile("Runes", s.Runes, s.RuneCards.FirstOrDefault(c => s.RunesUp.Contains(c.Key)), s.RuneCards.Count > 0);
            if (s.LifeBreak > 0) Pile("Life break", s.LifeBreak);
            // Cards in standby lie over one another, so the nearest carries one label for them all.
            var set = s.Standby.Where(c => !(own && c.Key == pay?.Card.Key)).ToList();
            foreach (var c in set)
            {
                var title = c != set[0] ? "" : set.Count > 1 ? "Standby " + set.Count : "Standby";
                if (!s.FaceDown(c.Key, v.Me, v.Watching)) { items.Add(Lay(c, s.Seat, "left", title) with { Engraved = true }); continue; }
                // The table never gets the face of a card that lies face down, not even the viewer's own.
                items.Add(Lay(null, s.Seat, "left", title, c.Key) with { Engraved = true, Ready = v.Live.Contains(c.Key), Picked = v.Picked.Contains(c.Key), Hint = v.Hint.Contains(c.Key) });
                if (own && !v.Watching) shown[c.Key] = c;
            }
            if (s.StandbyCount > s.Standby.Count) Pile("Standby", s.StandbyCount - s.Standby.Count);
        }
        foreach (var e in b.Chase) if (e.Kind == "spell" && e.Card.Key != "" && !shown.ContainsKey(e.Card.Key)) items.Add(Lay(e.Card, e.Controller, "right", "Spell") with { Engraved = true });
        return (items, shown, piles);
    }

    /// <summary>Copies of a field addition that rest alike lie as one stack, each still its own card.</summary>
    static Dictionary<string, string> Stacks(FowCatalog cards, List<FowSeen> field)
    {
        HashSet<string> hosts = [.. field.Where(c => c.Added is not null).Select(c => c.Added!)];
        Dictionary<(int, bool, string), string> first = [];
        Dictionary<string, string> under = [];
        foreach (var c in field)
        {
            if (c.Added is not null) { under[c.Key] = c.Added; continue; }
            var card = cards.Get(c.Id);
            if (card is null || hosts.Contains(c.Key) || !card.Type.Split('/').Any(t => t.Replace(" ", "").Equals("Addition:Field", StringComparison.OrdinalIgnoreCase))) continue;
            var group = (c.Controller, c.Rested, card.Script);
            if (first.TryGetValue(group, out var root)) under[c.Key] = root; else first[group] = c.Key;
        }
        return under;
    }

    /// <summary>The same for the table: the ways cards go, the attacks that land, and the names of empty piles.</summary>
    public static Laid Laid(List<Piece> items, IEnumerable<FowMoves.Way> ways, IEnumerable<FowMoves.Strike> strikes, bool fresh = false) => new()
    {
        Pieces = [.. items.Where(p => p.Count > 0)], Names = [.. items.Where(p => p.Count == 0).Select(p => new ZoneName(p.Zone, p.Side, p.Title))],
        Moves = [.. ways.Where(w => w.From is not null && w.To is not null).Select(w => new Move(w.From!, w.To!))], Blows = [.. strikes.Select(s => new Blow(s.From, s.To))], Fresh = fresh
    };
}
