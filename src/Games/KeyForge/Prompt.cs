using System.Globalization;
using System.Text;

namespace Omnigrave.Games.KeyForge;

readonly record struct Option(int Id, string Kind, string Label, string Target)
{
    static readonly string[] Cards = ["card", "play", "discard", "reap", "fight", "action", "omni", "unstun", "recall", "prophecy"];
    // In the order of a card's menu: using it first, throwing it away last.
    static readonly (string Kind, string Verb, string Icon)[] Verbs = [("play", "Play", "play"), ("reap", "Reap", "*aember"), ("fight", "Fight", "swords"), ("action", "Action", "sparkle"), ("omni", "Omni", "sparkle"),
        ("unstun", "Remove Stun", "*stun"), ("prophecy", "Make Active", "eye"), ("recall", "Return to Hand", "up"), ("discard", "Discard", "down")];

    /// <summary>It points at a card.</summary>
    public bool OnCard => Target != "" && Cards.Contains(Kind);
    /// <summary>It points at a place in the battleline.</summary>
    public bool OnPlace => Kind is "left" or "right" or "place";
    public int Rank { get { var k = Kind; return Array.FindIndex(Verbs, v => v.Kind == k) is var i and >= 0 ? i : 99; } }
    public string Verb { get { var k = Kind; return Verbs.FirstOrDefault(v => v.Kind == k).Verb ?? Label; } }
    /// <summary>A name of data/icons.json, or with a star one of the game's own icons.</summary>
    public string Icon { get { var k = Kind; return Verbs.FirstOrDefault(v => v.Kind == k).Icon ?? "arrow"; } }
}

/// <summary>A question to this seat.</summary>
sealed class Prompt
{
    static readonly Dictionary<string, string> Titles = new() { ["mulligan"] = "Keep hand?", ["house"] = "Choose a house", ["main"] = "Your Move", ["key"] = "Choose a key", ["archives"] = "Take archives?", ["order"] = "Next effect" };

    public required int Id, Min, Max;
    public required string Kind;
    public required List<Option> Options;
    /// <summary>Answered with a card's own menu.</summary>
    public bool Menu => Kind == "main";
    public bool Many => Max != 1;
    /// <summary>Name a card: any of both decks.</summary>
    public bool Naming => Kind == "name";
    /// <summary>Houses and keys are big buttons.</summary>
    public bool Big => Kind is "house" or "key";

    public static Prompt Read(J j) => new()
    {
        Id = j["promptId"].Int, Min = j["min"].Int, Max = j["max"].Int, Kind = j["kind"].Str, Options = [.. j["options"].Select(o => new Option(o["id"].Int, o["kind"].Str, o["label"].Str, o["target"].Str))],
    };

    public string Title(Board b) => b.Title != "" ? b.Title : Titles.TryGetValue(Kind, out var t) ? t : Options.Any(o => o.OnPlace) ? "Choose a flank" : "Choose";
    public Dictionary<string, List<Option>> ByCard => Options.Where(o => o.OnCard).GroupBy(o => o.Target).ToDictionary(g => g.Key, g => g.ToList());
    /// <summary>Answers that are neither a card nor a place: buttons. The end of the turn is on the phase tracker.</summary>
    public IEnumerable<Option> Buttons => Options.Where(o => !o.OnCard && !o.OnPlace && o.Kind != "end");
    public Option? End => Options.Where(o => o.Kind == "end").Cast<Option?>().FirstOrDefault();

    /// <summary>What stands on a button.</summary>
    public static string Label(Option o) => o.Kind switch { "house" => Names.House(o.Target != "" ? o.Target : o.Label), "cancel" => "Cancel", _ => Names.Capital(o.Label) };

    /// <summary>The places a flank question offers: the ends of the battleline, or any gap with Deploy.</summary>
    public IEnumerable<(int Index, Option Option)> Places(int creatures) => Options.Where(o => o.OnPlace)
        .Select(o => (Index: o.Kind == "left" ? 0 : o.Kind == "right" ? creatures : int.TryParse(o.Target, out var i) ? i : -1, Option: o)).Where(p => p.Index >= 0).DistinctBy(p => p.Index);

    /// <summary>The options of a name question that hold every word typed; those that start with them come first.</summary>
    public List<Option> Find(string typed)
    {
        static string Plain(string s) => string.Concat(s.Normalize(NormalizationForm.FormD).Where(c => char.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && c is not ('’' or '\''))).Replace("æ", "ae").Replace("Æ", "ae").ToLowerInvariant();
        var text = Plain(typed).Trim();
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. Options.Where(o => o.Kind == "name" && words.All(Plain(o.Label).Contains)).OrderBy(o => Plain(o.Label).StartsWith(text) ? 0 : 1)];
    }

    /// <summary>What each hand card may do now, and where on the table: a creature at an end of the battleline, an artifact beside the others, an upgrade on a creature, an action anywhere, a discard on the pile.</summary>
    public Dictionary<string, List<(Option Option, Drop At)>> HandPlays(Board b, int me)
    {
        var plays = new Dictionary<string, List<(Option, Drop)>>();
        var side = b.Sides[me];
        foreach (var o in Options)
        {
            if (side.Hand.FirstOrDefault(c => c.Key == o.Target) is not { } card || card.Key == "") continue;
            IEnumerable<Drop> places = o.Kind switch
            {
                "discard" => [new("discard")],
                "play" when card.Creature => side.Creatures.Count > 0 ? [new("battleline"), new("battleline", side.Creatures.Count)] : [new("battleline")],
                "play" when card.Type.Contains("Artifact") => [new("artifacts", side.Artifacts.Count)],
                "play" when card.Type.Contains("Upgrade") => b.Sides.SelectMany(s => s.Creatures).Select((c, i) => new Drop("card", i, c.Key)),
                "play" => [new("table")],
                _ => [],
            };
            foreach (var at in places) { if (!plays.TryGetValue(card.Key, out var list)) plays[card.Key] = list = []; list.Add((o, at)); }
        }
        return plays;
    }

    /// <summary>The answer that a drop has given already: the end of the battleline, or the creature.</summary>
    public Option? Follows(Drop at, int creatures) => at.On != "" ? Options.Where(o => o.Kind == "card" && o.Target == at.On).Cast<Option?>().FirstOrDefault()
        : at.Zone == "battleline" ? Places(creatures).Where(p => p.Index == at.Index).Select(p => (Option?)p.Option).FirstOrDefault() : null;
}

/// <summary>Where a hand card can be let go on this seat's side.</summary>
readonly record struct Drop(string Zone, int Index = 0, string On = "");
