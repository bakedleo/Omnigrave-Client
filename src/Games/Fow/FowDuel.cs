using Godot;

namespace Omnigrave.Games.Fow;

/// <summary>
/// One seat's side of a duel, without any picture of it: the newest board, the open question with its picks, what each card offers, and
/// passing that goes on by itself. The screen hands in the messages, reads the state after <see cref="Changed"/> and sends what <see cref="Send"/> gives it.
/// </summary>
public sealed class FowDuel(FowCatalog cards)
{
    /// <summary>How a pass goes out without the player: it was agreed to, only for the chase or as a plan, or there is nothing to do. Grace leaves time to take a play back.</summary>
    public enum Auto { None, Immediate, Requested, Quiet, Grace }

    public FowCatalog Cards => cards;
    public FowBoard? Board { get; private set; }
    public FowMoment At { get; private set; }
    public int Me => Math.Max(0, At.Me);
    public bool Watching { get; set; }

    // ---- the question ----
    public int PromptId { get; private set; } = -1;
    public bool Asked => PromptId >= 0;
    public string Kind { get; private set; } = "";
    public List<FowOption> Options { get; private set; } = [];
    public int Min { get; private set; }
    public int Max { get; private set; }
    public List<int> Picks { get; private set; } = [];
    public bool Many => Asked && Max != 1;
    int? _revision;
    /// <summary>The card that attacks, until the engine asks for the attacker.</summary>
    public string? AttackWith { get; private set; }

    // ---- the player's settings ----
    public Func<bool> AutoPass = () => true, ManualWill = () => false;
    /// <summary>The player has something open, so nothing may pass meanwhile.</summary>
    public Func<bool> Paused = () => false;
    /// <summary>The other player asked for an undo, or this one did.</summary>
    public bool Undoing { get; set; }
    /// <summary>The other seat is a person, not a bot.</summary>
    public bool Person { get; set; }
    /// <summary>The table shows. Before that nothing is passed.</summary>
    public bool Shown { get; set; }
    public bool Over { get; private set; }

    public FowPass? Plan { get; private set; }
    bool _hold;

    public event Action? Changed;
    /// <summary>Prompt id, picks, revision, and whether nobody chose it.</summary>
    public Func<int, List<int>, int?, bool, Task> Send = (_, _, _, _) => Task.CompletedTask;

    // ---- messages ----
    /// <summary>A new board. `fresh`: another game, an undo or a new connection, so nothing agreed to before counts.</summary>
    public void View(FowBoard board, FowMoment at, bool fresh)
    {
        (Board, At) = (board, at);
        Clear();
        if (fresh) { _hold = Plan is not null; Plan = null; AttackWith = null; Over = false; }
        else if (Plan is { } p && !p.Goes(board, at)) { if (p.Kind != FowPass.Until.Chase || p.OnlyChase && board.Chase.Count > 0) Stop(); else Plan = null; }
        Changed?.Invoke();
    }

    /// <summary>What just happened. Anything a player did ends a plan that reaches further than the chase.</summary>
    public void Events(IEnumerable<string> kinds) { if (Plan is { Kind: not FowPass.Until.Chase } && kinds.Any(k => k is "attack" or "play" or "activate" or "call" or "trigger")) Stop(); }

    public void Prompt(J p)
    {
        if (Board is null || Watching || Over) return;
        PromptId = p["promptId"].Int; Kind = p["kind"].Str; Options = FowOption.List(p["options"]); Min = p["min"].Int; Max = p["max"].Int; _revision = p.Has("revision") ? p["revision"].Int : null; Picks = [];
        if (Plan is { } plan)
        {
            var plain = Kind == "main" && Pass is not null;
            if (plan.Kind != FowPass.Until.Chase) { if (!plain) Stop(); }
            else if (!plain || !plan.Goes(Board, At, Options)) Plan = null;
        }
        if (Kind == "attacker" && AttackWith is { } with)
        {
            AttackWith = null;
            if (Options.Find(o => o.Target == with) is { } o) { Choose(o); return; }
        }
        else if (Kind != "main") AttackWith = null;
        Changed?.Invoke();
        Wait();
    }

