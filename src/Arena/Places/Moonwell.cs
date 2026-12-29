using Godot;

namespace Omnigrave.Arenas;

public sealed class Moonwell : Place
{
    public override void Build(ArenaView v)
    {
        new Reach().Leaves(-6.4f, 5.2f, 0x35607a, 6).Leaves(7.6f, 2.6f, 0x274e66, 4)
            .Motes(9, Reach.Down(), .05f, 0xf3b4c6, 0xfbd9e2, 2.1f, Reach.Shape.Leaf, true).Motes(5, Reach.Up(1.6f), .07f, 0x9fd86a, 0xeaffb0, .9f).Show(v);
    }
}
