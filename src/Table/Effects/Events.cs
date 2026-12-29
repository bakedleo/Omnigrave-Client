using Godot;

namespace Omnigrave.Tables;

/// <summary>What each thing that happens looks like. Lengths are in seconds at speed 1; the table's own moves: a flight .32 to .46, a blow lands after .35.</summary>
public partial class Effects
{
    static readonly Color White = new(1, 1, 1);
    static Vector3 High(Vector3 p, float z) => new(p.X, p.Y, z);

    // ---- cards that come ----
    /// <summary>Any card that comes down: the wind of it, and what lies about in this arena.</summary>
    void Settle(CardNode c)
    {
        var p = Lies(c);
        var pile = Table.Layout.Zones.GetValueOrDefault(c.Piece.Zone)?.Pile == true;
        var loose = Local.Of(Table.Arena.Data.Id);
        if (!pile) Lay(Sign.Outline, p.At, 2 * p.W + 1.8f, 2 * p.H + 1.8f, Table.Arena.Accent.A(.55f), .5f);
        Loose(p, loose, pile ? 6 : 20, pile ? .6f : 1);
    }

    void Loose(Place_ p, Local.Loose[] loose, float n, float power)
    {
        for (int i = 0, all = Count(n); i < all; i++)
        {
            var (at, way) = p.Rim();
            var l = loose[i % loose.Length];
            Spark(l.Bit, at, way * Any(.7f, 2.4f) * power + new Vector3(0, 0, Any(.5f, 2) * power), l.Color, l.Size * Any(.7f, 1.3f), Any(.6f, 1.25f), l.Pull, l.Drag, l.Light);
        }
    }

    /// <summary>A card arrives with its own nature: a ring, light under it, sparks of its kind.</summary>
    void Arrive(CardNode c, Kin k, float power)
    {
        if (!GodotObject.IsInstanceValid(c)) return;
        var p = Lies(c);
        Lay(k.Name == "water" ? Sign.Ripples : Sign.Wave, p.At, 3.4f * power + .6f, k.Main.A(.9f), .62f);
        Lay(Sign.Pool, p.At, 3.6f * power, k.Main.A(.55f), .5f);
        Lay(Sign.Outline, p.At, 2 * p.W + 1.8f, 2 * p.H + 1.8f, k.Main.A(.7f), .45f);
        Veil(c, Gleam.Runs, k.Second.A(.6f), .55f);
        if (k.Name == "earth") Lay(Sign.Cracks, p.At, 2.9f * power, k.Main.A(.9f), .9f);
        Burst(p, k, 26 * power, power);
        Loose(p, Local.Of(Table.Arena.Data.Id), 10 * power, .9f);
    }

    /// <summary>Sparks of a kind thrown out from the rim of a card.</summary>
    void Burst(Place_ p, Kin k, float n, float power)
    {
        for (int i = 0, all = Count(n); i < all; i++)
        {
            var (at, way) = p.Rim();
            var b = i % 3 == 2 ? k.Loose : k.Light;
            float up = b switch { Bit.Splinter => Any(2, 4.4f), Bit.Smoke => Any(.1f, .4f), Bit.Drop => Any(1.6f, 3.6f), _ => Any(.6f, 2.4f) };
            var side = k.Curtain == 2 ? new Vector3(-way.Y, way.X, 0) * 2.2f : default;
            Spark(b, at, (way * Any(1, 3.2f) + side) * power + new Vector3(0, 0, up), b == Bit.Smoke ? k.Main.Darkened(.45f).A(.5f) : i % 2 == 0 ? k.Main : k.Second,
                Large(b) * Any(.7f, 1.35f) * (b == Bit.Smoke ? 1.3f : 1), Any(.45f, 1), b is Bit.Splinter or Bit.Drop ? -6.5f : k.Pull, b == Bit.Smoke ? 2.4f : 1.7f, Shine(b), Long(b));
        }
    }

    void Summon(Fx fx, CardNode card)
    {
        var k = Kin.Of(fx);
        var lands = Lands(card);
        var p = Lies(card);
        float wait = lands - _now, x = p.At.X;
        _greeted[card] = lands + .1f;
        if (fx.How is "extra" or "ritual" or "great") { Great(k, card, p, lands); return; }
        if (fx.How is "special" or "flip")
        {
            // The circle is drawn while the card is on its way, and lights up under it.
            Lay(Sign.Circle, p.At, 3.7f, k.Main.A(.95f), wait + .95f, k.Points);
            Inward(p, k, 16, 1.7f, wait);
            if (fx.How == "special") Omnigrave.Sound.Play("summon", x, .7f, 1, Math.Max(0, wait - .3f) / Settings.Speed);
            When(lands, () =>
            {
                Arrive(card, k, 1.15f);
                Curtain(p.At, 1.12f, 1.5f, k.Main.A(.75f), .8f, k.Curtain);
                Beam(p.At, 1.9f, 3.2f, k.Main.A(.55f), .6f);
                Risen(p, k, 12);
            });
            return;
        }
        When(lands, () => Arrive(card, k, .85f));
    }

