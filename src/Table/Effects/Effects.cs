using Godot;

namespace Omnigrave.Tables;

/// <summary>
/// Something that happens at the table, for the eye. `Key` is the card it is about, `To` the other card or the pile it goes to, `Side` whose it is
/// (1 the viewer, -1 the other player), `Amount` a number, `Tint` the card's colour, `Kin` its nature by name (see <see cref="Tables.Kin"/>; without it the tint tells).
/// <para>Cards: "summon" (How: normal, special, flip, extra for a great one), "set", "play", "activate" (goes on the chain, Amount: its number), "resolve", "negate",
/// "destroy", "banish", "send", "return", "reveal", "boost", "weaken", "counter", "gain", "ward", "stun", "target", "awaken", "block". Players: "damage", "heal", "pay",
/// "draw", "forge" (Amount: which key). Fights: "attack", "finish" (the blow that ends the game, Side: who loses). The duel: "turn", "phase", "win", "lose".</para>
/// </summary>
public sealed record Fx(string Kind, string? Key = null, string? To = null, int Side = 0, int Amount = 0, string How = "", Color? Tint = null, string Kin = "");

/// <summary>
/// What a duel looks like beyond moving cards: light, sparks, rings. All of it is short, never covers a card's name, text or numbers for longer
/// than a moment, and does less on Low. Nothing waits for it. Without Motion there is none. Its time is the table's: Speed holds for it too.
/// </summary>
public partial class Effects(TableView table)
{
    TableView Table => table;
    /// <summary>Everything drawn hangs here; its axes are the arena's.</summary>
    public Node3D Root { get { if (field is null) { field = new EffectsRoot(this) { Name = "Effects" }; table.AddChild(field); } return field; } }
    static bool On => Settings.Motion;
    int Quality => Math.Clamp(Settings.Quality, 0, 3);

    /// <summary>Kinds that are about a card on its way out: it is meant itself, not what lies at its key now.</summary>
    public static bool Leaves(Fx fx) => fx.Kind is "destroy" or "sacrifice" or "banish" or "purge" or "remove" or "send" or "discard" or "return" or "bounce";

    // ---- time ----
    // Seconds of the table's time since the effects began. It starts anew when nothing is alive, so the numbers stay small and exact.
    double _began = -1;
    float _now;
    float At(double ms) => (float)((ms - _began) / 1000);
    readonly List<(float At, Action Do)> _later = [];

    void Wake()
    {
        if (_sparks is null || _made != Quality) Make();
        if (_began < 0) _began = TableView.Now;
        _now = At(TableView.Now);
    }
    /// <summary>Does something at a time of the effects' clock; what is due is done at once.</summary>
    void When(float at, Action act) { if (at <= _now) act(); else _later.Add((at, act)); }

    /// <summary>When a card on its way arrives; now, if it lies.</summary>
    float Lands(CardNode c) => c.Flying ? At(c.Start + c.Time) : _now;
    float Leaves_(CardNode c) => c.Flying ? Math.Max(_now, At(c.Start)) : _now;