    public void End() { Over = true; Clear(); Plan = null; Changed?.Invoke(); }
    public void Lost() { Clear(); Plan = null; AttackWith = null; Changed?.Invoke(); }
    /// <summary>The answer went out by another way: a key or a window of the screen.</summary>
    public void Away() { if (Asked) Clear(); }
    /// <summary>Takes over which cards are marked.</summary>
    public void Mark(List<int> picks) { if (!picks.SequenceEqual(Picks)) Picks = [.. picks]; }
    /// <summary>Lets passing go on after an undo that was refused.</summary>
    public void Free() { _hold = false; Wait(); }
    void Clear() { PromptId = -1; Kind = ""; Options = []; Picks = []; _run++; }

    // ---- what is on offer ----
    public FowPay? Pay => Watching || Board?.Pay is not { } p || Asked && (Kind != "cards" || PromptId != p.PromptId) ? null : p;
    /// <summary>The own main phase with nothing on the way: the player moves freely.</summary>
    public bool MyMain => Board is { Chase.Count: 0, Battle: null or { Attacker: null } } && At.TurnSeat == Me && At.Phase == "main";
    FowOption? Main(string kind) => Kind == "main" ? Options.Find(o => o.Kind == kind) : null;
    public FowOption? Pass => Main("pass");
    public FowOption? Battle => Main("battle");
    public FowOption? Call => Undoing || Passing ? null : Options.Find(o => o.Kind == "call");
    FowOption? NoAttack => Kind == "attacker" ? Options.Find(o => o.Kind == "none") : null;
    /// <summary>What End Turn does now, or null.</summary>
    public FowOption? EndTurn => Over || Undoing || !Shown ? null : MyMain ? Pass : NoAttack;
    /// <summary>Where a press on a phase goes, or null.</summary>
    public FowOption? ToPhase(string id) => Undoing || !Shown ? null : id switch { "end" => MyMain ? Pass : NoAttack, "battle" when MyMain => Battle, _ => null };
    public string Title => Asked && Board is not null ? FowWords.Title(Kind, Options, Min, Max, Board, At.Phase, MyMain) : "";

    /// <summary>What each card can do now, by its key. A stone's own will shows only when the player wants to float it by hand.</summary>
    public Dictionary<string, List<FowOption>> Offers()
    {
        Dictionary<string, List<FowOption>> all = [];
        if (!Asked || Undoing || Board is null) return all;
        void Add(string key, FowOption o) { if (!all.TryGetValue(key, out var l)) all[key] = l = []; l.Add(o); }
        if (MyMain && Battle is not null) for (var i = 0; i < Board.Attackers.Count; i++) Add(Board.Attackers[i], new(-1 - i, "attackwith", "Attack", Board.Attackers[i]));
        foreach (var o in Options)
        {
            if (o.Target is not { } key) continue;
            if (o.Kind == "will" && Kind == "main" && !ManualWill() && Board.Field.Find(c => c.Key == key) is { } c && cards.Get(c.Id)?.Stone == true) continue;
            Add(key, o);
        }
        return all;
    }

    /// <summary>What a hand card does when it is dropped on this side of the table: be played or set in standby.</summary>
    public List<FowOption> Drops(string key) => Undoing || Pay is not null || Board?.Of(Me).Hand.Any(c => c.Key == key) != true ? [] : [.. Options.Where(o => o.Target == key && o.Kind is "play" or "standby")];

    public HashSet<string> Picked => [.. Options.Where(o => o.Target is not null && Picks.Contains(o.Id)).Select(o => o.Target!)];
    /// <summary>The question may be answered with none of its cards, by a button of its own.</summary>
    public bool CanDecline => Kind is "cards" or "search" && Min == 0 && Max == 1 && Pay is null && Options.All(o => o.Kind == "card");
    public void Decline() { if (CanDecline && Picks.Count == 0) _ = Out(false); }

    /// <summary>The options without a card: buttons in the question.</summary>
    public List<FowOption> Loose => [.. Options.Where(o => o.Target is null or "p0" or "p1" && !(MyMain && o.Kind is "pass" or "battle"))];
    public string NameOf(FowOption o) => o.Kind switch
    {
        "takeback" => Board?.Chase.LastOrDefault()?.Kind switch { "activate" => "Undo Ability", "judgment" => "Undo Judgment", _ => "Undo Play" },
        "pass" when !MyMain => "Pass Once",
        _ when o.Target is "p0" or "p1" => o.Target == "p" + Me ? "You" : Kind == "attack" ? "Attack Opponent" : "Opponent",
        _ => o.Name
    };

