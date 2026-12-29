namespace Omnigrave;

/// <summary>
/// What the server tells of a duel, as sounds. Hand it each step's events when the table shows that step: <c>DuelSounds.Heard("ygo", events, seat)</c>.
/// What hands do (lift, drop, drag) and what has to fit a movement (rest, impact) the table plays itself.
/// </summary>
public static class DuelSounds
{
    /// <param name="me">The player's seat; a watcher hears as seat 0.</param>
    /// <param name="where">Where a card lies on the table, from left to right, by its key. Without it all comes from the middle.</param>
    /// <param name="blow">An attack lands in this step, so the table plays its impact and the damage stays silent.</param>
    public static void Heard(string game, IEnumerable<J> events, int me, Func<string, float>? where = null, bool blow = false)
    {
        // Each sound once in a step, the way the table moves everything of a step at once.
        var once = new HashSet<string>();
        var late = 0.0;
        foreach (var e in events)
        {
            var p = e["payload"];
            var kind = e["kind"].Str;
            var name = kind == "turn" ? p["seat"].IsNumber && p["seat"].Int == Math.Max(0, me) ? "your-turn" : null : game switch { "fow" => Fow(kind, p, blow), "keyforge" => KeyForge(kind, p), "ygo" => Ygo(kind, p, blow), _ => null };
            if (name is null || !once.Add(name)) continue;
            var key = new[] { "key", "card", "to", "from", "fromKey" }.Select(n => p[n]).FirstOrDefault(v => v.IsText).Str;
            // More than one kind in a step: a moment apart, so each can be told.
            Sound.Play(name, where is null || key == "" ? 0 : where(key), 1, 1, late);
            if (late < .24) late += .06;
        }
    }

    static string? Fow(string kind, J p, bool blow) => kind switch
    {
        "attack" or "block" => "lift", "draw" or "call" => "drop", "search" or "mulligan" => "shuffle", "standby" => "set",
        "damage" => p["seat"].IsNumber && !blow ? "life" : null, "destroy" => "destroy", "judgment" => "awaken", _ => null
    };

    static string? Ygo(string kind, J p, bool blow) => kind switch
    {
        "draw" => "draw", "summon" => p["how"].Str == "flip" ? "flip" : "play", "set" => "set", "position" => "rest", "chain" => "shove", "chain_solved" => "fan",
        "chain_negated" or "chain_disabled" => "negate", "attack" => "place", "damage" => blow ? null : "hurt", "pay" => "hurt", "recover" => "heal",
        "shuffle" => "riffle", "coin" => "coin", "dice" => "dice", "card_shown" or "reveal" => "reveal", "counter" => "counter", "equip" => "stack",
        "move" => (Zone(p["from"]), Zone(p["to"])) switch
        {
            (not 'G', 'G') => (p["reason"].Int & 1) == 1 ? "destroy" : Zone(p["from"]) == 'D' ? "mill" : null,
            (not 'R', 'R') => "banish", ('M' or 'S', 'H') => "return", ('D' or 'G' or 'R', 'H') => "draw", _ => null
        },
        _ => null
    };

    /// <summary>"0M2" is the third monster zone of seat 0.</summary>
    static char Zone(J key) => key.Str is { Length: > 1 } k ? k[1] : ' ';

    static string? KeyForge(string kind, J p) => kind switch
    {
        "move" => p["reason"].Str switch
        {
            "draw" => "draw", "destroy" or "sacrifice" => "destroy", "purge" => "banish", "return" => "return", "archive" => "stack", "discard" => "drop",
            _ => p["to"].Str is "play" or "playing" ? "play" : null
        },
        "fight" => "place", "aember" => p["amount"].Num > 0 ? "click" : null, "steal" or "capture" or "pay" => "click", "forge" => "forge", "unforge" => "negate",
        "action" or "trigger" or "tide" or "flip" => "shove", "prophecy" => "reveal", "heal" => "heal", "ward" => "block", "shuffle" => "riffle", "mulligan" => "shuffle", _ => null
    };
}
