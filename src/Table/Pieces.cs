using Godot;

namespace Omnigrave.Tables;

/// <summary>A place of the table: a zone of the layout, which one of a row, and whose (1 the viewer's, -1 the other player's). `On` is the card a hand card is dropped on.</summary>
public readonly record struct Spot(string Zone, int Index = 0, int Side = 1, string? On = null)
{
    /// <summary>Anywhere on the viewer's side.</summary>
    public static readonly Spot Table = new("table");
}

/// <summary>One card, pile or card back on the table. The game makes the whole list anew for each board; the table finds out what changed.</summary>
public sealed record Piece(string Key, string Zone, int Side)
{
    /// <summary>The place in a row; in a flow row the order.</summary>
    public int Slot { get; init; }
    public string Name { get; init; } = "";
    /// <summary>Paths of its picture, large and small. Both empty: a card back, or a blank with its name.</summary>
    public string Image { get; init; } = "";
    public string Small { get; init; } = "";
    /// <summary>The path of its own card back. Empty: the table's.</summary>
    public string Back { get; init; } = "";
    /// <summary>Lies face down (or shows its back to the viewer in a hand).</summary>
    public bool Down { get; init; }
    /// <summary>Turned sideways: Defense Position, rested, exhausted.</summary>
    public bool Turned { get; init; }
    /// <summary>What stands beside it on the felt: "2500 / 2100", "Deck 31".</summary>
    public string Title { get; init; } = "";
    /// <summary>The end of the words, in red: a stat that damage has lowered.</summary>
    public string Hurt { get; init; } = "";
    /// <summary>Armor: a number on a small shield after the words.</summary>
    public int Guard { get; init; }
    /// <summary>The words name its place and are cut into the table, as those of a pile are.</summary>
    public bool Engraved { get; init; }
    /// <summary>A pile's cards. It gets as high as that.</summary>
    public int Count { get; init; } = 1;
    /// <summary>Lies under this card. Where it has to lie apart, a line ties it to that card.</summary>
    public string? Host { get; init; }
    /// <summary>It can be used now.</summary>
    public bool Ready { get; init; }
    public bool Picked { get; init; }
    /// <summary>Marked: a link's card pointed at, or what the question is about.</summary>
    public bool Hint { get; init; }
    public bool Dim { get; init; }
    public bool Attacking { get; init; }
    public bool Defending { get; init; }
    /// <summary>Its numbers on the chain.</summary>
    public IReadOnlyList<int> Steps { get; init; } = [];
    /// <summary>The cards it aims at from the chain, by key: an arrow goes to each.</summary>
    public IReadOnlyList<string> Links { get; init; } = [];
    /// <summary>Counters and the like, on the card: "3 Counters". Short.</summary>
    public IReadOnlyList<string> Marks { get; init; } = [];
    /// <summary>The same in a few letters, for a place without room for the whole words.</summary>
    public IReadOnlyList<string> Brief { get; init; } = [];
    /// <summary>How the attack would end: words over the card, and whether they are good (1), bad (-1) or neither.</summary>
    public string Note { get; init; } = "";
    public int NoteTone { get; init; }
}

/// <summary>A card's way from one place to another, by the keys the table draws. `Quiet`: only its key changed, as a hand closes up.</summary>
public sealed record Move(string From, string To, bool Quiet = false);

/// <summary>An attack that lands with this board. Without `To` it strikes the other player.</summary>
public sealed record Blow(string From, string? To);

/// <summary>Words at a zone. In a flow row they stand in its corner.</summary>
public sealed record ZoneName(string Zone, int Side, string Text, int Index = 0);

/// <summary>A picture in place of the cloth. One fills the table; one of each side each its half. `Crop` is the part of it to show, 0 to 1.</summary>
public sealed record Playmat(string Image, int Side, Rect2 Crop);

/// <summary>Everything on the table for one board.</summary>
public sealed class Laid
{
    public List<Piece> Pieces = [];
    public List<Move> Moves = [];
    public List<Blow> Blows = [];
    /// <summary>The places a click may pick now.</summary>
    public List<Spot> Open = [];
    public List<ZoneName> Names = [];
    public List<Playmat> Mats = [];
    /// <summary>What happens on the way to this board, in order, for the effects.</summary>
    public List<Fx> Effects = [];
    /// <summary>Nothing moves: the first board, another game, an undo.</summary>
    public bool Fresh;
}