    void Inward(Place_ p, Kin k, float n, float far, float time)
    {
        if (time < .12f) return;
        for (int i = 0, all = Count(n); i < all; i++)
        {
            var a = Turned();
            var at = p.At + new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * Any(far * .8f, far * 1.4f) + new Vector3(0, 0, Any(.1f, 1.1f));
            var after = Any(0, time * .4f);
            Gather(k.Light is Bit.Splinter ? Bit.Glow : k.Light, at, High(p.At, .1f), i % 2 == 0 ? k.Main : k.Second, .2f, time - after, Any(1.6f, 2.8f), 1, .12f, after);
        }
    }

    /// <summary>What goes on rising from a card for a while.</summary>
    void Risen(Place_ p, Kin k, float n)
    {
        for (int i = 0, all = Count(n); i < all; i++)
        {
            var (at, way) = p.Rim();
            Spark(k.Light is Bit.Splinter or Bit.Drop ? Bit.Glow : k.Light, at, way * Any(.05f, .5f) + new Vector3(0, 0, Any(1.2f, 2.9f)), i % 2 == 0 ? k.Main : k.Second, .17f * Any(.7f, 1.4f), Any(.6f, 1.2f), .4f, 1.1f, 1, k.Light == Bit.Streak ? .4f : 0, Any(0, .3f));
        }
    }

    // ---- great moments ----
    int _great = -1;
    float _greatUntil;
    /// <summary>The sign that rises above it all. One at a time; a click ends it.</summary>
    void Rise(Sign sign, Vector3 at, Color tint, float size, float life = 1.25f)
    {
        Hush();
        _great = Stand(sign, at, size, size, tint, life);
        _greatUntil = _now + life;
    }

    void Great(Kin k, CardNode card, Place_ p, float lands)
    {
        var wait = lands - _now;
        Lay(Sign.Dusk, p.At, 22, 22, new(0, 0, 0, _made == 0 ? .35f : .55f), wait + 1.1f);
        Lay(Sign.Circle, p.At, 6.2f, k.Main, wait + 1.3f, k.Points);
        if (_made > 0) Lay(Sign.Circle, p.At, 3.1f, k.Second.A(.8f), wait + 1.1f, Math.Max(3, k.Points - 2));
        Inward(p, k, 44, 3.2f, wait);
        Omnigrave.Sound.Play("summon", p.At.X, 1, 1, Math.Max(0, wait - .3f) / Settings.Speed);
        if (k.Sound != "") Omnigrave.Sound.Play(k.Sound, p.At.X, .6f, 1, wait / Settings.Speed);
        When(lands, () =>
        {
            if (!GodotObject.IsInstanceValid(card)) return;
            Arrive(card, k, 1.7f);
            Lay(Sign.Wave, p.At, 9.5f, k.Second.A(.75f), .95f);
            Lay(Sign.Rays, p.At, 7.5f, k.Main.A(.7f), 1.1f);
            Beam(p.At, 2.9f, 6.5f, k.Main.A(.8f), .95f);
            Curtain(p.At, 1.5f, 2.3f, k.Main.A(.85f), 1.1f, k.Curtain);
            Curtain(p.At, 2.8f, 1.1f, k.Second.A(.5f), .9f, k.Curtain == 0 ? 0 : k.Curtain, .08f);
            Stand(Sign.Flash, High(p.At, .5f), 6, 3, k.Main.A(.5f), .35f);
            Veil(card, Gleam.Colours, k.Second, 1.1f);
            Risen(p, k, 40);
            Table.Shake(.03f);
        });
    }

    void Awaken(Fx fx, CardNode card)
    {
        var k = Kin.Of(fx);
        var p = Lies(card);
        _greeted[card] = Lands(card) + .2f;
        // Over the card, not on it.
        Rise(Sign.Awaken, p.At + new Vector3(0, 1.15f, 1.1f), k.Main, 1.9f, 1.2f);
        Great(k, card, p, Math.Max(Lands(card), _now + .45f));
    }

