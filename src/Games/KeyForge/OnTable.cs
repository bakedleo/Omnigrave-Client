using Omnigrave.Screens;
using Omnigrave.Tables;

namespace Omnigrave.Games.KeyForge;

/// <summary>What the table shows for one seat: every card in its place, piles with their top card, backs for the other hand.</summary>
sealed class OnTable
{
    public List<Piece> Pieces { get; } = [];
    /// <summary>The cards to look at and to press, by the piece's key.</summary>
    public Dictionary<string, TableCard> Cards { get; } = [];
    /// <summary>The piles that open.</summary>
    public Dictionary<string, (int Seat, string Pile)> Piles { get; } = [];

    /// <param name="live">Cards that a question offers.</param>
    /// <param name="hint">Cards to point at: the one that asks, those an effect is about.</param>
    public static OnTable Of(Board b, int me, Catalog cards, IReadOnlySet<string> live, IReadOnlySet<string> picked, IReadOnlySet<string> hint, bool watching, Func<int, string>? back = null)
    {
        var t = new OnTable();
        string Back(int seat) => back?.Invoke(seat) ?? "";
        foreach (var s in b.Sides)
        {
            var side = s.Seat == me ? 1 : -1;
            Piece Make(TableCard c, string zone)
            {
                var known = cards.Find(c.Id);
                var art = known?.Image ?? "";
                return new(c.Key, zone, side)
                {
                    Name = c.Id == "" ? "" : cards.NameOf(c), Image = art == "" ? "" : DeckArt.CardPath(Catalog.Game, art, "full"), Small = art == "" ? "" : DeckArt.CardPath(Catalog.Game, art, "small"), Back = Back(c.Owner ?? s.Seat), Down = c.Id == "",
                    Ready = live.Contains(c.Key), Picked = picked.Contains(c.Key), Hint = hint.Contains(c.Key), Attacking = b.Attack?.From == c.Key, Defending = b.Attack is { To: not "" } a && a.To == c.Key,
                };
            }
            void Put(TableCard c, Piece p) { t.Pieces.Add(p); t.Cards[p.Key] = c; }

            // Revealed cards lie open in the other hand, the rest as backs.
            foreach (var c in s.Hand) Put(c, Make(c, "hand"));
            if (side < 0 || watching) for (var i = s.Hand.Count; i < s.HandCount; i++) t.Pieces.Add(new($"back-{s.Seat}-{i - s.Hand.Count}", "hand", side) { Back = Back(s.Seat), Down = true });

            void Row(List<TableCard> row, string zone, bool numbers)
            {
                for (var i = 0; i < row.Count; i++)
                {
                    var c = row[i];
                    Put(c, Make(c, zone) with { Slot = i, Turned = c.Exhausted, Guard = numbers && c.Stats != "" ? Math.Max(0, c.Armor ?? 0) : 0, Title = !numbers ? "" : c.Damage > 0 && c.Stats.Split(" / ") is [var full, _] ? full + " / " : c.Stats, Hurt = numbers && c.Damage > 0 && c.Stats.Split(" / ") is [_, var rest] ? rest : "", Marks = [.. c.States(), .. c.Collected.Select(x => $"{x.Count} {Names.Capital(x.Name)}")] });
                    var whole = cards.Find(c.Id)?.Gigantic == true;
                    foreach (var on in c.Under.Where(u => !(whole && c.Half(u))).Concat(c.Upgrades)) Put(on, Make(on, zone) with { Slot = i, Turned = c.Exhausted, Host = c.Key });
                }
            }
            Row(s.Creatures, "battleline", true);
            Row(s.Artifacts, "artifacts", false);
            var at = 0;
            foreach (var (up, down) in s.ProphecyCards())
            {
                foreach (var on in up.Under) Put(on, Make(on, "prophecies") with { Slot = at, Host = up.Key });
                // Either side of the card may be the one that can be made active.
                Put(new TableCard { Key = up.Key, Id = up.Id, Name = up.Name, Type = up.Type, Owner = up.Owner, Active = up.Active, Under = up.Under, Back = down?.Id ?? "" }, Make(up, "prophecies") with { Slot = at++, Ready = live.Contains(up.Key) || down is not null && live.Contains(down.Key) });
            }
            if (s.Power is { } power) Put(power, Make(power, "power") with { Slot = 0 });
            // The Archon card lies beside the archives all through the duel: the deck's own back.
            t.Pieces.Add(new($"{s.Seat}-archon", "archon", side) { Back = Back(s.Seat), Down = true });
            if (s.Playing.Count > 0) Put(s.Playing[^1], Make(s.Playing[^1], "play") with { Slot = 0 });

            foreach (var (pile, _) in Board.Piles)
            {
                if (s.Count(pile) is not (> 0 and var count)) continue;
                var key = $"{s.Seat}-{pile}";
                var seen = b.Pile(watching ? -1 : me, s.Seat, pile);
                var top = pile == "deck" ? s.DeckTop : pile is "discard" or "purged" ? seen.FirstOrDefault() : null;
                if (top is not null) t.Cards[key] = top;
                if (seen.Count > 0) t.Piles[key] = (s.Seat, pile);
                t.Pieces.Add((top is null ? new(key, pile, side) { Back = Back(s.Seat), Down = true } : Make(top, pile)) with
                {
                    Key = key, Count = count, Ready = seen.Any(c => live.Contains(c.Key)), Picked = false, Hint = seen.Any(c => hint.Contains(c.Key)),
                });
            }
        }
        return t;
    }
}
