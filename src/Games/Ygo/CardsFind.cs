using Omnigrave.Screens;

namespace Omnigrave.Games.Ygo;

/// <summary>What the player filters by. Empty text and null filter nothing.</summary>
public sealed class Filters
{
    public string Words = "", Kind = "", Attribute = "", Race = "", Archetype = "", Format = "", Set = "", Rarity = "";
    public int? MinLevel, MaxLevel, MinYear, MaxYear, Limit;
    public bool Scripted;

    /// <summary>How many of those behind the Filters button are set.</summary>
    public int Count => new[] { Attribute != "", Race != "", Archetype.Trim() != "", Format != "", Set.Trim() != "", Rarity != "", MinLevel is not null, MaxLevel is not null, MinYear is not null, MaxYear is not null, Limit is not null, Scripted }.Count(x => x);
    public void Clear() { Attribute = Race = Archetype = Format = Set = Rarity = ""; MinLevel = MaxLevel = MinYear = MaxYear = Limit = null; Scripted = false; }
}

public static class Find
{
    public static readonly (string Id, string Name)[] Sorts = [("match", "Best Match"), ("name", "Name"), ("kind", "Card Type"), ("level", "Level"), ("atk", "ATK"), ("def", "DEF")];

    /// <param name="pool">Only cards of this format; null for all.</param>
    /// <param name="list">The format whose ban list the Ban Status filter reads.</param>
    public static List<Card> Cards(Catalog all, Filters f, string sort, Format? pool, Format? list)
    {
        var printed = Printed(all.Prints, f);
        var archetype = f.Archetype.Trim();
        bool Keep(Card c)
        {
            var kind = f.Kind switch { "monster" => c.Monster, "spell" => c.Frame == Frame.Spell, "trap" => c.Frame == Frame.Trap, "extra" => c.Extra, "skill" => c.Frame == Frame.Skill, "rush" => all.Rush(c), _ => true };
            if (!kind) return false;
            // Skills and Rush Duel cards show when they are asked for, or in a format that has them.
            if ((pool is not null || f.Kind is not ("skill" or "rush")) && !all.InPool(pool, c)) return false;
            if (f.Attribute != "" && c.Attribute != f.Attribute || f.Race != "" && c.Race != f.Race) return false;
            if (archetype != "" && !c.Archetype.Contains(archetype, StringComparison.OrdinalIgnoreCase)) return false;
            if ((f.MinLevel is not null || f.MaxLevel is not null) && (c.Level < 0 || c.Level < (f.MinLevel ?? 0) || c.Level > (f.MaxLevel ?? 99))) return false;
            if (f.Scripted && !c.Scripted) return false;
            if (f.Limit is { } n && list?.Limits is not null && (!all.InPool(list, c) || all.LimitOf(list, c) != n)) return false;
            return printed is null || printed(c);
        }
        var T=System.Diagnostics.Stopwatch.StartNew();
        var found = all.Index.Find(f.Words, Keep);
        Comparison<Card>? by = sort switch
        {
            "name" => (a, b) => 0,
            "kind" => (a, b) => Group(a) != Group(b) ? Group(a) - Group(b) : string.CompareOrdinal(a.Kind, b.Kind),
            "level" => (a, b) => b.Level - a.Level,
            "atk" => (a, b) => b.Atk - a.Atk,
            "def" => (a, b) => b.Def - a.Def,
            _ => null
        };
        if (by is not null) found.Sort((a, b) => by(a, b) is not 0 and var n ? n : a.Rank - b.Rank);
        Godot.GD.Print("TIMING find '", f.Words, "' ", T.Elapsed.TotalMilliseconds, " ", found.Count);
        return found;
    }

    static int Group(Card c) => c.Extra ? 1 : c.Monster ? 0 : (int)c.Frame;

    /// <summary>Set and rarity count when one printing has both. A set is found by a part of its name, or its code.</summary>
    static Func<Card, bool>? Printed(Prints? p, Filters f)
    {
        var set = f.Set.Trim();
        if (p is null || set == "" && f.Rarity == "" && f.MinYear is null && f.MaxYear is null) return null;
        var sets = new HashSet<int>();
        for (var i = 0; i < p.Sets.Length; i++) if (p.Sets[i].Name.Equals(set, StringComparison.OrdinalIgnoreCase)) sets.Add(i);
        if (sets.Count == 0) for (var i = 0; i < p.Sets.Length; i++) if (p.Sets[i].Name.Contains(set, StringComparison.OrdinalIgnoreCase) || p.Sets[i].Code.Equals(set, StringComparison.OrdinalIgnoreCase)) sets.Add(i);
        var rarity = Array.IndexOf(p.Rarities, f.Rarity);
        return c =>
        {
            if (!p.Of.TryGetValue(c.Name, out var had)) return false;
            if ((f.MinYear is not null || f.MaxYear is not null) && (had[0] == 0 || had[0] < (f.MinYear ?? 0) || had[0] > (f.MaxYear ?? 9999))) return false;
            if (set == "" && f.Rarity == "") return true;
            for (var i = 1; i + 1 < had.Length; i += 2) if ((set == "" || sets.Contains(had[i])) && (f.Rarity == "" || had[i + 1] == rarity)) return true;
            return false;
        };
    }
}
