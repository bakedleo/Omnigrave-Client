using System.Text.RegularExpressions;

namespace Omnigrave.Games.Fow;

/// <summary>One thing the open question offers.</summary>
public sealed record FowOption(int Id, string Kind, string Label, string? Target)
{
    public static List<FowOption> List(J options) => [.. options.Select(o => new FowOption(o["id"].Int, o["kind"].Str, o["label"].Str, o.Has("target") ? o["target"].Str : null))];
    /// <summary>Written on its button.</summary>
    public string Name => Kind switch { "standby" => "Set Face Down in Standby", "will" => "Float Will · " + Label, _ => FowWords.Button(Label) };
}

/// <summary>What stands beside an ability in a card's menu: its effect in a word, its cost and its rules.</summary>
public sealed record FowMarker(string Title, string Cost, string Detail, string Card = "");

/// <summary>The words of a duel: questions, buttons and the log.</summary>
public static partial class FowWords
{
    static readonly HashSet<string> Small = ["a", "an", "and", "as", "at", "but", "by", "for", "from", "in", "into", "of", "on", "or", "the", "to", "with"];

    /// <summary>A label of the engine as a button writes it: Title Case, card names and symbols as they are.</summary>
    public static string Button(string label)
    {
        var words = label.Split(' ');
        for (var i = 0; i < words.Length; i++)
        {
            var w = words[i];
            if (w.Length == 0 || !char.IsLower(w[0]) || i > 0 && i < words.Length - 1 && Small.Contains(w)) continue;
            words[i] = char.ToUpperInvariant(w[0]) + w[1..];
        }
        return string.Join(' ', words);
    }

    /// <summary>What the open question asks for, in the game's words.</summary>
    public static string Title(string kind, List<FowOption> options, int min, int max, FowBoard b, string phase, bool myMain)
    {
        var chase = b.Chase.Count > 0;
        if (kind == "main" && !chase)
            return b.Battle is { After: true } t ? t.Attacker is not null || t.Attacked is not null ? "After Damage" : "Battle Ends"
                : b.Battle?.Blocker is not null ? "Attack Blocked"
                : b.Battle?.Attacker is not null ? b.Battle.BeforeBlock ? "Before Blocking" : "Before Damage"
                : phase == "battle" ? "Before Attack"
                : phase == "draw" ? b.DrawStep == "after" ? "After Draw" : "Before Draw"
                : phase == "end" ? "End Phase"
                : myMain ? b.Attackers.Count > 0 ? "Choose a card or attack" : "Your Move" : "Your Priority";
        var l = options.FirstOrDefault(o => o.Kind is not ("cancel" or "none" or "pass" or "no"))?.Label ?? "";
        var n = min == max ? max.ToString() : min == 0 ? "up to " + max : $"{min} to {max}";
        switch (kind)
        {
            case "main": return "Respond";
            case "target": return (l != "" && l != "Target" ? l + ": choose " : "Choose ") + (max > 1 ? n + " targets" : "a target");
            case "cards": return l.StartsWith("Pay ") ? l + ": rest a card" : l == "Mulligan" ? l : l == "Discard" ? "Discard " + n : $"{l}: choose {n}";
            case "search": return $"{l}: choose {n} from deck";
            case "attacker": return "Choose an attacker";
            case "attack": return "Choose what to attack";
            case "block": return "Choose a blocker";
            case "yesno": return l + "?";
            case "triggerOrder": return "Choose the next trigger to put on the chase";
            case "option" or "mode": return "Choose one";
            case "order": return "Choose the order";
            default: return kind == "" ? "" : char.ToUpperInvariant(kind[0]) + kind[1..];
        }
    }

