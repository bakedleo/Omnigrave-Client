using Godot;

namespace Omnigrave.Arenas;

public sealed class Cinder : Place
{
    public override void Build(ArenaView v)
    {
        new Reach().Embers(0x8a2a08).Fire(-6.6f, 5.6f, 0x5a1c06, 2.6f).Fire(6.6f, 5.6f, 0x5a1c06, 2.6f).Sparks(8, -1, 3.6f).Sparks(8, 1, 3.6f).Show(v);
    }
}