    static readonly Color[] KeyInk = [new(1, .28f, .22f), new(1, .84f, .25f), new(.28f, .62f, 1)];
    void Forge(Fx fx)
    {
        var ink = fx.Tint ?? KeyInk[Math.Abs(fx.Amount) % 3];
        var at = Edge(fx.Side) * .52f;
        var k = Kin.Named("holy") with { Main = ink };
        Lay(Sign.Dusk, at, 22, 22, new(0, 0, 0, .45f), 1.4f);
        for (int i = 0, all = Count(46); i < all; i++) { var a = Turned(); Gather(Bit.Star, at + new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * Any(2, 4) + new Vector3(0, 0, Any(0, 1.5f)), High(at, .8f), i % 2 == 0 ? ink : new(1, .9f, .6f), .3f, .45f, 2.4f, 1, .1f); }
        Lay(Sign.Circle, at, 5.4f, ink, 1.5f, 6);
        Rise(Sign.Forge, High(at, 1.2f), ink, 3, 1.5f);
        When(_now + .42f, () =>
        {
            Lay(Sign.Wave, at, 8, ink.A(.8f), .9f);
            Beam(at, 2.6f, 6, ink.A(.75f), .9f);
            Stand(Sign.Flash, High(at, 1.1f), 6, 3.6f, k.Second.A(.8f), .4f);
            for (int i = 0, all = Count(50); i < all; i++) { var a = Turned(); Spark(i % 3 == 0 ? Bit.Star : Bit.Glow, High(at, 1.1f), new Vector3(MathF.Cos(a), MathF.Sin(a), Any(.3f, 1.3f)) * Any(1.5f, 4.2f), i % 2 == 0 ? ink : k.Second, .24f, Any(.6f, 1.2f), -2.2f, 1.4f); }
        });
    }

    // ---- quiet things ----
    void SetDown(CardNode card)
    {
        var lands = Lands(card);
        _greeted[card] = lands + .1f;
        When(lands, () =>
        {
            if (!GodotObject.IsInstanceValid(card)) return;
            var p = Lies(card);
            var ink = Table.Arena.Accent;
            Lay(Sign.Outline, p.At, 2 * p.W + 1.8f, 2 * p.H + 1.8f, ink.A(.8f), .6f);
            for (int i = 0, all = Count(12); i < all; i++) { var (at, way) = p.Rim(); Spark(Bit.Smoke, at, way * Any(.6f, 1.6f) + new Vector3(0, 0, .1f), new(.62f, .60f, .66f, .28f), Any(.45f, .8f), Any(.4f, .7f), .1f, 3, 0); }
            Loose(p, Local.Of(Table.Arena.Data.Id), 8, .6f);
        });
    }

    CardNode? _link;
    void Activate(Fx fx, CardNode card)
    {
        var k = Kin.Of(fx);
        var lands = Lands(card);
        if (card.Flying) _greeted[card] = lands + .1f;
        var x = Lies(card).At.X;
        if (k.Name is "spell" or "trap") Omnigrave.Sound.Play(k.Name, x, .8f, 1, (lands - _now) / Settings.Speed);
        var before = fx.Amount > 1 && _link is not null && GodotObject.IsInstanceValid(_link) && !_link.IsQueuedForDeletion() && _link != card ? _link : null;
        _link = card;
        When(lands, () =>
        {
            if (!GodotObject.IsInstanceValid(card)) return;
            var p = Spot(card);
            Lay(Sign.Circle, p.At, 2.9f, k.Main, 1.05f, k.Points, 0, over: card.Hand ? p.At.Z : -1);
            if (!card.Hand)
            {
                Lay(Sign.Outline, p.At, 2 * p.W + 1.8f, 2 * p.H + 1.8f, k.Second, .55f);
                Curtain(p.At, 1.02f, 1.1f, k.Main.A(.7f), .85f, k.Curtain == 1 ? 1 : 0);
                Lay(Sign.Pool, p.At, 3.2f, k.Main.A(.5f), .7f);
            }
            Veil(card, Gleam.Runs, k.Second, .7f);
            Risen(p, k, 16);
            if (before is not null && GodotObject.IsInstanceValid(before)) Ribbon(1, High(Spot(before).At, .2f), High(p.At, .2f), k.Main, .16f, .5f, .75f);
        });
    }
    // Where a card shows now; a hand card hangs before the eye.
    Place_ Spot(CardNode c) => Lies(c, !c.Hand);

    void Resolve(Fx fx, CardNode? card)
    {
        if (card is null) return;
        var k = Kin.Of(fx);
        When(Lands(card), () =>
        {
            if (!GodotObject.IsInstanceValid(card)) return;
            var p = Spot(card);
            var pile = Table.Layout.Zones.GetValueOrDefault(card.Piece.Zone)?.Pile == true;
            Lay(k.Name == "water" ? Sign.Ripples : Sign.Wave, p.At, pile ? 2.6f : 4.6f, k.Main, .75f, over: card.Hand ? p.At.Z : -1);
            Lay(Sign.Pool, p.At, 3.4f, k.Main.A(.6f), .55f, over: card.Hand ? p.At.Z : -1);
            if (!pile) Veil(card, Gleam.Rim, k.Second, .6f);
            Burst(p, k, pile ? 10 : 24, .85f);
            Beam(p.At, 1.2f, 2.4f, k.Main.A(.45f), .5f);
        });
    }

