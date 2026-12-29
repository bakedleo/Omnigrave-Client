namespace Omnigrave.Games.Fow;

/// <summary>A card on the board as this seat may see it.</summary>
public sealed record FowSeen(string Key, string Id, string Name, int Owner, int Controller, bool Rested, int Atk, int Def, int Damage, Dictionary<string, int> Counters, bool Astral, string? Added)
{
    public static FowSeen Read(J c) => new(c["key"].Str, c["id"].Str, c["name"].Str, c["owner"].Int, c["controller"].Int, c["rested"].Bool, c["atk"].Int, c["def"].Int, c["damage"].Int,
        c["counters"].Pairs.ToDictionary(p => p.Name, p => p.Value.Int), c["astral"].Bool, c.Has("added") ? c["added"].Str : null);
    /// <summary>A printing alone, such as one the deck still holds.</summary>
    public static FowSeen Of(FowCatalog cards, string id, int seat, string key = "") => new(key, id, cards.Get(id)?.Name ?? id, seat, seat, false, 0, 0, 0, [], false, null);
    public static List<FowSeen> List(J list) => [.. list.Select(Read)];

    /// <summary>What lies on the card, such as ("Magic", 2).</summary>
    public IEnumerable<(string Name, int Count)> Marks => Counters.Where(c => c.Value > 0 && c.Key != "").Select(c => (char.ToUpperInvariant(c.Key[0]) + c.Key[1..], c.Value));
    /// <summary>A counter as short as a crowded table needs it: 2▲.</summary>
    public static string Short((string Name, int Count) c) => c.Count + (c.Name.ToLowerInvariant() switch
    {
        "+100/+100" => "▲", "-100/-100" => "▼", "magic" => "◬", "mana" => "◍", "strength" => "※",
        _ => string.Concat(c.Name.Where(char.IsAsciiLetter).Take(2)).ToUpperInvariant()
    });
}

public sealed record FowArea(string Zone, int Count, List<FowSeen> Cards, List<string> Revealed)
{
    public string Title => Zone switch { "extra" => "Extra Deck", "ex" => "EX Deck", "" => "", _ => char.ToUpperInvariant(Zone[0]) + Zone[1..] };
}

public sealed class FowSide
{
    public int Seat, Life, Deck, StoneDeck, HandCount, StandbyCount, LifeBreak, Runes, Clues;
    public List<FowSeen> Hand = [], Rulers = [], Grave = [], Removed = [], Standby = [], RuneCards = [];
    /// <summary>Null from older packs, which say nothing about which cards in standby lie open.</summary>
    public List<string>? StandbyUp;
    public List<string> RunesUp = [];
    public FowSeen? DeckTop;
    public List<FowArea> Areas = [];
    public string Pool = "", Gems = "", Weather = "";

    public static FowSide Read(J s) => new()
    {
        Seat = s["seat"].Int, Life = s["life"].Int, Deck = s["deck"].Int, StoneDeck = s["stoneDeck"].Int, HandCount = s["handCount"].Int, StandbyCount = s["standbyCount"].Int, LifeBreak = s["lifeBreak"].Int,
        Runes = s["runes"].Int, Clues = s["clues"].Int, Hand = FowSeen.List(s["hand"]), Rulers = FowSeen.List(s["rulers"]), Grave = FowSeen.List(s["graveyard"]), Removed = FowSeen.List(s["removed"]),
        Standby = FowSeen.List(s["standby"]), RuneCards = FowSeen.List(s["runeCards"]), StandbyUp = s.Has("standbyUp") ? s["standbyUp"].Strings : null, RunesUp = s["runesUp"].Strings,
        DeckTop = s.Has("deckTop") ? FowSeen.Read(s["deckTop"]) : null, Areas = [.. s["areas"].Select(a => new FowArea(a["zone"].Str, a["count"].Int, FowSeen.List(a["cards"]), a["revealed"].Strings))],
        Pool = s["pool"].Str, Gems = s["gems"].Str, Weather = s["weather"].Str
    };

    /// <summary>Whether a card in standby lies face down for the one who looks.</summary>
    public bool FaceDown(string key, int me, bool watching) => StandbyUp is { } up ? !up.Contains(key) : Seat == me && !watching;
}

/// <summary>One entry of the chase. The last one resolves first.</summary>
public sealed record FowEntry(string Kind, FowSeen Card, int Controller, List<string> Targets, int TargetPlayer, string Ability, List<int> Shares)
{
    /// <summary>Everything it points at, players as p0 and p1.</summary>
    public List<string> Aims => TargetPlayer < 0 || Targets.Contains("p" + TargetPlayer) ? Targets : [.. Targets, "p" + TargetPlayer];
    /// <summary>The same entry on a later board has the same words here.</summary>
    public string Mark => string.Join('\u0001', [Kind, Controller.ToString(), Card.Key, Ability, .. Targets, TargetPlayer.ToString()]);
    public string What => Kind switch { "activate" => Ability == "" ? "Ability" : Ability, "trigger" => "Automatic", "judgment" => "Judgment", _ => "Play" };
}

public sealed record FowBattle(string? Attacker, string? Blocker, string? Attacked, bool Passing, bool After, bool BeforeBlock, string Raw);

/// <summary>A way to pay the card that is being paid now.</summary>
public sealed record FowPay(int PromptId, FowSeen Card, int Remaining, List<string> Spent, string Cost, string Left, HashSet<int> Stones);

public sealed record FowHint(int Id, string Target, bool Granted, string Will, bool Rest, string Art);

