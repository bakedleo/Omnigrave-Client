namespace Omnigrave.Games.Fow;

/// <summary>What lies on the table, in the words of the game's skin. Side 1 is the viewer's.</summary>
public sealed record FowPiece(string Key, string Zone, int Side)
{
    public FowSeen? Card;
    /// <summary>The picture's key, or empty for a card back.</summary>
    public string Image = "";
    /// <summary>Written at the card, such as 800 / 600 or GRAVE 3.</summary>
    public string Title = "";
    public int Count = 1, Damage;
    public bool Rested, Ready, Picked, Hint, Attacking, Direct, Defending;
    /// <summary>The card it lies on, or the first of cards that lie as one stack.</summary>
    public string? On;
    /// <summary>Stones of one name lie as one stack.</summary>
    public string? Stack;
    /// <summary>Its places in the chase, from 1, and what those entries point at.</summary>
    public List<int> Steps = [];
    public List<string> Links = [];
    public string Label = "";
    public List<string> Marks = [];
}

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
    /// <summary>The board as pieces for the table, with the piles that open.</summary>
    public static (List<FowPiece> Items, Dictionary<string, (int Seat, string Pile)> Piles) Of(FowCatalog cards, FowBoard b, FowLook v)
    {
        var pay = v.Watching ? null : v.Pay;
        HashSet<string> spent = [.. pay?.Spent ?? []], shown = [];
        Dictionary<string, (int, string)> piles = [];
        Dictionary<string, (List<int> Steps, List<string> Links, string Label)> chase = [];
        for (var i = 0; i < b.Chase.Count; i++)
        {
            var e = b.Chase[i];
            if (e.Card.Key == "") continue;
            var had = chase.GetValueOrDefault(e.Card.Key, ([], [], ""));
            had.Steps.Add(i + 1);
            had.Links.AddRange(e.Targets);
            chase[e.Card.Key] = (had.Steps, had.Links, e.Kind.ToUpperInvariant());
        }
        FowPiece Piece(FowSeen? c, int seat, string zone, string title = "", string? key = null, int count = 1)
        {
            key ??= c!.Key;
            var p = new FowPiece(key, zone, seat == v.Me ? 1 : -1) { Card = c, Title = title, Count = count, Picked = spent.Contains(key), Rested = spent.Contains(key) };
            if (c is null) return p;
            shown.Add(key);
            var on = zone is "field" or "stone" or "RULER" || title is "RULER" or "SUB-RULER";
            return p with
            {
                Image = cards.Get(c.Id)?.Image ?? "", Damage = c.Damage, Rested = p.Rested || c.Rested, On = c.Added, Hint = v.Hint.Contains(c.Key), Ready = v.Live.Contains(c.Key) && !p.Picked, Picked = p.Picked || v.Picked.Contains(c.Key),
                Attacking = b.Battle?.Attacker == c.Key, Direct = b.Battle is { Blocker: null, Attacked: ['p', ..] }, Defending = (b.Battle?.Blocker ?? b.Battle?.Attacked) == c.Key,
                Steps = chase.TryGetValue(c.Key, out var e) ? e.Steps : [], Links = e.Links ?? [], Label = e.Label ?? "", Marks = on ? [.. c.Marks.Select(FowSeen.Short)] : [], Stack = zone == "stone" ? c.Name : null
            };
        }

        List<FowPiece> items = [];
        var under = Stacks(cards, b.Field);
        foreach (var c in b.Field)
        {
            var card = cards.Get(c.Id);
            var stone = card?.Stone == true;
            items.Add(Piece(c, c.Controller, stone ? "stone" : "field", !stone && (card?.Def is not null || c.Atk != 0 || c.Def != 0) ? $"{c.Atk} / {Math.Max(0, c.Def - c.Damage)}" : "") with { On = under.GetValueOrDefault(c.Key) });
        }
        foreach (var s in b.Sides)
        {
            var own = s.Seat == v.Me;
            // Someone watching a duel sees backs. A replay shows the hand of its own seat.
            if (own && v.OpenHand)
            {
                foreach (var c in s.Hand) if (c.Key != pay?.Card.Key) items.Add(Piece(c, s.Seat, "hand"));
                if (pay is not null && !shown.Contains(pay.Card.Key)) items.Add(Piece(pay.Card, s.Seat, "payment", pay.Remaining + " LEFT") with { Ready = true });
            }
            else for (var i = 0; i < Math.Min(60, s.HandCount); i++) items.Add(Piece(null, s.Seat, "hand", "", (own ? "back-home-" : "back-") + i));
            void Pile(string name, string zone, int count, FowSeen? top = null, bool open = false)
            {
                var key = s.Seat + "-" + name;
                var p = Piece(top, s.Seat, zone, name.ToUpperInvariant() + " " + count, key, count);
                if (open) piles[key] = (s.Seat, name);
                items.Add(p with { Ready = open || p.Ready || own && name == "Stone deck" && v.CanCall });
            }
            foreach (var c in s.Rulers) items.Add(Piece(c, s.Seat, "left", cards.Get(c.Id)?.SubRuler == true ? "SUB-RULER" : "RULER"));
            Pile("Stone deck", "left", s.StoneDeck, null, own && b.StonesLeft is not null);
            Pile("Grave", "right", s.Grave.Count, s.Grave.LastOrDefault(), s.Grave.Count > 0);
            Pile("Deck", "right", s.Deck, s.DeckTop, own && b.DeckLeft is not null);
            if (s.Removed.Count > 0) Pile("Removed", "right", s.Removed.Count, s.Removed[^1], true);
            if (s.Runes > 0) Pile("Runes", "right", s.Runes, s.RuneCards.FirstOrDefault(c => s.RunesUp.Contains(c.Key)), s.RuneCards.Count > 0);
            if (s.LifeBreak > 0) Pile("Life break", "left", s.LifeBreak);
            // Cards in standby lie over one another, so the nearest carries one label for them all.
            var set = s.Standby.Where(c => !(own && c.Key == pay?.Card.Key)).ToList();
            foreach (var c in set)
            {
                var title = c != set[0] ? "" : set.Count > 1 ? "STANDBY " + set.Count : "STANDBY";
                if (!s.FaceDown(c.Key, v.Me, v.Watching)) { items.Add(Piece(c, s.Seat, "left", title)); continue; }
                // The table never gets the face of a card that lies face down, not even the viewer's own.
                items.Add(Piece(null, s.Seat, "left", title, c.Key) with { Card = own && !v.Watching ? c : null, Ready = v.Live.Contains(c.Key), Picked = v.Picked.Contains(c.Key), Hint = v.Hint.Contains(c.Key) });
                if (own && !v.Watching) shown.Add(c.Key);
            }
            if (s.StandbyCount > s.Standby.Count) Pile("Standby", "left", s.StandbyCount - s.Standby.Count);
        }
        foreach (var e in b.Chase) if (e.Kind == "spell" && e.Card.Key != "" && !shown.Contains(e.Card.Key)) items.Add(Piece(e.Card, e.Controller, "right", "SPELL"));
        return (items, piles);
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
}
