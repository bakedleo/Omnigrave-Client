using Godot;

namespace Omnigrave.Screens;

/// <summary>The player's decks of a game.</summary>
public partial class Decks : Screen
{
    public override void Build() => AddChild(Ui.Pad(Ui.Panel("Decks", new Control()), 16, 6, 16, 16).Fill());
}