    static readonly Color Cold = new(.62f, .72f, 1);
    void Negate(CardNode card)
    {
        var p = Spot(card);
        Lay(Sign.Struck, p.At, Math.Max(1.5f, p.Size * 1.25f), new Color(.95f, .32f, .42f).A(.9f), .85f, over: p.At.Z + card.Thick * p.Size + .05f);
        Veil(card, Gleam.Spent, Cold, 1.1f);
        Lay(Sign.Outline, p.At, 2 * p.W + 1.8f, 2 * p.H + 1.8f, Cold, .6f);
        When(_now + .42f, () => { for (int i = 0, all = Count(22); i < all; i++) { var a = Turned(); Spark(i % 2 == 0 ? Bit.Splinter : Bit.Crystal, p.Face() + new Vector3(0, 0, .1f), new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * Any(.8f, 2.6f) + new Vector3(0, 0, Any(.6f, 2)), i % 3 == 0 ? new(1, .5f, .56f) : Cold, Any(.12f, .22f), Any(.45f, .8f), -4.5f, 1.2f, .7f); } });
    }

    // ---- cards that go ----
    static readonly Kin Ember = Kin.Named("fire");
    CardNode? _hit; Vector3 _hitWay; float _hitAt = -99;

    void Destroy(Fx fx, CardNode card, CardNode? to)
    {
        var from = Leaves_(card);
        When(from, () =>
        {
            if (!GodotObject.IsInstanceValid(card)) return;
            var p = Lies(card, false);
            var fought = _hit == card && _now - _hitAt < .5f;
            var way = fought ? _hitWay : default;
            var turn = card.Now.Turn.Inverse() * -way;
            Break(card, Ember.Main, fought ? new(turn.X * .3f, turn.Y * .4f) : new(Any(-.15f, .15f), Any(-.2f, .2f)), way * 1.6f);
            Ghost(card, Ember.Main, from);
            Lay(Sign.Wave, p.At, 3.4f, Ember.Main.A(.8f), .5f);
            Lay(Sign.Cracks, p.At, 2.7f, Ember.Main.A(.85f), 1.1f);
            Lay(Sign.Pool, p.At, 3.4f, Ember.Main.A(.75f), .45f);
            Stand(Sign.Flash, High(p.At, .25f), 2.8f, 1.8f, Ember.Second.A(.6f), .28f);
            for (int i = 0, all = Count(34); i < all; i++) Spark(i % 4 == 3 ? Bit.Smoke : Bit.Glow, p.Face(), new Vector3(Any(-1.3f, 1.3f), Any(-1.3f, 1.3f), Any(.6f, 2.8f)) + way * 1.4f, i % 4 == 3 ? new(.16f, .12f, .13f, .45f) : i % 2 == 0 ? Ember.Main : Ember.Second, i % 4 == 3 ? Any(.6f, 1) : Any(.1f, .22f), Any(.6f, 1.3f), i % 4 == 3 ? .7f : .9f, 1.8f, i % 4 == 3 ? 0 : 1);
            if (to is not null) Stream(p, Lies(to).At, Ember.Main, Bit.Glow, 8);
        });
        _greeted[card] = Lands(card) + .1f;
    }

    /// <summary>Lights that go along with a card on its way.</summary>
    void Stream(Place_ p, Vector3 to, Color tint, Bit bit, float n)
    {
        for (int i = 0, all = Count(n); i < all; i++) Send(bit, p.Face(), High(to, .12f), tint, Any(.12f, .22f), Any(.45f, .7f), Any(.4f, 1.1f), Any(.4f, 1.6f), Any(0, .16f));
    }

    void Banish(Fx fx, CardNode card, CardNode? to)
    {
        var k = Kin.Named("dark");
        var from = Leaves_(card);
        When(from, () =>
        {
            if (!GodotObject.IsInstanceValid(card)) return;
            var p = Lies(card, false);
            Lay(Sign.Hole, p.At, 2.9f, k.Main, .8f);
            Swallow(card, k.Main);
            Ghost(card, k.Main, from);
            for (int i = 0, all = Count(26); i < all; i++) { var a = Turned(); Gather(i % 3 == 0 ? Bit.Star : Bit.Glow, p.At + new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * Any(1, 1.9f) + new Vector3(0, 0, Any(.05f, .7f)), High(p.At, .05f), i % 2 == 0 ? k.Main : k.Second, Any(.14f, .26f), Any(.4f, .75f), Any(2.5f, 4), 1, .15f, Any(0, .2f)); }
            if (to is not null) { var t = Lies(to).At; Ribbon(2, High(p.At, .15f), High(t, .1f), k.Main, .3f, .5f, .6f); When(Lands(card), () => { Lay(Sign.Wave, t, 2.2f, k.Main, .5f); }); }
        });
        _greeted[card] = Lands(card) + .1f;
    }

