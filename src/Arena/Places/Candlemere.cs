using Godot;

namespace Omnigrave.Arenas;

public sealed partial class Candlemere : Place
{
    public override void Build(ArenaView v)
    {
        new Reach().Lattice(3.6f, 5.4f, 0x2f3e70, 4.6f).Lamp(-7.6f, 5.4f, 0x7a4a18).Lamp(7.8f, 4.6f, 0x5c3812, 1.8f).Motes(11, Reach.Up(1.8f), .05f, 0x8a5a1c, 0xffdf90, 1.7f, Reach.Shape.Star).Show(v);
    }
}
