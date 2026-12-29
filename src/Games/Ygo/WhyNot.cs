using System.Text.RegularExpressions;
using Omnigrave.Duel;

namespace Omnigrave.Games.Ygo;

/// <summary>Why a card in the hand can't be played now, as far as its text and the table tell. Otherwise the card's own condition is quoted.</summary>
public static class WhyNot
{
    static readonly RegexOptions Any = RegexOptions.IgnoreCase;
    static bool Has(string text, string pattern) => Regex.IsMatch(text, pattern, Any);

    // What of the table the reasons look at.
    sealed class Scene
    {
        public required Catalog Cards;
        public List<(Card Card, bool Open)> Mine = [], Theirs = [];
        public List<Card> Hand = [], Grave = [];
        public List<Card>? Deck;
        public int Life, Monsters, Spells;
        public bool Turn, Main, Normal, Used;

        public bool Named(Card c, string want, bool family)
        {
            bool Is(string n) => family ? n.Contains(want, StringComparison.OrdinalIgnoreCase) : n.Equals(want, StringComparison.OrdinalIgnoreCase);
            return Is(c.Name) || Regex.Matches(Cards.TextOf(c), "always treated as (?:an? )?\"([^\"]+)\"", Any).Any(m => Is(m.Groups[1].Value));
        }
    }

    public static string Say(Card card, string text, Board b, int me, string key, J view, Prompt p, IEnumerable<J> log)
    {
        var cards = Catalog.Now!;
        BoardSide mine = b.Sides[me], theirs = b.Sides[1 - me];
        List<Card> Known(IEnumerable<BoardCard> from) => [.. from.Select(c => cards.Get(c.Id)).OfType<Card>()];
        List<(Card, bool)> Field(BoardSide s) => [.. s.Monsters.Concat(s.Spells).OfType<BoardCard>().Where(c => cards.Get(c.Id) is not null).Select(c => (cards.Get(c.Id)!, c.Up))];
        var used = false;
        foreach (var e in log)
            if (e["kind"].Str == "turn") used = false;
            else if (e["kind"].Str == "chain" && e["payload"]["seat"].Int == me && e["payload"]["id"].Str == card.Id) used = true;
        var s = new Scene
        {
            Cards = cards, Mine = Field(mine), Theirs = Field(theirs), Hand = Known(mine.Hand.Where(c => c.Key != key)), Grave = Known(mine.Grave), Deck = b.DeckLeft?.Select(cards.Get).OfType<Card>().ToList(),
            Life = mine.Life, Monsters = mine.Monsters.Skip(b.First).Take(b.Columns).Count(c => c is null), Spells = mine.Spells.Skip(b.First).Take(b.Columns).Count(c => c is null),
            Turn = view["turnSeat"].Int == me, Main = view["phase"].Str.StartsWith("main"), Normal = p.Options.Any(o => o.Kind is "summon" or "mset"), Used = used
        };
        var why = card.Monster ? Monster(card, text, s) : card.Frame == Frame.Trap ? "Set it first" : Spell(card, text, s);
        return why ?? Quoted(text);
    }

    static string? Monster(Card c, string text, Scene s)
    {
        if (c.Extra) return "Summoned from the Extra Deck";
        if (c.Frame == Frame.Ritual) return "Needs its Ritual Spell";
        if (Has(text, "cannot be normal summoned")) return "Can't be Normal Summoned";
        if (!s.Turn || !s.Main) return "Only in your Main Phase";
        int need = c.Level >= 7 ? 2 : c.Level >= 5 ? 1 : 0, have = s.Mine.Count(m => m.Card.Monster);
        if (need > have) return $"Needs {need} Tribute{(need > 1 ? "s" : "")}, you control {have}";
        if (!s.Normal) return "Normal Summon already used";
        return need == 0 && s.Monsters <= 0 ? "Monster Zones are full" : null;
    }

    static string? Spell(Card c, string text, Scene s)
    {
        bool quick = Has(c.Kind, "quick-play") || c.Race == "Quick-Play", field = c.Race == "Field";
        if (!s.Turn) return quick ? "Set it to use it in your opponent's turn" : "Only in your Main Phase";
        if (s.Used && Has(text, "you can only activate 1 \"[^\"]+\" per turn")) return "Already activated this turn";
        if (!quick && !s.Main) return "Only in your Main Phase";
        if (!field && s.Spells <= 0) return "Spell & Trap Zones are full";
        foreach (Match m in Regex.Matches(text, "if \"([^\"]+)\" is on the field", Any))
            if (!s.Mine.Concat(s.Theirs).Any(x => x.Open && s.Named(x.Card, m.Groups[1].Value, false))) return $"Needs \"{m.Groups[1].Value}\" on the field";
        foreach (Match m in Regex.Matches(text, "(?:if|while|only if) you control (?:an? )?(?:face-up )?\"([^\"]+)\"( monster| card| spell| trap)?", Any))
            if (!s.Mine.Any(x => x.Open && s.Named(x.Card, m.Groups[1].Value, m.Groups[2].Success))) return $"Needs you to control \"{m.Groups[1].Value}\"";
        if (Has(text, "if you control no monsters") && s.Mine.Any(x => x.Card.Monster)) return "Only while you control no monsters";
        if (Regex.Match(text, @"pay (\d+) (?:life points|lp)", Any) is { Success: true } pay && int.Parse(pay.Groups[1].Value) >= s.Life) return $"Costs {pay.Groups[1].Value} LP, you have {s.Life}";
        if (Regex.Match(text, @"discard (\d+|a|one|two) cards?", Any) is { Success: true } drop)
        {
            var n = Number(drop.Groups[1].Value);
            if (s.Hand.Count < n) return $"Needs {n} other card{(n > 1 ? "s" : "")} in your hand";
        }
        return Grave(text, s) ?? Search(c, text, s) ?? Facing(text, s);
    }