    // ---- what the table tells ----
    /// <summary>One thing happens, with the cards it is about as they are on the new board (null when not on it).</summary>
    public void Play(Fx fx, CardNode? card, CardNode? to)
    {
        if (!On) return;
        EffectsTry.Film(table, fx, $"{(card is null ? "no card" : "card")} {(to is null ? "" : "to")}");
        Wake();
        Crowd();
        // A blow comes first; what it does to players and cards shows when it lands.
        var blow = table.Striking ? _now + TableView.StrikeTime / 1000 : _now;
        switch (fx.Kind)
        {
            case "summon": if (card is not null) Summon(fx, card); break;
            case "play": if (card is not null) { var k = Kin.Of(fx); _greeted[card] = Lands(card) + .1f; When(Lands(card), () => Arrive(card, k, .8f)); } break;
            case "set": if (card is not null) SetDown(card); break;
            case "activate": if (card is not null) Activate(fx, card); break;
            case "resolve": Resolve(fx, card); break;
            case "negate": if (card is not null) Negate(card); break;
            case "destroy" or "sacrifice": if (card is not null) Destroy(fx, card, to); break;
            case "banish" or "purge" or "remove": if (card is not null) Banish(fx, card, to); break;
            case "send" or "discard" or "return" or "bounce": if (card is not null) Send(fx, card, to); break;
            case "attack": Attack(fx, card, to); break;
            case "damage": When(blow, () => Damage(fx)); break;
            case "heal" or "recover": Heal(fx); break;
            case "pay": Pay(fx); break;
            case "draw": Draw(fx); break;
            case "turn": Turn(fx.Side); break;
            case "finish": When(blow, () => Finish(fx.Side)); break;
            case "win": End(true); break;
            case "lose": End(false); break;
            case "forge": Forge(fx); break;
            case "awaken": if (card is not null) Awaken(fx, card); break;
            case "boost" or "gain" or "counter": if (card is not null) Power(fx, card, true); break;
            case "weaken" or "stun": if (card is not null) Power(fx, card, false); break;
            case "ward" or "block": if (card is not null) Ward(fx, card); break;
            case "reveal" or "target": if (card is not null) Point(fx, card); break;
            case "phase": break;
        }
    }

    /// <summary>An attack touches its target (null: the other player), going `way`.</summary>
    public void Impact(CardNode from, CardNode? to, Vector3 way)
    {
        if (!On) return;
        Wake();
        Struck(from, to, way);
    }

    /// <summary>A card came to lie on the field or a pile.</summary>
    public void Landed(CardNode card)
    {
        // Cards that only close up, turn or slide make no wind.
        if (!On || card.Arc < .5f) return;
        Wake();
        if (_greeted.Remove(card, out var until) && _now <= until) return;
        Crowd();
        Settle(card);
    }

    public void Tick(float delta)
    {
        if (_began < 0) { if (On && _sparks is null) Warm(); return; }
        _now = At(TableView.Now);
        for (var i = 0; i < _later.Count; i++)
        {
            if (_later[i].At > _now) continue;
            var act = _later[i].Do;
            _later.RemoveAt(i--);
            act();
        }
        Trails();
        Arrows();
        var lives = _later.Count > 0 || _arrows.Count > 0;
        foreach (var p in Pools) lives |= p.Tick(_now);
        lives |= Things();
        if (lives) return;
        _began = -1; _greeted.Clear(); _crowd = 0;
        foreach (var p in Pools) p.Reset();
    }

    public void Clear()
    {
        _later.Clear(); _arrows.Clear(); _greeted.Clear();
        foreach (var t in _things) if (GodotObject.IsInstanceValid(t.Node)) t.Go();
        _things.Clear();
        foreach (var p in Pools) p.Reset();
        _began = -1; _great = -1;
    }

    /// <summary>A click or a key ends a great moment's sign at once. The click still does what it was meant for.</summary>
    internal void Hush()
    {
        if (_great < 0 || _began < 0) return;
        if (_now < _greatUntil) _over!.Set(_great, default, default, default, default, Colors.Black, -1000, 1, 0, 0);
        _great = -1;
    }

    /// <summary>Cards whose landing is part of something greater, until when.</summary>
    readonly Dictionary<CardNode, float> _greeted = [];

    // Many things at once share the sparks, so ten cards that fall look like one great fall and cost no more.
    float _crowd, _crowdAt;
    void Crowd() { _crowd = Math.Max(0, _crowd - Math.Max(0, _now - _crowdAt) * 4) + 1; _crowdAt = _now; }
}

/// <summary>Hears the click that ends a great moment.</summary>
sealed partial class EffectsRoot : Node3D
{
    readonly Effects _of;
    public EffectsRoot() => _of = null!;
    public EffectsRoot(Effects of) => _of = of;
    public override void _Input(InputEvent e) { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } or InputEventScreenTouch { Pressed: true } or InputEventKey { Pressed: true, Echo: false }) _of.Hush(); }
}
