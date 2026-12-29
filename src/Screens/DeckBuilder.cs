using Godot;

namespace Omnigrave.Screens;

/// <summary>Card, library and deck side by side. Parts[0] is the deck's id, or new.</summary>
public partial class DeckBuilder : Screen
{
    public override void Build() => AddChild(Ui.Pad(Ui.Panel("Deck", new Control()), 16, 6, 16, 16).Fill());
}