    static int Number(string word) => word.ToLowerInvariant() switch { "a" or "an" or "one" => 1, "two" => 2, var w => int.TryParse(w, out var n) ? n : 1 };

    // "Target 3 ... in your GY"
    static string? Grave(string text, Scene s)
    {
        if (Regex.Match(text, @"target (\d+|a|an|one) ([^;:.]*?)\s*in your (?:gy|graveyard)", Any) is not { Success: true } m) return null;
        var need = Number(m.Groups[1].Value);
        var what = m.Groups[2].Value;
        List<string> names = [.. Regex.Matches(what, "\"([^\"]+)\"").Select(q => q.Groups[1].Value)];
        if (names.Count > 0)
        {
            var family = Has(what, "(monsters?|cards?)$");
            return s.Grave.Count(c => names.Any(n => s.Named(c, n, family))) >= need ? null : $"Needs {need} {string.Join(" or ", names.Select(n => $"\"{n}\""))} in your GY";
        }
        var level = Regex.Match(what, @"levels? (\d+)(?: or (\d+))?(?: or (lower|less))?", Any);
        var race = s.Cards.Races.FirstOrDefault(r => Has(what, $@"\b{Regex.Escape(r)}\b"));
        bool Fits(Card c)
        {
            if (Has(what, "monster") && !c.Monster || Has(what, @"\bspell\b") && c.Frame != Frame.Spell || Has(what, @"\btrap\b") && c.Frame != Frame.Trap) return false;
            if (level.Success)
            {
                int one = int.Parse(level.Groups[1].Value), two = level.Groups[2].Success ? int.Parse(level.Groups[2].Value) : one;
                if (c.Level < 0 || (level.Groups[3].Success ? c.Level > one : c.Level != one && c.Level != two)) return false;
            }
            return race is null || c.Race.Contains(race, StringComparison.OrdinalIgnoreCase);
        }
        return s.Grave.Any(Fits) ? null : $"Needs a {(what.Trim() == "" ? "card" : what.Trim())} in your GY";
    }

    // "Special Summon 1 "X" from your hand or Deck": the named card has to be there.
    static string? Search(Card card, string text, Scene s)
    {
        foreach (var sentence in Regex.Split(text, @"(?<=[.;])\s+"))
        {
            var m = Regex.Match(sentence, @"\b(?:special summon|add)\b(.*?)from your ((?:hand|deck|gy|graveyard)(?:(?:,|,? or|,? and) (?:hand|deck|gy|graveyard))*)", Any);
            if (!m.Success) continue;
            var between = m.Groups[1].Value;
            var wanted = Regex.Matches(between, "\"([^\"]+)\"(\\s*(?:monsters?|cards?|spells?|traps?))?", Any).Where(q => !Has(between[..q.Index], @"except\s*$") && !q.Groups[1].Value.Equals(card.Name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (wanted.Count == 0) continue;
            var places = m.Groups[2].Value;
            bool hand = Has(places, "hand"), deck = Has(places, "deck"), grave = Has(places, "gy|graveyard");
            if (deck && s.Deck is null) continue;
            var pool = (hand ? s.Hand : []).Concat(deck ? s.Deck! : []).Concat(grave ? s.Grave : []);
            if (pool.Any(c => wanted.Any(w => s.Named(c, w.Groups[1].Value, w.Groups[2].Success)))) continue;
            return $"No {string.Join(" or ", wanted.Select(w => $"\"{w.Groups[1].Value}\""))} in your {string.Join(" or ", new[] { hand ? "hand" : "", deck ? "Deck" : "", grave ? "GY" : "" }.Where(x => x != ""))}";
        }
        return null;
    }

    static string? Facing(string text, Scene s)
    {
        if (Regex.Match(text, @"(face-up )?(monsters?|spells?/traps?|spell/trap cards?|cards?) (?:your )?opponent controls", Any) is not { Success: true } m) return null;
        var seen = s.Theirs.Where(x => !m.Groups[1].Success || x.Open).ToList();
        var what = m.Groups[2].Value.ToLowerInvariant();
        return what.StartsWith("monster") ? seen.Any(x => x.Card.Monster) ? null : "Your opponent controls no monster"
            : what.StartsWith("spell") ? seen.Any(x => !x.Card.Monster) ? null : "Your opponent controls no Spell or Trap"
            : seen.Count > 0 ? null : "Your opponent controls no card";
    }

    static string Quoted(string text) => Regex.Match(text, @"^\s*(?:\([^)]*\)\s*)?((?:activate only |if |while |when |during )[^:.;]+)[:.;]", Any | RegexOptions.Multiline) is { Success: true } m ? m.Groups[1].Value.Trim() : "Can't be used now";
}