    /// <summary>A line of the log, or null for what is not worth one. `card` names what a key stands for.</summary>
    /// <returns>The player it starts with, and the rest.</returns>
    public static (string Who, string Text)? Line(string kind, J p, int me, bool watching, Func<int, string> seat, Func<string, string> card)
    {
        string Who() => watching ? seat(p["seat"].Int) : p["seat"].Int == me ? "You" : "Opponent";
        string Name() => p["card"]["name"].Or("a card");
        string at = p["card"].IsText ? card(p["card"].Str) : "", to = card(p["target"].Str), hit = card(p["attacker"].Str);
        return kind switch
        {
            "turn" => ("", $"Turn {p["turn"].Str}: {(watching ? seat(p["seat"].Int) : p["seat"].Int == me ? "yours" : "opponent's")}"),
            "play" => (Who(), " played " + Name()),
            "activate" => (Who(), " used " + Name()),
            "trigger" => ("", Name() + " triggered"),
            "resolve" => ("", Name() + " resolved"),
            "judgment" => (Who(), ": Judgment"),
            "call" => (Who(), " called a stone"),
            "attack" => ("", at != "" && to != "" ? $"{at} attacked {(to == "You" ? "you" : to)}" : "Attack"),
            "block" => ("", at != "" && hit != "" ? $"{at} blocked {hit}" : "Block"),
            "damage" => p.Has("seat") ? (Who(), " took " + p["amount"].Str) : null,
            "destroy" => ("", Name() + " destroyed"),
            "draw" => p.Has("card") ? ("You", " drew " + Name()) : null,
            "mulligan" => (Who(), " redrew " + p["count"].Str),
            "takeback" => (Who(), " took back " + p["name"].Str),
            "standby" => (Who(), " set a card"),
            _ => null
        };
    }

    // ---- abilities ----
    [GeneratedRegex(@"^\[Activate\]\s*", RegexOptions.IgnoreCase)] private static partial Regex Activate();
    [GeneratedRegex(@"^(?:\[|when\b|whenever\b|at\b|if\b)|⇒", RegexOptions.IgnoreCase)] private static partial Regex NoCost();
    [GeneratedRegex(@"^(?:\{|banish |remove |discard |pay |rest |return |put )", RegexOptions.IgnoreCase)] private static partial Regex CostStart();
    [GeneratedRegex(@"\{(?:[WRBGUVXC]|\d+)\}", RegexOptions.IgnoreCase)] private static partial Regex Will();
    [GeneratedRegex(@"^(?:this card deals?|deal)\s+(?:x|\d+)\s+damage\b", RegexOptions.IgnoreCase)] private static partial Regex Hits();
    [GeneratedRegex(@"^(?:you )?gain (?:x|\d+) life", RegexOptions.IgnoreCase)] private static partial Regex Heals();
    [GeneratedRegex(@"^(recover|draw|destroy|produce)\b", RegexOptions.IgnoreCase)] private static partial Regex Starts();

    /// <summary>What an option of a card's menu does, by the engine's hint and the line of the card that fits it. Null when its name says it all.</summary>
    public static FowMarker? Marker(FowOption o, List<FowHint> hints, string text)
    {
        if (o.Kind == "attackwith") return new("Attack", "", "Start a battle with this card and choose what to attack.");
        if (o.Kind != "activate") return null;
        var h = hints.FirstOrDefault(h => h.Id == o.Id && h.Target == o.Target);
        var line = h is null || h.Granted ? "" : Printed(text, h);
        var colon = line.IndexOf(':');
        if (colon > 0)
        {
            string cost = Activate().Replace(line[..colon], "").Trim(), detail = line[(colon + 1)..].Trim();
            if (cost != "" && detail != "") return new(Effect(detail), cost, detail);
        }
        var symbols = h is null ? "" : string.Join(' ', new[] { h.Will, h.Rest ? "{Rest}" : "" }.Where(s => s != ""));
        return new(h?.Granted == true ? "Granted Ability" : "Activate", symbols, line != "" ? line : h?.Art is { Length: > 0 } art ? art : o.Name, h?.Granted == true || line != "" ? "" : text);
    }

    /// <summary>The one line of the card whose cost is the hint's. Empty when none or several fit.</summary>
    static string Printed(string text, FowHint h)
    {
        var fits = text.Split('\n').Select(s => s.Trim()).Where(s => s != "").Where(line =>
        {
            if (h.Art != "") return line.Contains(h.Art, StringComparison.OrdinalIgnoreCase);
            var end = line.IndexOf(':');
            if (end < 0) return false;
            var cost = Activate().Replace(line[..end], "").Trim();
            if (cost == "" || NoCost().IsMatch(cost) || !CostStart().IsMatch(cost)) return false;
            return h.Rest == cost.Contains("{rest}", StringComparison.OrdinalIgnoreCase) && string.Concat(Will().Matches(cost).Select(m => m.Value)) == h.Will;
        }).ToList();
        return fits.Count == 1 ? fits[0] : "";
    }

    static string Effect(string rule) => Hits().IsMatch(rule) ? "Deal Damage" : Heals().IsMatch(rule) ? "Gain Life"
        : Starts().Match(rule) is { Success: true } m ? m.Value.ToLowerInvariant() switch { "recover" => "Recover", "draw" => "Draw", "destroy" => "Destroy", _ => "Produce Will" } : "Activate";
}
