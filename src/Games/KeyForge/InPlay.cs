using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Games.KeyForge;

/// <summary>Cards as they are in a duel: the previewed one, the sorts of a pile, and æmber on its way.</summary>
static class InPlay
{
    /// <summary>Shows a card with what it is right now. `other`: the card that a token creature or a prophecy has on its other side.</summary>
    public static void Show(CardPane pane, TableCard now, Catalog cards, bool other = false)
    {
        var known = cards.Find(other ? now.Back : now.Id);
        if (known is null) return;
        var state = other ? null : now;
        var type = state is { Type.Length: > 0 } ? state.Type : known.Type;
        var houses = state is { Houses.Count: > 0 } ? state.Houses : known.Houses;
        List<Control> col = [Ui.Lines(known.Name, null, 15, 700)];
        col.Add(Ui.Flow(5, [.. houses.SelectMany<string, Control>(h => [Symbols.Icon(h, 17), Ui.Muted(Names.House(h))]), Ui.Muted((known.Gigantic ? "Gigantic " : "") + type)]));
        if (type.Contains("Creature"))
        {
            var (power, armor) = (state?.Power ?? known.Power, state?.Armor ?? known.Armor);
            col.Add(Ui.Text($"Power {power}{(armor > 0 ? $"  ·  Armor {armor}" : "")}", power != known.Power ? Look.Gold : null, 13, 700));
        }
        if (state is not null)
        {
            var states = string.Join(" · ", state.States());
            if (states != "") col.Add(Ui.Lines(states, null, 13, 700));
            if (state.Icons.Count > 0) col.Add(Ui.Row(4, [.. state.Icons.Select(i => Symbols.Icon(i, 17, true))]));
            foreach (var (name, n) in state.Collected) col.Add(Ui.Text($"{Names.Capital(name)} · {n}", null, 13, 700));
        }
        if (known.Traits.Count > 0) col.Add(Ui.Lines(string.Join(" · ", known.Traits), Look.Muted, 12));
        if (known.Text != "") col.Add(Symbols.Text(known.Text));
        pane.Show(known.Image == "" ? null : known.Image, [.. col]);
    }

    /// <summary>A pile's orders beside its own: what a card is sorted by, and the heading it stands under (empty: none).</summary>
    public static (string Id, string Name, Func<TableCard, IComparable> By, Func<TableCard, string> Heading)[] Sorts(Catalog cards)
    {
        string House(TableCard c) => string.Join(" / ", (c.Houses.Count > 0 ? c.Houses : cards.Find(c.Id)?.Houses ?? []).Select(Names.House)) is { Length: > 0 } h ? h : "None";
        string Type(TableCard c) => c.Type != "" ? c.Type : cards.Find(c.Id)?.Type ?? "Other";
        return
        [
            ("name", "Name", c => Catalog.Plain(NameOf(c, cards)), _ => ""), ("house", "House", House, House),
            ("type", "Type", c => Array.IndexOf(Names.Types, Type(c)), Type), ("power", "Power", c => -(cards.Find(c.Id)?.Power ?? 0), _ => ""),
        ];
    }

    public static string NameOf(TableCard? c, Catalog cards) => c is null ? "" : c.Name != "" ? c.Name : cards.NameOf(c.Id);

    /// <summary>The big moment of a forged key, on the side of the player who forged it: 1 for the viewer's, -1 for the other's.</summary>
    public static IEnumerable<(int Side, Color Color)> Forged(IEnumerable<Event> events, int me) =>
        events.Where(e => e.Kind == "forge").Select(e => (e.Data["seat"].Int == me ? 1 : -1, Plate.Ink(e.Data["key"].Str.ToLowerInvariant())));
}

/// <summary>Æmber flying between a card and a pool, or between the pools. Lies over the table.</summary>
partial class AemberFlight : Control
{
    /// <summary>The middle of a card or of a player's pool ("pool0") on the screen, null when it can't be seen.</summary>
    readonly Func<string, Vector2?> _spot = _ => null;
    public AemberFlight() { }
    public AemberFlight(Func<string, Vector2?> spot) { _spot = spot; MouseFilter = MouseFilterEnum.Ignore; this.Fill(); }

    /// <summary>Seconds until the last gem for this seat has landed.</summary>
    public static float Landing(IEnumerable<Gem> gems, int seat) => gems.Where(g => g.To == "pool" + seat).Select(g => Playback.Flight + (Math.Min(6, Math.Abs(g.Amount)) - 1) * 28f).DefaultIfEmpty(0).Max() / 1000 / (float)Settings.Speed;

    public void Fly(IEnumerable<Gem> gems)
    {
        var (time, middle) = (Playback.Flight / 1000f / (float)Settings.Speed, GlobalPosition + Size / 2);
        foreach (var g in gems)
        {
            Vector2? a = _spot(g.From), b = _spot(g.To);
            if (a is null && b is null) continue;
            var from = a ?? middle;
            var to = b ?? from + new Vector2(0, from.Y > middle.Y ? -90 : 90);
            var lift = Math.Min(120, from.DistanceTo(to) * .22f);
            for (var n = 0; n < Math.Min(6, Math.Abs(g.Amount)); n++)
            {
                var gem = new Stone { Texture = Symbols.Get("aember", 26), Size = new(26, 26), PivotOffset = new(13, 13), MouseFilter = MouseFilterEnum.Ignore, Modulate = Colors.Transparent, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
                AddChild(gem);
                void At(float t)
                {
                    // It rises from its card, goes over in a curve, and sinks into the pool.
                    var way = Mathf.SmoothStep(.1f, 1, t);
                    var p = from.Lerp(to, way) - new Vector2(0, lift * 4 * way * (1 - way) + 8 * Math.Min(1, t * 6) * (1 - way));
                    gem.GlobalPosition = p - new Vector2(13, 13);
                    gem.Scale = Vector2.One * (t < .18f ? Mathf.Lerp(.4f, 1.15f, t / .18f) : t < .55f ? 1.18f : Mathf.Lerp(1.18f, .7f, (t - .55f) / .45f));
                    gem.Modulate = Colors.White.A(Math.Min(1, t / .18f) * (b is null && t > .55f ? (1 - t) / .45f : 1));
                }
                var tween = gem.CreateTween();
                if (n > 0) tween.TweenInterval(n * .028f / (float)Settings.Speed);
                tween.TweenMethod(Callable.From<float>(At), 0f, 1f, time);
                tween.TweenCallback(Callable.From(gem.QueueFree));
            }
        }
    }

    sealed partial class Stone : TextureRect
    {
        static readonly StyleBoxFlat Glow = new() { DrawCenter = false, ShadowColor = new(new Color("f5b83d"), .5f), ShadowSize = 10, CornerRadiusTopLeft = 10, CornerRadiusTopRight = 10, CornerRadiusBottomLeft = 10, CornerRadiusBottomRight = 10 };
        public override void _Draw() => DrawStyleBox(Glow, new Rect2(Vector2.Zero, Size).Grow(-7));
    }
}
