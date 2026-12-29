using Godot;

namespace Omnigrave.Duel;

/// <summary>A duel at the table. Parts[0] is the room.</summary>
public partial class DuelScreen : Screen
{
    public override Behind Stage => Behind.None;
    public override void Build() { }
}