    void Send(Fx fx, CardNode card, CardNode? to)
    {
        var k = fx.Kind is "return" or "bounce" ? Kin.Named("wind") : Kin.Named("void");
        When(Leaves_(card), () =>
        {
            if (!GodotObject.IsInstanceValid(card)) return;
            var p = Lies(card, false);
            Lay(Sign.Outline, p.At, 2 * p.W + 1.8f, 2 * p.H + 1.8f, k.Main.A(.6f), .5f);
            if (to is not null) Stream(p, Lies(to).At, k.Main, fx.Kind is "return" or "bounce" ? Bit.Streak : Bit.Glow, 7);
        });
    }

    // ---- fights ----
    sealed class Arrow { public required CardNode From; public CardNode? To; public required Color Tint; public int Place; public float Since; public Vector3 A, B; public bool Seen; }
    readonly List<Arrow> _arrows = [];
    readonly Dictionary<CardNode, Kin> _fighters = [];

    Vector3 Aim(CardNode from, CardNode? to) => to is not null ? Lies(to).At : new(Lies(from).At.X * .4f, from.Piece.Side * 4.1f, 0);

    void Attack(Fx fx, CardNode? card, CardNode? to)
    {
        if (card is null) return;
        var k = Kin.Of(fx, "hurt");
        _fighters.Clear();
        _fighters[card] = k;
        _arrows.RemoveAll(a => { Fade(a); return true; });
        var p = Lies(card);
        Lay(Sign.Outline, p.At, 2 * p.W + 1.8f, 2 * p.H + 1.8f, k.Main, .5f);
        Lay(Sign.Pool, p.At, 3, k.Main.A(.6f), .5f);
        Veil(card, Gleam.Runs, k.Second, .45f);
        Risen(p, k, 10);
        if (table.Striking) return;
        var tint = new Color(1, .30f, .20f);
        var (a, b) = Reach(card, to);
        _arrows.Add(new() { From = card, To = to, Tint = tint, Since = _now, A = a, B = b, Place = Ribbon(0, a, b, tint.A(.95f), .36f, .55f, 60) });
        if (to is not null) { var t = Lies(to); Lay(Sign.Outline, t.At, 2 * t.W + 1.8f, 2 * t.H + 1.8f, tint, .6f, -1, .2f); }
        else Lay(Sign.Pool, Aim(card, null), 4, 2.2f, tint.A(.6f), .6f, -1, .2f);
    }

    // From the attacker's front edge to a little before the middle of what it goes for.
    (Vector3, Vector3) Reach(CardNode from, CardNode? to)
    {
        var a = Lies(from); var b = Aim(from, to);
        var way = (b - a.At) with { Z = 0 };
        var far = Math.Max(.1f, way.Length()); way /= far;
        return (High(a.At + way * Math.Min(a.Size * .32f, far * .3f), .12f), High(b - way * (to is null ? 0 : Lies(to).Size * .18f), .10f));
    }

    /// <summary>An arrow stays while the attack waits for an answer.</summary>
    void Arrows()
    {
        for (var i = _arrows.Count - 1; i >= 0; i--)
        {
            var a = _arrows[i];
            var valid = GodotObject.IsInstanceValid(a.From) && !a.From.IsQueuedForDeletion() && (a.To is null || GodotObject.IsInstanceValid(a.To) && !a.To.IsQueuedForDeletion());
            if (valid && a.From.Piece.Attacking) { a.Seen = true; continue; }
            // Boards may tell of the attack a moment before they mark it.
            if (valid && !a.Seen && _now - a.Since < .5f) continue;
            Fade(a);
            _arrows.RemoveAt(i);
        }
    }
    void Fade(Arrow a)
    {
        var t = Math.Max(.02f, _now - a.Since);
        // Half its life is over at once, the rest fades. It keeps its birth, so it is still fully drawn.
        _ribbons!.Set(a.Place, a.B - a.A, new(.55f, 0, .36f), Vector3.Back, a.A, a.Tint, a.Since, Math.Min(t * 2, t + .25f), 0, 0);
    }