    // ---- answers ----
    public void Choose(FowOption o) => Choose(o, false);
    void Choose(FowOption o, bool auto)
    {
        if (!Asked || Undoing) return;
        if (o.Kind == "attackwith")
        {
            if (Battle is not { } battle || Board?.Attackers.Contains(o.Target ?? "") != true) return;
            AttackWith = o.Target;
            o = battle;
        }
        if (!Options.Contains(o)) return;
        if (Kind == "main") _hold = false;
        if (o.Kind == "cancel" && Pay is not null) Stop();
        if (o.Kind != "pass" && Plan is { } p) { if (p.Kind == FowPass.Until.Chase) Plan = null; else Stop(); }
        if (Many && o.Kind != "cancel")
        {
            if (!Picks.Remove(o.Id) && Picks.Count < Max) Picks.Add(o.Id);
            Changed?.Invoke();
            return;
        }
        Picks = [o.Id];
        _ = Out(auto);
    }
    /// <summary>Sends the marked cards.</summary>
    public void Confirm() { if (Many && Picks.Count >= Min) _ = Out(false); }

    async Task Out(bool auto)
    {
        var (id, picks, revision) = (PromptId, Picks, _revision);
        // The board stays as it is until the next one comes.
        Clear();
        Changed?.Invoke();
        try { await Send(id, picks, revision, auto); }
        catch (ApiError e) { Stop(); App.Say(e.Message, true); }
    }

    // ---- passing ----
    /// <summary>The later moments the player can pass to.</summary>
    public List<FowPass> Stops => Board is null || At.Me < 0 || Watching || Undoing || Over || MyMain || Asked && Pass is null || Pay is not null ? [] : FowPass.Stops(Board, At);
    /// <summary>What one press passes to, or null where a press is only one pass.</summary>
    public string? Shortcut => Board is null || Pass is null || MyMain ? null : FowPass.Shortcut(Board);
    /// <summary>Passes on until the chase is empty or the battle step is over.</summary>
    public void Advance() { if (Board is null || Pass is not { } pass || MyMain) return; Plan = FowPass.Clear(Board, Options); Choose(pass); }
    public void Begin(FowPass plan) { _hold = false; Plan = plan; Changed?.Invoke(); Wait(); }
    /// <summary>Ends all passing ahead. This question then waits for the player.</summary>
    public void Stop() { Plan = null; _hold = true; _run++; Changed?.Invoke(); }

    public Auto Goes
    {
        get
        {
            if (!Shown || !Asked || Pass is null || Board is null || Over || Watching || Undoing || MyMain || _hold || Paused()) return Auto.None;
            if (Plan is { } p && p.Goes(Board, At, Options)) return p.OnlyChase ? Auto.Immediate : Auto.Requested;
            if (!AutoPass() || !FowPass.Quiet(Options)) return Auto.None;
            return Options.Any(o => o.Kind == "takeback") ? Auto.Grace : Auto.Quiet;
        }
    }
    /// <summary>The open question passes by itself: nothing of it lights up.</summary>
    public bool Passing => Goes is not (Auto.None or Auto.Grace);

    int _run;
    /// <summary>Starts the wait for a pass that goes by itself. Call it again when what paused it is closed.</summary>
    public async void Wait()
    {
        var run = ++_run;
        var goes = Goes;
        if (goes == Auto.None) return;
        // Against a person a pass always takes a moment, so that its time tells nothing about the hand.
        var seconds = goes switch { Auto.Immediate => .02, Auto.Requested => .12, Auto.Grace => Person ? 2.5 : 1.5, _ => Person ? .5 : Board!.Chase.Count > 0 ? .25 : .12 };
        await App.It.ToSignal(App.It.GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        if (run == _run && Goes == goes && Pass is { } pass) Choose(pass, true);
    }

    // ---- names ----
    public string CardName(string? key) => key is "p0" or "p1" ? Seat(key[1] - '0') : Board?.Find(key)?.Name ?? "";
    public Func<int, string> SeatName = s => $"Player {s + 1}";
    public string Seat(int seat) => Watching ? SeatName(seat) : seat == Me ? "You" : "Opponent";
}
