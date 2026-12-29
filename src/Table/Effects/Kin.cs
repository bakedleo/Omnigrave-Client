using Godot;

namespace Omnigrave.Tables;

/// <summary>What a small flying thing looks like: the numbers are the shader's.</summary>
public enum Bit { Glow, Star, Streak, Petal, Leaf, Splinter, Coin, Drop, Bubble, Smoke, Crystal, Page, Ball, Fire }

/// <summary>
/// The nature of a card, seen in its effects: fire throws embers, water rings and drops, wind leaves. A game may name it in <see cref="Fx.Kin"/>;
/// otherwise the tint tells it, so that every game has it for nothing.
/// </summary>
public sealed record Kin(string Name, Color Main, Color Second, Bit Light, Bit Loose, float Pull, int Points, int Curtain, string Sound = "")
{
    static readonly Dictionary<string, Kin> All = new Kin[]
    {
        // name, two colours, what shines, what flies loose, how it is pulled, tips of its star, what stands on its ring, its sound
        new("plain", new(1, .80f, .42f), new(1, .95f, .75f), Bit.Glow, Bit.Star, -.6f, 6, 0),
        new("fire", new(1, .38f, .10f), new(1, .74f, .25f), Bit.Glow, Bit.Splinter, 1.5f, 5, 1, "fire"),
        new("water", new(.20f, .62f, 1), new(.68f, .95f, 1), Bit.Drop, Bit.Bubble, -3.2f, 6, 0, "water"),
        new("wind", new(.32f, .92f, .50f), new(.85f, 1, .78f), Bit.Streak, Bit.Leaf, -.2f, 7, 2, "wind"),
        new("earth", new(.86f, .55f, .24f), new(1, .84f, .50f), Bit.Splinter, Bit.Smoke, -5.5f, 4, 0, "earth"),
        new("light", new(1, .90f, .52f), new(1, 1, .92f), Bit.Star, Bit.Glow, .3f, 8, 0, "light"),
        new("dark", new(.55f, .28f, 1), new(.90f, .55f, 1), Bit.Glow, Bit.Smoke, .5f, 7, 1, "dark"),
        new("holy", new(1, .74f, .22f), new(1, .97f, .80f), Bit.Star, Bit.Streak, .2f, 8, 0, "light"),
        new("spell", new(.14f, .86f, .70f), new(.80f, 1, .95f), Bit.Star, Bit.Glow, .2f, 6, 0),
        new("trap", new(1, .25f, .66f), new(1, .78f, .92f), Bit.Crystal, Bit.Glow, .1f, 3, 0),
        new("void", new(.72f, .76f, .86f), new(1, 1, 1), Bit.Crystal, Bit.Smoke, .1f, 5, 0, "void"),
        new("life", new(.36f, .95f, .58f), new(.92f, 1, .80f), Bit.Glow, Bit.Star, .9f, 6, 0),
        new("hurt", new(1, .16f, .12f), new(1, .62f, .40f), Bit.Streak, Bit.Splinter, -3f, 5, 1),
    }.ToDictionary(k => k.Name);

    public static Kin Named(string name) => All.GetValueOrDefault(name) ?? All["plain"];

    public static Kin Of(Fx fx, string otherwise = "plain")
    {
        if (fx.Kin != "") return All.GetValueOrDefault(fx.Kin) is { } own ? fx.Tint is { } t && fx.Kin == "plain" ? own with { Main = t } : own : fx.Tint is { } c ? Like(c) : All["plain"];
        return fx.Tint is { } tint ? Like(tint) : Named(otherwise);
    }

    /// <summary>The nature a colour stands for; the colour itself stays.</summary>
    public static Kin Like(Color c)
    {
        float h = c.H, s = c.S, v = c.V;
        var name = s < .22f ? v > .85f ? "light" : "void" : h is < .07f or > .96f ? "fire" : h < .105f ? "earth" : h < .18f ? s < .42f ? "light" : s > .6f ? "holy" : "plain" : h < .42f ? "wind" : h < .52f ? "spell" : h < .66f ? "water" : h < .84f ? "dark" : "trap";
        return All[name] with { Main = c.S > .3f ? Color.FromHsv(c.H, Math.Min(1, c.S * 1.15f), 1) : c };
    }
}

/// <summary>What lies about in an arena and flies up when a card comes down.</summary>
static class Local
{
    public readonly record struct Loose(Bit Bit, Color Color, float Light, float Size, float Pull, float Drag);
    static Loose L(Bit b, uint rgb, float light, float size, float pull, float drag) => new(b, Color.Color8((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb), light, size, pull, drag);
    static readonly Dictionary<string, Loose[]> All = new()
    {
        ["moonwell"] = [L(Bit.Petal, 0xf99bc2, 0, .27f, -.45f, 2.1f), L(Bit.Petal, 0xffd8e6, 0, .23f, -.5f, 2), L(Bit.Drop, 0xa4fbf1, .7f, .13f, -5, .7f)],
        ["cinder"] = [L(Bit.Glow, 0xff7d24, 1, .19f, 1.1f, 1.6f), L(Bit.Splinter, 0x64434a, 0, .16f, -6, .5f), L(Bit.Glow, 0xffc650, 1, .14f, -1.4f, 1)],
        ["lanternwick"] = [L(Bit.Leaf, 0xeea33e, 0, .24f, -.6f, 2), L(Bit.Leaf, 0xc65a30, 0, .21f, -.7f, 2), L(Bit.Glow, 0xffd47c, 1, .14f, -2.2f, 1)],
        ["pearlwater"] = [L(Bit.Bubble, 0xcdfbff, .4f, .21f, 1.3f, 1.8f), L(Bit.Bubble, 0x92f0ff, .4f, .15f, 1.6f, 1.6f), L(Bit.Drop, 0x82f4ff, .7f, .13f, -3, 1)],
        ["corsair"] = [L(Bit.Coin, 0xffca50, 0, .18f, -6, .4f), L(Bit.Drop, 0xc9f3f1, .4f, .15f, -5, .6f), L(Bit.Coin, 0xffe18f, 0, .14f, -6, .4f)],
        ["astral"] = [L(Bit.Star, 0xa0c6ff, 1, .28f, .1f, 2), L(Bit.Glow, 0x84c8ff, 1, .17f, .2f, 1.4f), L(Bit.Splinter, 0xd8ab58, .3f, .13f, -.2f, 1)],
        ["candlemere"] = [L(Bit.Star, 0xffd88e, 1, .28f, .1f, 2), L(Bit.Glow, 0xacc4f3, 1, .17f, -.6f, 1.4f), L(Bit.Star, 0xcab2ff, 1, .2f, -.3f, 1.6f)],
        ["badger"] = [L(Bit.Glow, 0xffb150, 1, .17f, 1, 1.6f), L(Bit.Coin, 0xffca50, 0, .17f, -6, .4f), L(Bit.Drop, 0xffd894, .3f, .14f, -5, .6f)],
    };
    public static Loose[] Of(string arena) => All.GetValueOrDefault(arena) ?? All["lanternwick"];
}