    void Struck(CardNode from, CardNode? to, Vector3 way)
    {
        foreach (var a in _arrows) Fade(a);
        _arrows.Clear();
        var k = _fighters.GetValueOrDefault(from) ?? Kin.Named("hurt");
        var at = to is not null ? Lies(to, false).At : Lies(from, false).At + way * .4f;
        (_hit, _hitWay, _hitAt) = (to, way, _now);
        var turn = MathF.Atan2(way.Y, way.X);
        var direct = to is null;
        Lay(Sign.Slash, High(at, 0), 3.4f, 2.1f, k.Main, .42f, -1, 0, turn + 2.2f, .42f);
        if (_made > 0) Lay(Sign.Slash, High(at, 0), 3, 1.7f, k.Second.A(.9f), .38f, -1, .06f, turn + .95f, .46f);
        Stand(Sign.Flash, High(at, .45f), direct ? 5.5f : 4.2f, direct ? 3.4f : 2.6f, k.Second.A(.9f), .32f);
        Lay(Sign.Wave, at, direct ? 6.5f : 4.6f, k.Main, .6f);
        Lay(Sign.Pool, at, 4.4f, k.Main.A(.8f), .4f);
        if (direct) Lay(Sign.Cracks, at, 4.6f, k.Main, 1.2f);
        if (to is not null) Veil(to, Gleam.Blow, k.Second.A(.8f), .35f);
        var side = new Vector3(-way.Y, way.X, 0);
        for (int i = 0, all = Count(direct ? 60 : 44); i < all; i++)
        {
            var go = way * Any(.6f, 6) + side * Any(-3.2f, 3.2f) + new Vector3(0, 0, Any(.4f, 3.6f));
            var b = i % 5 == 4 ? k.Loose : Bit.Streak;
            Spark(b, High(at, .22f), go, b == Bit.Smoke ? k.Main.Darkened(.5f).A(.5f) : i % 2 == 0 ? k.Main : k.Second, b == Bit.Streak ? Any(.05f, .1f) : Large(b), Any(.3f, .75f), -6, 1.6f, Shine(b), Long(b));
        }
        if (_made > 1) Loose(new(at, .5f, .5f, 1), Local.Of(Table.Arena.Data.Id), 10, 1.4f);
    }

    void Finish(int side)
    {
        var at = Edge(side) * .55f;
        var ink = new Color(1, .30f, .16f);
        var second = new Color(1, .86f, .55f);
        Omnigrave.Sound.Play("finish", 0);
        Lay(Sign.Dusk, at, 24, 24, new(0, 0, 0, .55f), 1.6f);
        When(_now + .28f, () => Rise(Sign.Finish, High(at, 1), ink, 5.2f, 1.25f));
        When(_now + .45f, () =>
        {
            Lay(Sign.Cracks, at, 8.5f, ink, 1.7f);
            Lay(Sign.Wave, at, 12, second, 1);
            Lay(Sign.Wave, at, 7, ink, .8f, -1, .1f);
            Stand(Sign.Flash, High(at, .8f), 10, 5, second, .5f);
            Lens(0, ink, .45f, .8f);
            Table.Shake(.09f);
            for (int i = 0, all = Count(110); i < all; i++) { var a = Turned(); Spark(i % 4 == 0 ? Bit.Splinter : i % 4 == 1 ? Bit.Glow : Bit.Streak, High(at, .3f), new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * Any(1.2f, 7) + new Vector3(0, 0, Any(.6f, 5)), i % 2 == 0 ? ink : second, i % 4 < 2 ? Any(.14f, .26f) : Any(.06f, .11f), Any(.5f, 1.3f), -5, 1.3f, i % 4 == 0 ? .3f : 1, i % 4 > 1 ? .5f : 0); }
        });
    }

    // ---- players ----
    void Damage(Fx fx)
    {
        var e = Edge(fx.Side);
        // Large blows look larger: life runs from about 20 (Force of Will: 4000) to 8000.
        var big = Math.Clamp(MathF.Log10(Math.Max(10, fx.Amount)) / 4, .35f, 1);
        var ink = new Color(1, .17f, .12f);
        var turn = fx.Side >= 0 ? 0 : MathF.PI;
        Lay(Sign.Flames, e + new Vector3(0, fx.Side >= 0 ? .9f : -.9f, 0), Wide * 2, 1.6f + 1.5f * big, ink.A(.6f + .4f * big), .85f, 0, 0, turn);
        Lay(Sign.Wave, e, 4 + 7 * big, ink.A(.45f), .8f);
        for (int i = 0, all = Count(36 * big); i < all; i++) Spark(i % 3 == 0 ? Bit.Splinter : Bit.Glow, e + new Vector3(Any(-Wide, Wide) * .75f, 0, .1f), new Vector3(Any(-.8f, .8f), Any(.4f, 2.2f) * (fx.Side >= 0 ? 1 : -1), Any(.8f, 3)), i % 2 == 0 ? ink : new(1, .6f, .3f), Any(.12f, .24f), Any(.5f, 1.1f), i % 3 == 0 ? -5 : -.5f, 1.4f, i % 3 == 0 ? .3f : 1);
        if (fx.Side > 0) { Lens(0, ink, .16f + .34f * big, .7f); Table.Shake(.02f + .05f * big); }
        else Table.Shake(.015f + .02f * big);
    }

