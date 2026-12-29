using Godot;

namespace Omnigrave.Tables;

/// <summary>How an arena fights: its colours, the body of its arrow, how a card breaks there (the numbers are the shaders'), what is thrown, and a sound under the blow.</summary>
public sealed record Style(string Name, Color Main, Color Second, Color Arrow, int Line, int Breaks, float Life, Bit Throws, Bit Loose, string Sound)
{
    static Color C(uint rgb) => Color.Color8((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    static readonly Dictionary<string, Style> All = new Style[]
    {
        new("moonwell", C(0xff8fbe), C(0xe6f2ff), C(0xff86b4), 0, 2, 1.35f, Bit.Petal, Bit.Star, "wind"),
        new("cinder", C(0xff5a16), C(0xffc04a), C(0xff5210), 1, 1, 1.15f, Bit.Glow, Bit.Splinter, "fire"),
        new("lanternwick", C(0xffa62e), C(0xffe39a), C(0xffa030), 2, 2, 1.25f, Bit.Star, Bit.Leaf, "resolve"),
        new("pearlwater", C(0x28c8e8), C(0xd6fbff), C(0x34c6ea), 3, 3, 1.05f, Bit.Drop, Bit.Bubble, "water"),
        new("corsair", C(0xff8a30), C(0xffd98a), C(0xf0432e), 4, 0, 1.05f, Bit.Splinter, Bit.Coin, "earth"),
        new("astral", C(0x5aa8ff), C(0xe2d4ff), C(0x5cc4ff), 5, 4, 1f, Bit.Streak, Bit.Star, "void"),
        new("candlemere", C(0xa06cff), C(0xffdf9a), C(0xb07cff), 6, 5, 1.25f, Bit.Page, Bit.Star, "spell"),
        new("badger", C(0xf2a02c), C(0xfff0cc), C(0xf4a22e), 7, 0, 1.05f, Bit.Drop, Bit.Splinter, "impact"),
    }.ToDictionary(s => s.Name);
    public static Style Of(string arena) => All.GetValueOrDefault(arena) ?? All["lanternwick"];
}

/// <summary>
/// Fights in the manner of the arena on this player's own screen: the arrow, what gathers while the attacker draws back, the blow, and how a card
/// is destroyed. Every arena keeps to the same lengths and stays off the cards that have no part in it.
/// </summary>
public partial class Effects
{
    Style Ours => Style.Of(Table.Arena.Data.Id);

    // ---- its own signs (shaders/table/effects/battle.gdshader) ----
    enum Mark { Crescent = 0, Lava = 1, Shot = 3, Lock = 4, Spill = 5, Whirl = 6, Shadow = 8, Burst = 35, Halo = 36 }
    enum Swell { Crown = 0, Roller = 1, Fountain = 2 }
    Pool? _marks, _arms, _swells;
    /// <summary>One that lies on the cloth.</summary>
    void Mark_(Mark kind, Vector3 at, float w, float h, Color tint, float life, float after = 0, float turn = 0, bool above = false)
    {
        _layer = (_layer + 1) % 6;
        float c = MathF.Cos(turn), s = MathF.Sin(turn);
        (above ? _arms! : _marks!).Add(new Vector3(c, s, 0) * w, new Vector3(-s, c, 0) * h, Vector3.Back, new(at.X, at.Y, above ? at.Z : .0046f + _layer * .0006f), tint, _now + after, life, (int)kind, Chance.NextSingle());
    }
    void Mark_(Mark kind, Vector3 at, float size, Color tint, float life, float after = 0, float turn = 0, bool above = false) => Mark_(kind, at, size, size, tint, life, after, turn, above);
    /// <summary>One that stands there or faces the eye.</summary>
    void Arm(Mark kind, Vector3 at, float w, float h, Color tint, float life, float after = 0, float own = -1) =>
        _arms!.Add(new(w, 0, 0), new(0, h, 0), Vector3.Back, at, tint, _now + after, life, (int)kind, own < 0 ? Chance.NextSingle() : own);
    /// <summary>A crescent that swings through the air, tipped out of the table's plane.</summary>
    void Blade(Vector3 at, float size, Color tint, float life, float turn, float tip, float after = 0)
    {
        size *= 1.3f;
        var b = new Basis(Vector3.Back, turn) * new Basis(Vector3.Right, tip);
        _arms!.Add(b.X * size, b.Y * size, b.Z, at, tint, _now + after, life, (int)Mark.Crescent, Chance.NextSingle());
    }
    /// <summary>Water, ale or molten rock that stands up. `x` and `y` are its half widths, `high` its height; a wave rolls along `turn`.</summary>
    void Rise(Swell kind, Vector3 at, float x, float y, float high, Color tint, float life, float after = 0, float turn = 0)
    {
        var b = new Basis(Vector3.Back, turn);
        _swells!.Add(b.X * x, b.Y * y, Vector3.Back * high, High(at, .012f), tint, _now + after, life, (int)kind, Chance.NextSingle());
    }

    // ---- solid things ----
    /// <summary>A solid thing (see <see cref="Shapes"/>) that moves as `where` tells from the seconds since it came. Its shadow is <see cref="Shade"/>.</summary>
    void Prop(string shape, float life, Func<float, Transform3D> where, Color glow, float heat = 1, float after = 0)
    {
        var look = new ShaderMaterial { Shader = Shaders.File("table/effects/solid") };
        look.SetShaderParameter("glow", glow); look.SetShaderParameter("heat", heat); look.SetShaderParameter("moon", shape == "moon" ? 1f : 0f);
        var node = new MeshInstance3D { Mesh = Shapes.Of(shape), MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        var born = _now + after;
        void Each() { node.Visible = _now >= born; node.Transform = where(Math.Max(0, _now - born)); }
        Each();
        Root.AddChild(node);
        _things.Add(new(node, look, born + life, node.QueueFree, Each));
    }
    static Transform3D Posed(Vector3 at, Basis turn, float size) => new(turn.Scaled(Vector3.One * Math.Max(.001f, size)), at);
    /// <summary>1 while it is there, soon 0 when it goes from `from` on.</summary>
    static float Whole(float t, float from, float takes = .14f) { var k = Math.Clamp((t - from) / takes, 0, 1); return 1 - k * k; }
    /// <summary>A shadow gathers on the cloth and the cards until something lands.</summary>
    void Shade(Vector3 at, float size, float lands) => Mark_(Mark.Shadow, High(at, .13f), size, White, lands / .42f, 0, 0, above: true);

    // ---- fire and fireworks, made of many ----
    /// <summary>A ball of fire that rolls outward and turns into smoke.</summary>
    void Blaze(Vector3 at, float size, Color tint, float n, float after = 0, float up = 1.6f)
    {
        for (int i = 0, all = Math.Max(5, Count(n)); i < all; i++)
        {
            float a = Turned(), r = MathF.Sqrt(Chance.NextSingle());
            var way = new Vector3(MathF.Cos(a) * r, MathF.Sin(a) * r, Any(.1f, 1) * (1.2f - r));
            Spark(Bit.Fire, High(at, .22f * size) + way * .22f * size, new Vector3(way.X * 2.6f, way.Y * 2.6f, way.Z * up * 1.7f) * size, tint, Any(.85f, 1.35f) * size, Any(.55f, 1), .5f, 2.8f, 0, 0, after + Any(0, .07f));
        }
    }

    /// <summary>A firework that opens like a ball, all round, and crackles.</summary>
    void Firework(Vector3 at, float size, Color one, Color two, float after = 0)
    {
        for (int i = 0, all = Count(60); i < all; i++)
        {
            // Spread evenly over a ball.
            float z = 1 - 2 * (i + .5f) / all, a = i * 2.39996f, r = MathF.Sqrt(1 - z * z);
            var way = new Vector3(MathF.Cos(a) * r, MathF.Sin(a) * r, z) * size * Any(.88f, 1.05f);
            var tint = i % 3 == 0 ? two : one; var life = Any(.75f, 1.05f);
            Spark(Bit.Streak, at, way * 3.4f, tint, .13f, life, -1.5f, 2.9f, 1, .9f, after);
            Spark(Bit.Glow, at, way * 3.4f, tint.Lightened(.35f), .27f, life, -1.5f, 2.9f, 1, 0, after);
            if (i % 2 == 0) Spark(Bit.Star, at + way * 1.02f, way * .2f, White, Any(.16f, .28f), Any(.14f, .3f), -1, 2, 1, 0, after + Any(.38f, .62f));
        }
        Stand(Sign.Flash, at, 2.6f * size, 2 * size, one.Lightened(.4f), .22f, after);
    }

    /// <summary>Lightning from one place to several round another.</summary>
    void Bolts(Vector3 from, Vector3 to, float wide, Color one, Color two, int n)
    {
        for (var i = 0; i < n; i++)
        {
            var a = MathF.Tau * (i + Any(0, .7f)) / n;
            var end = to + new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * wide * Any(.65f, 1.1f);
            Ribbon(1, from, High(end, .08f), i % 2 == 0 ? one : two, .36f, Any(.1f, .5f), Any(.45f, .65f), i * .025f);
            Lay(Sign.Pool, end, .9f, one, .4f, -1, .08f + i * .025f);
        }
    }

    // ---- sparks by the handful ----
    /// <summary>Thrown out from a place in all directions, a share of them along `way`.</summary>
    void Fling(Bit b, Vector3 at, Vector3 way, float n, Color one, Color two, float speed, float up, float pull, float life = 1, float size = 1, float after = 0, float light = -1)
    {
        for (int i = 0, all = Count(n); i < all; i++)
        {
            var a = Turned();
            var go = new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * Any(.25f, 1) * speed + way * Any(0, .7f) * speed + new Vector3(0, 0, Any(.25f, 1) * up);
            Spark(b, at + new Vector3(Any(-.2f, .2f), Any(-.2f, .2f), .1f), go, i % 2 == 0 ? one : two, Large(b) * Any(.7f, 1.3f) * size, Any(.55f, 1.1f) * life, pull, b is Bit.Petal or Bit.Leaf or Bit.Page or Bit.Smoke ? 2.2f : 1.4f, light < 0 ? Shine(b) : light, Long(b), after);
        }
    }

    static readonly Color Soot = new(.13f, .12f, .13f, .5f), Wood = new(.62f, .36f, .16f), Gold = new(1, .80f, .32f), Autumn = new(.80f, .33f, .14f), Red = new(1, .36f, .28f), Green = new(.42f, .92f, .68f), Violet = new(.72f, .52f, 1), Foam = new(1, .95f, .82f), Paper = new(.97f, .90f, .72f);

    // ---- an attack is declared ----
    sealed class Arrow { public required CardNode From; public CardNode? To; public required Color Tint; public int Place, Line; public float Since; public Vector3 A, B; public bool Seen; }
    readonly List<Arrow> _arrows = [];
    readonly Dictionary<CardNode, Kin> _fighters = [];

    Vector3 Aim(CardNode from, CardNode? to) => to is not null ? Lies(to).At : new(Lies(from).At.X * .4f, from.Piece.Side * 4.1f, 0);

    void Attack(Fx fx, CardNode? card, CardNode? to)
    {
        if (card is null) return;
        var (s, k) = (Ours, Kin.Of(fx, "hurt"));
        _fighters.Clear();
        _fighters[card] = k;
        _arrows.RemoveAll(a => { Fade(a); return true; });
        var p = Lies(card);
        Lay(Sign.Outline, p.At, 2 * p.W + 1.8f, 2 * p.H + 1.8f, s.Main, .5f);
        Lay(Sign.Pool, p.At, 3, s.Main.A(.6f), .5f);
        Veil(card, Gleam.Runs, s.Second, .45f);
        Loose(p, Local.Of(s.Name), 10, .8f);
        if (Table.Striking) return;
        var (a, b) = Reach(card, to);
        _arrows.Add(new() { From = card, To = to, Tint = s.Arrow, Line = 10 + s.Line, Since = _now, A = a, B = b, Place = Ribbon(10 + s.Line, a, b, s.Arrow.A(.95f), .36f, .55f, 60) });
        var aim = Aim(card, to);
        if (s.Name == "astral") Mark_(Mark.Lock, High(aim, to is null ? .1f : Lies(to).At.Z + .12f), to is null ? 3 : Lies(to).Size * 1.75f, s.Arrow, 1.1f, .15f, 0, above: true);
        if (to is not null) { var t = Lies(to); Lay(Sign.Outline, t.At, 2 * t.W + 1.8f, 2 * t.H + 1.8f, s.Arrow, .6f, -1, .2f); }
        else Lay(Sign.Pool, aim, 4, 2.2f, s.Arrow.A(.6f), .6f, -1, .2f);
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
        _ribbons!.Set(a.Place, a.B - a.A, new(.55f, 0, .36f), Vector3.Back, a.A, a.Tint, a.Since, Math.Min(t * 2, t + .25f), a.Line, 0);
    }

    // ---- the attacker draws back ----
    /// <summary>An attacker sets out; it touches after <see cref="TableView.StrikeTime"/>. What the arena throws itself arrives with it.</summary>
    public void Windup(CardNode from, CardNode? to, Vector3 way, float far)
    {
        if (!On) return;
        Wake();
        const float lands = TableView.StrikeTime / 1000;
        var s = Ours;
        var a = Lies(from, false).At - from.Push; var b = to is not null ? Lies(to, false).At : a + way * far;
        var face = High(b, .5f);
        var direct = to is null;
        var turn = MathF.Atan2(way.Y, way.X);
        var spin = Any(-.4f, .4f);
        switch (s.Name)
        {
            case "moonwell":
                var moon = b + new Vector3(0, 1.5f, 0);
                Arm(Mark.Halo, High(moon, 1.5f), 3.6f, 3.6f, s.Second.A(.35f), .95f);
                Prop("moon", .95f, t => Posed(High(moon, -.8f + 2.4f * Eased(t / .34f)), new(Vector3.Back, .5f + t * .5f), .72f * Whole(t, .68f, .26f)), s.Second);
                for (int i = 0, all = Count(12); i < all; i++) Send(Bit.Petal, a + new Vector3(Any(-.6f, .6f), Any(-.6f, .6f), .2f), face, s.Main, Any(.2f, .3f), Any(.28f, .42f), Any(.3f, 1), Any(-3, 3), 0, 0);
                break;
            case "cinder":
                // It swings round the end of its shaft, lands on the beat, springs back a little and is gone.
                var size = direct ? 1.25f : .92f;
                var stands = new Basis(Vector3.Back, .62f + spin * .5f);
                Shade(b, 2.7f * size, lands);
                Prop("hammer", lands + .42f, t =>
                {
                    float k = Math.Clamp(t / lands, 0, 1), after = t - lands, up = 1.75f * (1 - k * k * k) + (after > 0 ? .16f * MathF.Sin(MathF.PI * Math.Min(1, after / .2f)) + 1.2f * MathF.Pow(Math.Max(0, after - .2f) / .22f, 2) : 0);
                    var tip = stands * new Basis(Vector3.Up, up);
                    var end = High(b, .72f * size) + stands * new Vector3(2.2f * size, 0, 0);
                    return Posed(end - tip * new Vector3(2.2f * size, 0, 0), tip, size * Math.Min(1, .55f + t * 6) * Whole(t, lands + .24f, .18f));
                }, s.Main);
                break;
            case "lanternwick":
                for (var i = 0; i < 3; i++) Ribbon(2, High(a + new Vector3((i - 1) * .4f, 0, 0), .2f), High(b + new Vector3((i - 1) * .7f, 0, 0), .9f), i == 1 ? s.Second : s.Main, .16f, 1.1f + .3f * i, lands * 1.3f, i * .03f);
                break;
            case "pearlwater":
                Rise(Swell.Roller, (a + b) / 2 + way * .35f, (b - a).Length() / 2 + 1.1f, direct ? 2 : 1.35f, 1.15f, s.Main, lands * 2, .02f, turn);
                break;
            case "corsair":
                Blaze(a + way * .55f, .55f, s.Main, 7, .02f, .6f);
                Shade(b, 1.5f, lands);
                Prop("ball", lands, t => { var k = t / lands; return Posed(High(a + (b - a) * k, .35f + 1.9f * 4 * k * (1 - k) * .6f), new(Vector3.Right, -t * 14), .24f); }, s.Main);
                break;
            case "astral":
                var sky = High(b + new Vector3(-3.2f, 3.4f, 0), 5.4f);
                Ribbon(2, sky, High(b, .25f), s.Main, .55f, .2f, lands * 1.25f);
                Shade(b, 1.7f, lands);
                Prop("rock", lands, t => { var k = Math.Clamp(t / lands, 0, 1); k = k * k * (3 - 2 * k); return Posed(sky.Lerp(High(b, .25f), k) + new Vector3(0, 0, .2f * 4 * k * (1 - k)), new Basis(new Vector3(.6f, .7f, .2f).Normalized(), t * 16), .30f); }, s.Main, 1.4f);
                break;
            case "candlemere":
                Lay(Sign.Circle, a, 2.9f, s.Main, .75f, 6);
                Arm(Mark.Halo, High(b, 1.35f), 2.6f, 2.6f, s.Main.A(.7f), lands * 2.6f);
                // A book that opens over the target; the spell comes out of it.
                Prop("book", lands + .55f, t => Posed(High(b, 1.5f + .12f * MathF.Sin(t * 5)), new Basis(Vector3.Back, .9f * MathF.Pow(1 - Math.Min(1, t / lands), 2)) * new Basis(Vector3.Right, .62f) * new Basis(Vector3.Up, .16f + .10f * MathF.Sin(t * 7)), (direct ? 1.35f : 1.15f) * Eased(t / lands * 1.2f) * Whole(t, lands + .36f, .18f)), s.Main);
                for (int i = 0, all = Count(16); i < all; i++) Send(i % 3 == 0 ? Bit.Star : Bit.Glow, a + new Vector3(Any(-.8f, .8f), Any(-.8f, .8f), .3f), High(b, 1.5f), i % 2 == 0 ? s.Main : s.Second, Any(.14f, .3f), Any(.24f, .36f), Any(.2f, 1.2f), Any(-2, 2));
                break;
            case "badger":
                if (direct)
                {
                    Shade(b, 2.4f, lands);
                    Prop("keg", lands, t => { var k = t / lands; return Posed(High(a + (b - a) * k, .5f + 1.5f * 4 * k * (1 - k) * .5f), new Basis(Vector3.Back, turn + MathF.PI / 2) * new Basis(Vector3.Right, -t * 13) * new Basis(Vector3.Up, MathF.PI / 2), .85f); }, s.Second, .3f);
                    break;
                }
                Shade(b, 2.6f, lands);
                foreach (var side in new[] { -1f, 1f })
                    Prop("tankard", lands + .40f, t =>
                    {
                        float k = Math.Clamp(t / lands, 0, 1), after = Math.Max(0, t - lands), gap = Mathf.Lerp(1.9f, .46f, k * k) + .32f * MathF.Sin(MathF.PI * Math.Min(1, after / .4f) * .5f);
                        // Tipped back so that one sees its side, leaning in as they meet; the handle is outside.
                        var pose = new Basis(Vector3.Right, -.62f) * new Basis(Vector3.Up, -side * Mathf.Lerp(-.45f, .30f, k * k)) * (side > 0 ? Basis.Identity : new Basis(Vector3.Back, MathF.PI));
                        return Posed(High(b, .75f + .35f * MathF.Sin(MathF.PI * k)) + new Vector3(side * gap, -.35f, 0), pose, .98f * Math.Min(1, .5f + t * 6) * Whole(t, lands + .22f, .18f));
                    }, s.Second, .25f);
                break;
        }
    }
    static float Eased(float k) { k = 1 - Math.Clamp(k, 0, 1); return 1 - k * k * k; }

    // ---- the blow ----
    CardNode? _hit; Vector3 _hitWay; float _hitAt = -99;

    void Struck(CardNode from, CardNode? to, Vector3 way)
    {
        foreach (var a in _arrows) Fade(a);
        _arrows.Clear();
        var s = Ours;
        var k = _fighters.GetValueOrDefault(from) ?? Kin.Named("hurt");
        var at = to is not null ? Lies(to, false).At : Lies(from, false).At + way * .4f;
        (_hit, _hitWay, _hitAt) = (to, way, _now);
        Omnigrave.Sound.Play(s.Sound, at.X, .55f);
        Blow(s, at, way, to is null ? 1.45f : 1);
        if (to is not null) Veil(to, Gleam.Blow, s.Second.A(.8f), .35f);
        // A touch of what the attacker itself is.
        var side = new Vector3(-way.Y, way.X, 0);
        for (int i = 0, all = Count(16); i < all; i++)
            Spark(Bit.Streak, High(at, .22f), way * Any(.6f, 6) + side * Any(-3.2f, 3.2f) + new Vector3(0, 0, Any(.4f, 3.6f)), i % 2 == 0 ? k.Main : k.Second, Any(.05f, .1f), Any(.3f, .7f), -6, 1.6f, 1, .55f);
    }

    /// <summary>Where a blow falls. `big` 1 on a card, more on a player.</summary>
    void Blow(Style s, Vector3 at, Vector3 way, float big)
    {
        var turn = MathF.Atan2(way.Y, way.X);
        var face = High(at, .45f);
        var direct = big > 1.2f;
        Lay(Sign.Pool, at, 4.4f * big, s.Main.A(.75f), .4f);
        switch (s.Name)
        {
            case "moonwell":
                Blade(High(at, .95f * big), 3.7f * big, s.Second, .55f, turn - .35f, .48f);
                Blade(High(at, .95f * big), 3.1f * big, s.Main, .5f, turn + 2.6f, -.55f, .07f);
                Lay(Sign.Ripples, at, 5 * big, s.Second.A(.8f), .9f);
                if (direct) Mark_(Mark.Whirl, at, 5.4f, s.Main.A(.5f), 1);
                Fling(Bit.Petal, at, way, 34 * big, s.Main, new(1, .85f, .91f), 3.4f, 2.6f, -.7f, 1.25f);
                Fling(Bit.Star, at, default, 8, s.Second, White, 2, 2, -.4f);
                break;
            case "cinder":
                Mark_(Mark.Lava, at, 4 * big, s.Main, 1.35f);
                Lay(Sign.Wave, at, 4.8f * big, s.Main, .55f);
                Rise(Swell.Fountain, at, 1.5f * big, 1.5f * big, 1.7f * big, s.Main, .75f);
                Blaze(at, .8f * big, s.Main, 9);
                for (var i = 0; i < 5; i++) Chunk(at, big);
                Fling(Bit.Glow, at, way * .4f, 40 * big, s.Main, s.Second, 2.8f, 5, -6, .95f, .75f);
                Fling(Bit.Splinter, at, default, 14 * big, new(.30f, .20f, .20f), new(.42f, .27f, .24f), 2.6f, 4, -8, .9f, 1.2f, light: 0);
                Fling(Bit.Smoke, at, default, 5, Soot, Soot, .7f, 1.4f, .5f, 1.2f);
                break;
            case "lanternwick":
                Firework(High(at, 1.1f), 1.7f * big, s.Second, s.Main);
                Firework(High(at + new Vector3(-1.1f, .5f, 0) * big, 1.5f), 1.2f * big, Red, s.Second, .10f);
                Firework(High(at + new Vector3(1.15f, .2f, 0) * big, 1.7f), 1.25f * big, Green, Violet, .18f);
                Lay(Sign.Wave, at, 4.4f * big, s.Second, .5f);
                Fling(Bit.Leaf, at, way, 18 * big, new(.93f, .64f, .24f), Autumn, 3, 2.4f, -.8f, 1.2f);
                Fling(Bit.Star, at, default, 12 * big, s.Second, s.Main, 3, 3, -2, .9f, .8f);
                break;
            case "pearlwater":
                Rise(Swell.Crown, at, 1.75f * big, 1.75f * big, 1.45f * big, s.Main, .72f);
                Lay(Sign.Ripples, at, 5.6f * big, s.Main, 1);
                Rise(Swell.Crown, at, 1.1f * big, 1.1f * big, 2.2f * big, s.Main.Lightened(.2f), .6f, .05f);
                Fling(Bit.Drop, at, way * .5f, 44 * big, s.Second, new(.45f, .88f, 1), 2.8f, 4.6f, -8, .85f, 1.1f);
                Fling(Bit.Bubble, at, default, 14 * big, s.Second, s.Main, 1.7f, 1.5f, 1.1f, 1.3f);
                break;
            case "corsair":
                Mark_(Mark.Shot, at, 3.7f * big, s.Main, 1.3f);
                Blaze(at, big, s.Main, 20);
                Stand(Sign.Flash, face, 4.4f * big, 2.8f * big, s.Second, .26f);
                Lay(Sign.Wave, at, 4.8f * big, s.Second.A(.7f), .5f);
                if (direct)
                    foreach (var (x, wait) in new[] { (-1.9f, .12f), (1.8f, .22f) })
                    {
                        var beside = at + new Vector3(x, x * .1f, 0);
                        Mark_(Mark.Shot, beside, 2.6f, s.Main, 1.1f, wait); Blaze(beside, .8f, s.Main, 11, wait);
                    }
                Fling(Bit.Splinter, at, way * .6f, 28 * big, Wood, Wood.Lightened(.25f), 3.6f, 4, -7, .95f, 1.35f, light: 0);
                Fling(Bit.Coin, at, default, 9 * big, Gold, Gold.Lightened(.3f), 2.4f, 4.6f, -7, 1.1f);
                Fling(Bit.Streak, at, default, 12, s.Main, s.Second, 5, 3, -5, .6f);
                break;
            case "astral":
                Arm(Mark.Burst, High(at, .35f), 4.8f * big, 4.8f * big, s.Main, .75f);
                Lay(Sign.Wave, at, 5.4f * big, s.Main, .6f);
                Lay(Sign.Cracks, at, 3.1f * big, s.Main, .95f);
                if (direct)
                    for (var i = 0; i < 4; i++)
                    {
                        var on = at + new Vector3(-2.7f + 1.8f * i, Any(-.5f, .7f), 0); var wait = .06f + .09f * i;
                        Ribbon(2, High(on + new Vector3(-2.4f, 2.6f, 0), 4), High(on, .15f), i % 2 == 0 ? s.Second : s.Main, .3f, .2f, .34f, wait);
                        Lay(Sign.Wave, on, 2.4f, s.Main, .5f, -1, wait + .28f); Arm(Mark.Burst, High(on, .25f), 1.9f, 1.9f, s.Main, .5f, wait + .27f);
                    }
                Fling(Bit.Star, at, default, 22 * big, s.Second, s.Main, 3.4f, 2.4f, -.3f, 1.1f);
                Fling(Bit.Streak, at, way * .4f, 26 * big, s.Main, s.Second, 5.4f, 3, -2, .7f);
                break;
            case "candlemere":
                Lay(Sign.Circle, at, 3.7f * big, s.Main, .85f, 6);
                Bolts(High(at, 1.5f), at, 1.35f * big, s.Main, s.Second, direct ? 8 : 6);
                Arm(Mark.Halo, High(at, 1.5f), 2.4f, 2.4f, s.Main, .4f);
                Lay(Sign.Wave, at, 4.6f * big, s.Second.A(.8f), .55f);
                if (direct) Lay(Sign.Circle, at, 7.4f, s.Second.A(.8f), 1, 8);
                Fling(Bit.Star, at, way * .4f, 26 * big, s.Main, s.Second, 3.4f, 2.8f, -.4f, 1.1f);
                Fling(Bit.Page, at, way * .3f, 7 * big, Paper, Paper.Darkened(.12f), 2.4f, 2.8f, -.9f, 1.4f);
                break;
            case "badger":
                Mark_(Mark.Spill, at, 3.7f * big, s.Main.A(.9f), 1.25f);
                Rise(Swell.Crown, at, 1.35f * big, 1.35f * big, 1.1f * big, s.Main, .62f);
                Lay(Sign.Wave, at, 4.6f * big, s.Second.A(.75f), .5f);
                Stand(Sign.Flash, High(at, .7f), 3.4f * big, 2.2f * big, s.Second.A(.8f), .24f);
                Fling(Bit.Drop, at, way * .4f, 36 * big, s.Main, new(1, .78f, .40f), 2.9f, 4.4f, -8, .9f, 1.15f);
                Fling(Bit.Bubble, at, default, 22 * big, Foam, White, 2.1f, 2.6f, -1.4f, 1.1f, .95f);
                if (direct) Fling(Bit.Splinter, at, default, 20, Wood, Wood.Darkened(.2f), 3.4f, 4, -7, .95f, 1.5f, light: 0);
                break;
        }
        // Low draws few signs, so there a plain ring helps the eye.
        if (_made == 0) Lay(Sign.Wave, at, 4.6f * big, s.Main, .55f);
    }

    /// <summary>Life is lost: the arena itself breaks over that player's edge of the table. `inward` 1 from the own side, -1 from the other.</summary>
    void Surge(Style s, Vector3 e, float inward, float big)
    {
        var way = new Vector3(0, inward, 0);
        var turn = inward * MathF.PI / 2;
        Vector3 Along(float x, float y = 0) => e + new Vector3(x * Wide * .9f, y * inward, 0);
        Lay(Sign.Wave, e, 4 + 6 * big, s.Main.A(.4f), .8f);
        // Spread along the edge from its middle outward: place -1 to 1, and when.
        IEnumerable<(float X, float After)> Row(int n) => Enumerable.Range(0, n).Select(i => (n == 1 ? 0 : -1 + 2f * i / (n - 1), .16f * Math.Abs(-1 + 2f * i / Math.Max(1, n - 1)) + Any(0, .04f)));
        var many = _made < 2 ? 5 : 7;
        switch (s.Name)
        {
            case "moonwell":
                foreach (var (x, after) in Row(5)) { Lay(Sign.Ripples, Along(x, .4f), 3.2f + big, s.Second.A(.7f), 1, -1, after); Curtain(Along(x, .3f), .9f, 1 + 1.2f * big, s.Main.A(.55f), .9f, 0, after); }
                Blade(High(Along(-.55f, .5f), .9f), 3.4f, s.Second, .6f, turn - .5f, .5f); Blade(High(Along(.55f, .5f), .9f), 3.4f, s.Main, .6f, turn + .5f, -.5f, .08f);
                foreach (var (x, _) in Row(5)) Fling(Bit.Petal, Along(x), way * .7f, 20 * big, s.Main, new(1, .85f, .91f), 2.2f, 2.6f, -.6f, 1.4f);
                break;
            case "cinder":
                foreach (var (x, after) in Row(many))
                {
                    var f = Any(.75f, 1.15f);
                    Mark_(Mark.Lava, Along(x, .3f), 3 * f, s.Main, 1.3f, after); Rise(Swell.Fountain, Along(x, .3f), 1.1f * f, 1.1f * f, (.8f + 1.1f * big) * f, s.Main, .8f, after);
                    if (_made > 1 || Math.Abs(x) < .4f) Blaze(Along(x, .3f), .5f + .3f * big, s.Main, 4, after);
                }
                Fling(Bit.Glow, Along(0), way * .6f, 34 * big, s.Main, s.Second, 5, 4.5f, -5, 1.1f);
                break;
            case "lanternwick":
                foreach (var (x, after) in Row(5)) { var y = Any(.3f, .9f); Firework(High(Along(x, y), 1 + y), .8f + .5f * big, Math.Abs(x) > .7f ? Red : x == 0 ? s.Second : x < 0 ? Green : Violet, s.Main, after * 1.6f); }
                Mark_(Mark.Whirl, Along(0, .4f), 5, s.Main.A(.5f), 1);
                foreach (var (x, _) in Row(3)) Fling(Bit.Leaf, Along(x), way * .6f, 12 * big, new(.93f, .64f, .24f), Autumn, 3, 2.6f, -.7f, 1.3f);
                break;
            case "pearlwater":
                Rise(Swell.Roller, Along(0, .9f), 1.7f, Wide * 1.05f, .9f + .9f * big, s.Main, 1.05f, 0, turn);
                foreach (var (x, _) in Row(3)) { Fling(Bit.Drop, Along(x), way, 14 * big, s.Main, White, 3, 4, -6, .9f); Fling(Bit.Bubble, Along(x), way * .4f, 5, s.Second, White, 2, 1.4f, .3f, 1.4f); }
                break;
            case "corsair":
                // A broadside, gun after gun.
                foreach (var (x, _) in Row(many)) { var after = (x + 1) * .16f; Mark_(Mark.Shot, Along(x, .3f), 2.2f, s.Main, 1, after); Blaze(Along(x, .3f), .55f + .35f * big, s.Main, 8, after); }
                foreach (var (x, _) in Row(3)) Fling(Bit.Splinter, Along(x), way * .6f, 9 * big, Wood, Wood.Lightened(.2f), 2.8f, 4, -7, 1, 1.5f, light: 0);
                break;
            case "astral":
                // Lightning from one end of the edge to the other, and small comets that strike it.
                for (var i = 0; i < many - 1; i++) { float p = -1 + 2f * i / (many - 1), q = -1 + 2f * (i + 1) / (many - 1); for (var k = 0; k < 2; k++) Ribbon(1, High(Along(p, .3f), .2f), High(Along(q, .3f), .2f), k == 0 ? s.Main : s.Second, .34f, Any(.1f, .6f), .6f, .05f * i + .12f * k); }
                foreach (var (x, after) in Row(3)) { var to = High(Along(x * .8f, .4f), .1f); Ribbon(2, to + new Vector3(-1.6f, 1.5f * inward, 4), to, x == 0 ? s.Second : s.Main, .3f, .1f, .42f, after); Lay(Sign.Wave, to, 2.8f, s.Main, .5f, -1, after + .3f); Lay(Sign.Pool, to, 2.6f, s.Main.A(.8f), .5f, -1, after + .3f); }
                foreach (var (x, _) in Row(3)) Fling(Bit.Star, Along(x), way * .5f, 9 * big, s.Main, s.Second, 2.6f, 2.8f, -1, 1.1f);
                break;
            case "candlemere":
                foreach (var (x, after) in Row(5)) { Lay(Sign.Circle, Along(x, .4f), 2.2f + .8f * big, x == 0 ? s.Second : s.Main, 1.05f, 6, after); Curtain(Along(x, .4f), .8f, .9f + 1.1f * big, s.Main.A(.8f), .9f, 1, after); }
                foreach (var (x, _) in Row(3)) { Fling(Bit.Page, Along(x), way * .4f, 4 * big, Paper, Paper.Darkened(.12f), 2, 3, -.5f, 1.4f); Fling(Bit.Star, Along(x), way * .5f, 8 * big, s.Second, s.Main, 2.4f, 2.6f, -.4f, 1.2f); }
                break;
            case "badger":
                Rise(Swell.Roller, Along(0, .9f), 1.6f, Wide * 1.05f, .8f + .8f * big, s.Main, 1, 0, turn);
                foreach (var (x, after) in Row(3)) { Mark_(Mark.Spill, Along(x * .8f, .5f), 3.2f, s.Main.A(.85f), 1.3f, .2f + after); Fling(Bit.Bubble, Along(x), way * .6f, 10 * big, Foam, White, 2.6f, 2.4f, -.8f, 1.3f); Fling(Bit.Drop, Along(x), way, 10 * big, s.Main, Foam, 3, 4, -6, .9f); }
                break;
        }
    }

    /// <summary>A piece of rock that is thrown up, turns and falls back.</summary>
    void Chunk(Vector3 at, float big)
    {
        float a = Turned(), far = Any(.9f, 2.1f) * big, high = Any(.9f, 1.9f) * big, takes = Any(.5f, .72f), size = Any(.10f, .19f) * big;
        var (way, axis) = (new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * far, new Vector3(Any(-1, 1), Any(-1, 1), .3f).Normalized());
        Prop("rock", takes + .25f, t => { var k = Math.Min(1, t / takes); return Posed(High(at + way * k, .08f + high * 4 * k * (1 - k)), new(axis, k * 9), size * Whole(t, takes + .08f)); }, Ours.Main);
    }

    // ---- a card is destroyed ----
    void Destroy(Fx fx, CardNode card, CardNode? to)
    {
        var from = Leaves_(card);
        When(from, () =>
        {
            if (!GodotObject.IsInstanceValid(card)) return;
            var s = Ours;
            var p = Lies(card, false);
            var fought = _hit == card && _now - _hitAt < .5f;
            var way = fought ? _hitWay : default;
            var turn = card.Now.Turn.Inverse() * -way;
            Break(card, s, fought ? new(turn.X * .3f, turn.Y * .4f) : new(Any(-.15f, .15f), Any(-.2f, .2f)), way * 1.6f);
            Ghost(card, s.Main, from);
            Lay(Sign.Pool, p.At, 3.4f, s.Main.A(.7f), .45f);
            // After a blow its own signs are still there: then only the card's own end shows.
            Ends(s, p, way, fought ? .55f : 1);
            if (to is not null) Stream(p, Lies(to).At, s.Main, s.Throws is Bit.Petal or Bit.Page or Bit.Star ? s.Throws : Bit.Glow, 8);
        });
        _greeted[card] = Lands(card) + .1f;
    }

    void Ends(Style s, Place_ p, Vector3 way, float much)
    {
        var alone = much > .9f;
        if (alone) Lay(Sign.Wave, p.At, 3.4f, s.Main.A(.8f), .5f);
        switch (s.Name)
        {
            case "moonwell":
                Mark_(Mark.Whirl, p.At, 3.6f, s.Main.A(.75f), 1);
                Fling(Bit.Petal, p.At, way, 26 * much, s.Main, new(1, .85f, .91f), 1.7f, 2.4f, .1f, 1.4f);
                break;
            case "cinder":
                if (alone) Mark_(Mark.Lava, p.At, 2.9f, s.Main, 1.15f);
                for (int i = 0, all = Count(34 * much); i < all; i++) Spark(i % 5 == 4 ? Bit.Smoke : Bit.Glow, p.Face(), new(Any(-.5f, .5f), Any(-.5f, .5f), Any(.6f, 2.6f)), i % 5 == 4 ? Soot : i % 2 == 0 ? s.Main : s.Second, i % 5 == 4 ? Any(.6f, 1) : Any(.09f, .2f), Any(.6f, 1.3f), .9f, 1.5f, i % 5 == 4 ? 0 : 1, 0, Any(0, .4f));
                break;
            case "lanternwick":
                Mark_(Mark.Whirl, p.At, 3.6f, s.Main.A(.7f), 1);
                if (alone) Firework(High(p.At, 1), 1.15f, s.Second, s.Main, .05f);
                Fling(Bit.Leaf, p.At, way, 24 * much, new(.93f, .64f, .24f), Autumn, 1.8f, 2.4f, .1f, 1.35f);
                break;
            case "pearlwater":
                Mark_(Mark.Whirl, p.At, 3.5f, s.Main, 1);
                if (alone) Rise(Swell.Crown, p.At, 1.7f, 1.7f, 1.1f, s.Main, .65f);
                Fling(Bit.Bubble, p.At, default, 26 * much, s.Second, s.Main, 1.3f, 1.6f, 1.3f, 1.3f);
                Fling(Bit.Drop, p.At, default, 14 * much, s.Second, s.Main, 2, 3.4f, -7, .8f);
                break;
            case "corsair":
                if (alone) { Mark_(Mark.Shot, p.At, 3, s.Main, 1.2f); Blaze(p.At, .8f, s.Main, 13); }
                Fling(Bit.Splinter, p.At, way, 22 * much, Wood, Wood.Lightened(.25f), 2.8f, 3.4f, -7, .95f, 1.3f, light: 0);
                Fling(Bit.Coin, p.At, default, 7, Gold, Gold.Lightened(.3f), 1.8f, 4, -7, 1.05f);
                break;
            case "astral":
                Lay(Sign.Hole, p.At, 2.7f, s.Main, .95f);
                for (int i = 0, all = Count(24 * much); i < all; i++) { var a = Turned(); Gather(i % 3 == 0 ? Bit.Star : Bit.Glow, p.At + new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * Any(1, 1.9f) + new Vector3(0, 0, Any(.05f, .8f)), High(p.At, .3f), i % 2 == 0 ? s.Main : s.Second, Any(.13f, .26f), Any(.45f, .8f), Any(2.5f, 4), 1, .15f, Any(0, .15f)); }
                Arm(Mark.Burst, High(p.At, .35f), 2.6f, 2.6f, s.Second.A(.8f), .45f, .82f);
                break;
            case "candlemere":
                Curtain(p.At, .95f, 1.4f, s.Main.A(.7f), .9f, 1);
                if (alone) Lay(Sign.Circle, p.At, 3, s.Main, 1, 6);
                Fling(Bit.Page, p.At, way * .5f, 7, Paper, Paper.Darkened(.12f), 1.3f, 2.8f, .1f, 1.5f);
                Fling(Bit.Star, p.At, default, 16 * much, s.Second, s.Main, 1.4f, 2.2f, .2f, 1.1f, .8f);
                break;
            case "badger":
                if (alone) { Mark_(Mark.Spill, p.At, 3, s.Main, 1.2f); Rise(Swell.Crown, p.At, 1.5f, 1.5f, .9f, s.Main, .6f); }
                Fling(Bit.Splinter, p.At, way, 18 * much, Wood, Wood.Lightened(.2f), 2.6f, 3.4f, -7, .95f, 1.4f, light: 0);
                Fling(Bit.Bubble, p.At, default, 22 * much, Foam, White, 1.6f, 2.4f, -1, 1.2f);
                Fling(Bit.Drop, p.At, default, 14 * much, s.Main, new(1, .78f, .40f), 2, 3.4f, -7, .85f);
                break;
        }
    }
}