/// <summary>The board the engine sends for one seat.</summary>
public sealed class FowBoard
{
    public List<FowSide> Sides = [];
    public List<FowSeen> Field = [], Shown = [], Choices = [];
    public List<FowEntry> Chase = [];
    public FowBattle? Battle;
    public FowPay? Pay;
    public FowSeen? Asking;
    public List<FowHint> Hints = [];
    public List<string> Attackers = [];
    /// <summary>What the own deck and stone deck still hold, sorted. Null where the format keeps them closed.</summary>
    public List<string>? DeckLeft, StonesLeft;
    /// <summary>How a battle with each card would end, while an attack is chosen.</summary>
    public J Fights;
    public int? ChaseRevision, ActionRevision, NextTurnSeat;
    public string DrawStep = "";
    string _public = "";

    public static FowBoard Read(J b)
    {
        int? Number(string name) => b.Has(name) ? b[name].Int : null;
        string? Text(J j) => j.None ? null : j.Str;
        J t = b["battle"], p = b["payment"];
        var r = new FowBoard
        {
            Sides = [.. b["sides"].Select(FowSide.Read).OrderBy(s => s.Seat)], Field = FowSeen.List(b["field"]), Shown = FowSeen.List(b["shown"]), Choices = FowSeen.List(b["choiceCards"]),
            Chase = [.. b["chase"].Select(e => new FowEntry(e["kind"].Str, FowSeen.Read(e["card"]), e["controller"].Int, e["targets"].Strings, e["targetPlayer"].IntOr(-1), e["ability"].Str, [.. e["allocations"].Select(a => a.Int)]))],
            Battle = t.None ? null : new(Text(t["attacker"]), Text(t["blocker"]), Text(t["attacked"]), t.Has("passId"), t["afterDamage"].Bool, t["beforeBlock"].Bool, t.Raw),
            Asking = b.Has("asking") ? FowSeen.Read(b["asking"]) : null, Attackers = b["attackers"].Strings, Fights = b["fights"],
            Hints = [.. b["abilityHints"].Select(h => new FowHint(h["id"].Int, h["target"].Str, h["granted"].Bool, h["will"].Str, h["rest"].Bool, h["art"].Str))],
            DeckLeft = b.Has("deckLeft") ? b["deckLeft"].Strings : null, StonesLeft = b.Has("stoneDeckLeft") ? b["stoneDeckLeft"].Strings : null,
            ChaseRevision = Number("chaseRevision"), ActionRevision = Number("actionRevision"), NextTurnSeat = Number("nextTurnSeat"), DrawStep = b["drawStep"].Str
        };
        // Only the payer gets the payment, and only with the number of its own question.
        if (p.Has("promptId") && p["promptId"].Int == b["paymentPromptId"].IntOr(-1))
            r.Pay = new(p["promptId"].Int, FowSeen.Read(p["card"]), p["remaining"].Int, p["spent"].Strings, p["cost"].Str, p["left"].Str, [.. p["choices"].Where(c => c["kind"].Str == "stone").Select(c => c["id"].Int)]);
        // Everything a player saw when agreeing to pass through a battle.
        r._public = string.Join('|', [r.ActionRevision?.ToString() ?? "", r.Battle?.Raw ?? "", b["field"].Raw, .. b["sides"].Select(s => $"{s["life"].Raw} {s["pool"].Raw} {s["rulers"].Raw} {s["gems"].Raw} {s["handCount"].Raw}")]);
        return r;
    }

    public string PublicState => _public;
    public FowSide Of(int seat) => Sides[Math.Clamp(seat, 0, Sides.Count - 1)];

    /// <summary>The card with this key wherever it lies open.</summary>
    public FowSeen? Find(string? key) => key is null or "" ? null
        : Field.Concat(Sides.SelectMany(s => s.Rulers.Concat(s.Grave).Concat(s.Removed).Concat(s.Hand).Concat(s.Standby).Concat(s.RuneCards).Concat(s.Areas.SelectMany(a => a.Cards)))).Concat(Shown).Concat(Choices).FirstOrDefault(c => c.Key == key);

    /// <summary>The same card as it is now: a card under the pointer can be older than the board.</summary>
    public FowSeen Now(FowSeen c) => c.Key == "" ? c : Field.Concat(Sides.SelectMany(s => s.Rulers)).FirstOrDefault(o => o.Key == c.Key && o.Id == c.Id) ?? c;

    /// <summary>What this seat may see of a pile, the top card first.</summary>
    public List<FowSeen> Pile(FowCatalog cards, int seat, string pile)
    {
        var s = Of(seat);
        List<FowSeen> Own(List<string>? ids) => [.. (ids ?? []).Select(id => FowSeen.Of(cards, id, seat))];
        if (s.Areas.FirstOrDefault(a => a.Zone == pile) is { } area) return [.. area.Cards.Select(c => c with { Rested = c.Rested || area.Revealed.Contains(c.Key) })];
        return pile switch
        {
            "Grave" => [.. Enumerable.Reverse(s.Grave)],
            "Removed" => [.. Enumerable.Reverse(s.Removed)],
            "Runes" => [.. s.RuneCards.Select(c => c with { Rested = s.RunesUp.Contains(c.Key) })],
            "Deck" => Own(DeckLeft), "Stone deck" => Own(StonesLeft),
            _ => []
        };
    }
    /// <summary>Piles whose order everybody may know. A deck's cards come sorted.</summary>
    public static bool InOrder(string pile) => pile is "Grave" or "Removed";
}