    void Heal(Fx fx)
    {
        var e = Edge(fx.Side);
        var k = Kin.Named("life");
        Lay(Sign.Flames, e + new Vector3(0, fx.Side >= 0 ? 1.1f : -1.1f, 0), Wide * 2, 3, k.Main.A(.75f), 1.2f, 1, 0, fx.Side >= 0 ? 0 : MathF.PI);
        for (int i = 0, all = Count(40); i < all; i++) Spark(i % 3 == 0 ? Bit.Star : Bit.Glow, e + new Vector3(Any(-Wide, Wide) * .8f, Any(0, 1) * (fx.Side >= 0 ? 1 : -1), .05f), new(Any(-.2f, .2f), Any(-.1f, .4f), Any(.5f, 1.9f)), i % 2 == 0 ? k.Main : k.Second, Any(.12f, .3f), Any(.8f, 1.5f), .3f, .9f, 1, 0, Any(0, .35f));
    }

    void Pay(Fx fx)
    {
        var e = Edge(fx.Side);
        var ink = new Color(1, .42f, .28f);
        Lay(Sign.Flames, e + new Vector3(0, fx.Side >= 0 ? .7f : -.7f, 0), Wide * 1.5f, 1.4f, ink.A(.5f), .7f, 0, 0, fx.Side >= 0 ? 0 : MathF.PI);
        for (int i = 0, all = Count(16); i < all; i++) Gather(Bit.Glow, e + new Vector3(Any(-3, 3), 0, .05f), e * .55f + new Vector3(0, 0, .4f), i % 2 == 0 ? ink : new(1, .8f, .5f), Any(.12f, .22f), Any(.45f, .8f), Any(-1, 1), 1, .15f);
    }

    void Draw(Fx fx)
    {
        // The first moment of each draw: the deck gives light, and a trail goes to the hand.
        var deck = Table.Layout.Slots.FirstOrDefault(s => s.Pile && s.Zone.Contains("deck", StringComparison.OrdinalIgnoreCase) && !s.Zone.Contains("stone", StringComparison.OrdinalIgnoreCase) && (s.Side == fx.Side || s.Side == 0));
        if (deck is null) return;
        var at = new Vector3(deck.X, deck.Y, .3f);
        var ink = Table.Arena.Accent;
        Lay(Sign.Outline, at, deck.W + 1.8f, deck.H + 1.8f, ink.A(.8f), .55f);
        for (int n = 0, all = Math.Min(3, Math.Max(1, fx.Amount)); n < all; n++) Ribbon(2, at, Edge(fx.Side) * 1.08f + new Vector3(at.X * .15f + n * .5f, 0, .9f), ink.A(.75f), .22f, .7f, .55f, n * .11f);
        for (int i = 0, all = Count(9); i < all; i++) Spark(Bit.Star, at + new Vector3(Any(-.4f, .4f), Any(-.6f, .6f), 0), new(Any(-.6f, .6f), Any(-.6f, .6f), Any(.5f, 1.6f)), ink, Any(.14f, .28f), Any(.4f, .8f), -.8f, 1.5f);
    }

    void Turn(int side)
    {
        var ink = side >= 0 ? Table.Arena.Accent : new Color(1, .45f, .36f);
        // The light goes over to whose turn it is.
        Lay(Sign.Sweep, default, 17.6f, 11.6f, ink.A(.55f), 1.05f, side >= 0 ? 2 : 1);
        var e = Edge(side);
        for (int i = 0, all = Count(20); i < all; i++) Spark(Bit.Star, e + new Vector3(Any(-Wide, Wide) * .9f, 0, .05f), new(0, 0, Any(.3f, 1.1f)), ink, Any(.12f, .26f), Any(.6f, 1.1f), .1f, 1, 1, 0, .55f + Any(0, .3f));
    }

