namespace Omnigrave.Games.KeyForge;

/// <summary>A card as the table draws it.</summary>
sealed record Piece
{
    public required string Key, Zone;
    /// <summary>1 on the viewer's side, -1 on the other.</summary>
    public required int Side;
    public string Name = "", Image = "", Title = "", Attached = "";
    /// <summary>Whose deck's back it has.</summary>
    public int Owner;
    public bool Rested, Ready, Picked, Hint, Attacking, Defending;
    /// <summary>Of a pile: one of its cards can be chosen now. Null: as `Ready` says.</summary>
    public bool? Selectable;
    public int Damage, Count = 1, Slot = -1;
    /// <summary>What is written at the card, in words and in signs for a crowded row.</summary>
    public string[] Labels = [], Marks = [];
}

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
    public static OnTable Of(Board b, int me, Catalog cards, IReadOnlySet<string> live, IReadOnlySet<string> picked, IReadOnlySet<string> hint, bool watching)
    {
        var t = new OnTable();
        foreach (var s in b.Sides)
        {
            var side = s.Seat == me ? 1 : -1;
            Piece Make(TableCard c, string zone)
            {
                var known = cards.Find(c.Id);
                return new()
                {
                    Key = c.Key, Zone = zone, Side = side, Name = c.Id == "" ? "" : cards.NameOf(c), Image = known?.Image ?? "", Owner = c.Owner ?? s.Seat, Damage = c.Damage,
                    Ready = live.Contains(c.Key), Picked = picked.Contains(c.Key), Hint = hint.Contains(c.Key), Attacking = b.Attack?.From == c.Key, Defending = b.Attack is { To: not "" } a && a.To == c.Key,
                };
            }
            void Put(TableCard c, Piece p) { t.Pieces.Add(p); t.Cards[p.Key] = c; }

            // Revealed cards lie open in the other hand, the rest as backs.
            foreach (var c in s.Hand) Put(c, Make(c, "hand"));
            if (side < 0 || watching) for (var i = s.Hand.Count; i < s.HandCount; i++) t.Pieces.Add(new() { Key = $"back-{s.Seat}-{i - s.Hand.Count}", Zone = "hand", Side = side, Owner = s.Seat });

            void Row(List<TableCard> row, string zone, bool numbers)
            {
                for (var i = 0; i < row.Count; i++)
                {
                    var c = row[i];
                    Put(c, Make(c, zone) with { Slot = i, Rested = c.Exhausted, Title = numbers ? c.Stats : "", Labels = [.. c.States(), .. c.Collected.Select(x => $"{x.Count} {Names.Capital(x.Name)}")], Marks = [.. c.Marks()] });
                    var whole = cards.Find(c.Id)?.Gigantic == true;
                    foreach (var on in c.Under.Where(u => !(whole && c.Half(u))).Concat(c.Upgrades)) Put(on, Make(on, zone) with { Slot = i, Rested = c.Exhausted, Attached = c.Key });
                }
            }
            Row(s.Creatures, "battleline", true);
            Row(s.Artifacts, "artifacts", false);
            var at = 0;
            foreach (var (up, down) in s.ProphecyCards())
            {
                foreach (var on in up.Under) Put(on, Make(on, "prophecies") with { Slot = at, Attached = up.Key });
                // Either side of the card may be the one that can be made active.
                Put(new TableCard { Key = up.Key, Id = up.Id, Name = up.Name, Type = up.Type, Owner = up.Owner, Active = up.Active, Under = up.Under, Back = down?.Id ?? "" }, Make(up, "prophecies") with { Slot = at++, Ready = live.Contains(up.Key) || down is not null && live.Contains(down.Key) });
            }
            if (s.Power is { } power) Put(power, Make(power, "power") with { Slot = 0 });
            // The Archon card lies beside the archives all through the duel: the deck's own back.
            t.Pieces.Add(new() { Key = $"{s.Seat}-archon", Zone = "archon", Side = side, Owner = s.Seat });
            if (s.Playing.Count > 0) Put(s.Playing[^1], Make(s.Playing[^1], "play") with { Slot = 0 });

            foreach (var (pile, _) in Board.Piles)
            {
                if (s.Count(pile) is not (> 0 and var count)) continue;
                var key = $"{s.Seat}-{pile}";
                var seen = b.Pile(watching ? -1 : me, s.Seat, pile);
                var top = pile == "deck" ? s.DeckTop : pile is "discard" or "purged" ? seen.FirstOrDefault() : null;
                if (top is not null) t.Cards[key] = top;
                if (seen.Count > 0) t.Piles[key] = (s.Seat, pile);
                t.Pieces.Add((top is null ? new() { Key = key, Zone = pile, Side = side, Owner = s.Seat } : Make(top, pile)) with
                {
                    Key = key, Count = count, Ready = seen.Count > 0, Selectable = seen.Any(c => live.Contains(c.Key)), Picked = false, Hint = seen.Any(c => hint.Contains(c.Key)), Damage = 0,
                });
            }
        }
        return t;
    }
}
