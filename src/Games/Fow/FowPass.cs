namespace Omnigrave.Games.Fow;

/// <summary>Where a duel stands: whose turn, which one, which phase.</summary>
public readonly record struct FowMoment(int Me, int TurnSeat, string Phase, int Turn);

/// <summary>
/// Passing that goes on by itself after one press: until the chase is empty, through a battle step, or until a later moment.
/// It knows only what both players see, and ends as soon as anything new happens.
/// </summary>
public sealed class FowPass
{
    public enum Until { Chase, Entry, MyTurn, AfterDraw, Main }
    static readonly string[] Phases = ["draw", "recovery", "main", "battle", "end"];

    public Until Kind { get; private init; }
    public string Label { get; private init; } = "";
    /// <summary>On a button in the side panel.</summary>
    public string Short => Kind switch { Until.Chase => "Chase Clears", Until.MyTurn => "My Turn Starts", Until.AfterDraw => "After My Draw", Until.Main => "My Main Phase", _ => $"Pass to #{Index + 1}" };
    /// <summary>For <see cref="Until.Entry"/>, the place in the chase, from the bottom.</summary>
    public int Index { get; private init; } = -1;
    FowMoment _at;
    int _chase, _action, _stop;
    List<string> _entries = [];
    string? _battle;
    HashSet<FowOption> _offered = [];

    static HashSet<FowOption> Kinds(IEnumerable<FowOption> options) => [.. options.Select(o => o with { Id = 0 })];
    static string? BattleOf(FowBoard b) => b.Battle is { Passing: true } && b.Chase.Count == 0 ? b.PublicState : null;

    /// <summary>What one press passes to now. Null when a press is only one pass.</summary>
    public static string? Shortcut(FowBoard b) => b.ChaseRevision is null ? null
        : b.Chase.Count > 0 ? "Pass to Resolution"
        : b.Battle is not { Passing: true } t ? null
        : t.After ? "Pass to Main" : t.Attacker is null ? "Pass to Attack" : t.BeforeBlock ? "Pass to Block" : "Pass to Damage";

    /// <summary>Pass until the chase is empty or the battle step is over.</summary>
    public static FowPass? Clear(FowBoard b, IEnumerable<FowOption> options) => Shortcut(b) is not { } label ? null
        : new() { Kind = Until.Chase, Label = label, _chase = b.ChaseRevision!.Value, _entries = [.. b.Chase.Select(e => e.Mark)], _battle = BattleOf(b), _offered = Kinds(options) };

    /// <summary>Whether only the chase is passed, not a battle step.</summary>
    public bool OnlyChase => Kind == Until.Chase && _battle is null;

    /// <summary>The later moments that can be passed to from here.</summary>
    public static List<FowPass> Stops(FowBoard b, FowMoment at)
    {
        List<FowPass> all = [];
        if (at.Me is not (0 or 1) || at.TurnSeat is not (0 or 1) || at.Turn < 1 || !Phases.Contains(at.Phase) || b.ActionRevision is not { } action || b.ChaseRevision is not { } chase) return all;
        List<string> entries = [.. b.Chase.Select(e => e.Mark)];
        void Add(Until kind, string label, int stop = 0, int index = -1) => all.Add(new() { Kind = kind, Label = label, Index = index, _stop = stop, _at = at, _chase = chase, _action = action, _entries = entries });
        for (var i = b.Chase.Count - 1; i >= 0; i--) Add(Until.Entry, $"Pass Until #{i + 1} · {(b.Chase[i].Ability != "" ? b.Chase[i].Ability : b.Chase[i].Card.Name)} Resolves", 0, i);
        if (at.Me != at.TurnSeat && b.NextTurnSeat == at.Me)
        {
            Add(Until.MyTurn, "Pass Until My Turn");
            Add(Until.AfterDraw, "Pass Until After My Next Draw", at.Turn + 1);
            Add(Until.Main, "Pass Until My Next Main Phase", at.Turn + 1);
        }
        else if (at.Me == at.TurnSeat && at.Phase is "draw" or "recovery")
        {
            if (at.Phase == "draw" && b.DrawStep == "before" && at.Turn > 1) Add(Until.AfterDraw, "Pass Until After My Draw This Turn", at.Turn);
            Add(Until.Main, "Pass Until My Main Phase This Turn", at.Turn);
        }
        return all;
    }

    /// <summary>
    /// Whether the next plain pass still belongs to what the player agreed to. The first no ends it for good. A chase that resolves can
    /// open new actions without anyone playing them, so only a battle step looks at what is on offer.
    /// </summary>
    public bool Goes(FowBoard b, FowMoment at, IEnumerable<FowOption>? options = null)
    {
        if (b.ChaseRevision != _chase) return false;
        var same = b.Chase.Count <= _entries.Count && b.Chase.Select((e, i) => e.Mark == _entries[i]).All(x => x);
        if (Kind == Until.Chase) return _battle is null ? same && b.Chase.Count > 0 : BattleOf(b) == _battle && (options is null || Kinds(options).IsSubsetOf(_offered));
        if (at.Me != _at.Me || !Phases.Contains(at.Phase) || b.ActionRevision != _action || !same) return false;
        if (at.Turn == _at.Turn)
        {
            if (at.TurnSeat != _at.TurnSeat || Array.IndexOf(Phases, at.Phase) < Array.IndexOf(Phases, _at.Phase)) return false;
            if (Kind == Until.Entry) return at.Phase == _at.Phase && Index < b.Chase.Count;
            if (at.TurnSeat != at.Me) return b.NextTurnSeat == at.Me;
        }
        // A missed draw or an unexpected extra turn ends it, rather than an empty main phase that would end the turn.
        if (Kind is not (Until.AfterDraw or Until.Main) || at.Turn != _stop || at.TurnSeat != at.Me) return false;
        return Kind == Until.AfterDraw ? at.Phase == "draw" && b.DrawStep == "before" : at.Phase is "draw" or "recovery";
    }

    /// <summary>Only a pass, will and taking back are on offer: nothing worth stopping for.</summary>
    public static bool Quiet(List<FowOption> options) => options.Any(o => o.Kind == "pass") && options.All(o => o.Kind is "pass" or "will" or "takeback");
}