    void End(bool won)
    {
        if (won)
        {
            var gold = new Color(1, .80f, .36f);
            Lens(1, gold, .38f, 2.6f);
            Lay(Sign.Rays, default, 17, 12, gold.A(.24f), 2.6f, -1, 0, 0);
            for (var wave = 0; wave < 3; wave++)
                foreach (var x in new[] { -1, 1 })
                    for (int i = 0, all = Count(34); i < all; i++)
                    {
                        var at = new Vector3(x * Wide * .92f, Any(-3.2f, 3.2f), .1f);
                        var bit = i % 4 == 0 ? Bit.Coin : i % 4 == 1 ? Bit.Petal : Bit.Star;
                        Spark(bit, at, new(-x * Any(1.2f, 7.5f), Any(-1.4f, 1.4f), Any(3.5f, 7)), bit == Bit.Petal ? Color.FromHsv(Chance.NextSingle(), .55f, 1) : gold.Lerp(White, Any(0, .6f)), Large(bit) * Any(.7f, 1.1f), Any(1.4f, 2.4f), -4.2f, .8f, Shine(bit), 0, wave * .45f + Any(0, .25f));
                    }
        }
        else
        {
            Lens(2, new(.10f, .09f, .20f), 1.3f, 3.2f);
            for (int i = 0, all = Count(46); i < all; i++) Spark(i % 3 == 0 ? Bit.Smoke : Bit.Glow, new(Any(-Wide, Wide), Any(-4.4f, 4.4f), Any(.5f, 2.2f)), new(Any(-.2f, .2f), Any(-.2f, .2f), Any(-.4f, .1f)), i % 3 == 0 ? new(.18f, .17f, .26f, .4f) : new(.55f, .45f, .75f, .7f), i % 3 == 0 ? Any(.9f, 1.6f) : Any(.08f, .18f), Any(1.4f, 2.6f), -.25f, .6f, i % 3 == 0 ? 0 : 1, 0, Any(0, .6f));
        }
    }

    // ---- strength, shields, marks ----
    void Power(Fx fx, CardNode card, bool up)
    {
        var k = fx.Tint is null && fx.Kin == "" ? Kin.Named(up ? "holy" : "dark") : Kin.Of(fx);
        When(Lands(card), () =>
        {
            if (!GodotObject.IsInstanceValid(card)) return;
            var p = Spot(card);
            Veil(card, up ? Gleam.Up : Gleam.Down, k.Second, .8f);
            Lay(Sign.Pool, p.At, 2.8f, k.Main.A(.6f), .7f);
            Curtain(p.At, .98f, up ? 1.3f : .5f, k.Main.A(.55f), .7f, 0);
            for (int i = 0, all = Count(14); i < all; i++) { var (at, _) = p.Rim(); if (up) Spark(Bit.Glow, at, new(0, 0, Any(.8f, 2.2f)), k.Second, Any(.1f, .2f), Any(.5f, .9f), .3f, 1); else Spark(Bit.Glow, High(at, Any(.7f, 1.3f)), new(0, 0, Any(-1.4f, -.5f)), k.Main, Any(.1f, .2f), Any(.5f, .8f), -.8f, .8f); }
        });
    }

    void Ward(Fx fx, CardNode card)
    {
        var k = fx.Tint is null && fx.Kin == "" ? Kin.Named("water") : Kin.Of(fx);
        var p = Spot(card);
        Lay(Sign.Circle, p.At, 2.7f, k.Main, .9f, 6);
        Curtain(p.At, 1.05f, 1.2f, k.Main, .8f, 0);
        Veil(card, Gleam.Rim, k.Second, .8f);
        Lay(Sign.Outline, p.At, 2 * p.W + 1.8f, 2 * p.H + 1.8f, k.Second, .5f);
    }

    void Point(Fx fx, CardNode card)
    {
        var ink = fx.Tint ?? Table.Arena.Accent;
        When(Lands(card), () =>
        {
            if (!GodotObject.IsInstanceValid(card)) return;
            var p = Spot(card);
            if (!card.Hand) Lay(Sign.Outline, p.At, 2 * p.W + 1.8f, 2 * p.H + 1.8f, ink, .6f);
            Veil(card, Gleam.Runs, ink.Lightened(.3f), .6f);
        });
    }

    // ---- cards on their way ----
    float _trailAt;
    void Trails()
    {
        // At most thirty times a second, whatever the screen does.
        if (_made <= 0 || _now - _trailAt < .033f) return;
        _trailAt = _now;
        var loose = Local.Of(Table.Arena.Data.Id);
        var n = 0;
        foreach (var c in _greeted.Keys)
        {
            if (++n > 8 || !GodotObject.IsInstanceValid(c) || !c.Flying || c.Arc < .5f || _now < At(c.Start) + .05f) continue;
            var l = loose[Chance.Next(loose.Length)];
            Spark(l.Bit, c.Now.At + new Vector3(Any(-.3f, .3f), Any(-.4f, .4f), -.05f), new(Any(-.25f, .25f), Any(-.25f, .25f), 0), l.Color, l.Size * .8f, Any(.35f, .7f), Math.Clamp(l.Pull, -1, 1), 1.5f, l.Light);
        }
    }
}
