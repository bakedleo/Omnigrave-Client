using Godot;

namespace Omnigrave.Arenas;

/// <summary>
/// What data can't say about one arena: water, special skies, fish, small life. A class of the arena's name in src/Arena/Places, listed in <see cref="Of"/>.
/// Everything is in arena axes under <see cref="ArenaView.World"/>: x right, y away from the player, z up.
/// </summary>
public abstract class Place
{
    /// <summary>Adds nodes to the arena after its data was built. Runs again when the quality changes.</summary>
    public abstract void Build(ArenaView v);
    /// <summary>Every frame, with the arena's own clock (it stands still in a calm scene).</summary>
    public virtual void Tick(double time) { }

    static readonly Dictionary<string, Func<Place>> Known = [];
    static Place()
    {
        // One line for each arena, in the order of the picker.
    }
    public static Place? Of(string id) => Known.TryGetValue(id, out var make) ? make() : null;
}
