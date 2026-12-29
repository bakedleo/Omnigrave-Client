using Godot;

namespace Omnigrave.Arenas;

/// <summary>
/// What data can't say about one arena: water, special skies, fish, small life. A class of the arena's name in src/Arena/Places, listed in <see cref="Of"/>.
/// Everything is in arena axes under <see cref="ArenaView.World"/>: x right, y away from the player, z up.
/// </summary>
public abstract class Place
{
    /// <summary>
    /// Parts of the data, by name, whose colour comes from a shader: ["deck"] = "arenas/corsair_deck" for shaders/arenas/corsair_deck.gdshaderinc with
    /// void surface(vec3 at, vec3 n, vec2 uv, inout vec3 base, inout vec3 glow, inout float rough). It is lit and shaded like everything painted.
    /// A figure's file has void pelt(vec3 at, inout vec3 base) instead, `at` being the place before any motion. All can ask for QUALITY (0 to 3), and LOW is defined at the lowest.
    /// The ground the cards lie on is ["cloth"]; `sight` is where the eye is, from there. With #define BENDS the file also gives vec2 bend(vec2 p), a shift of the picture.
    /// </summary>
    public virtual Dictionary<string, string> Surfaces => [];
    /// <summary>The many crowns of a wood throw shadows too. Costly: every leaf is cut out of its picture once more.</summary>
    public virtual bool CrownsCast => true;
    /// <summary>Leaves close by throw the shadow of the whole picture instead of cutting every leaf out once more.</summary>
    public virtual bool WholeShade => false;
    /// <summary>Parts of the data, by name, that this class draws in its own way instead.</summary>
    public virtual HashSet<string> Leaves => [];
    /// <summary>Adds nodes to the arena after its data was built. Runs again when the quality changes.</summary>
    public abstract void Build(ArenaView v);
    /// <summary>Every frame, with the arena's own clock (it stands still in a calm scene).</summary>
    public virtual void Tick(double time) { }

    static readonly Dictionary<string, Func<Place>> Known = [];
    static Place()
    {
        // One line for each arena, in the order of the picker.
        Known["moonwell"] = () => new Moonwell();
        Known["cinder"] = () => new Cinder();
        Known["lanternwick"] = () => new Lanternwick();
        Known["badger"] = () => new Badger();
        Known["astral"] = () => new Astral();
        Known["candlemere"] = () => new Candlemere();
        Known["pearlwater"] = () => new Pearlwater();
        Known["corsair"] = () => new Corsair();
    }
    public static Place? Of(string id) => Known.TryGetValue(id, out var make) ? make() : null;
}
