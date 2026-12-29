using Godot;

namespace Omnigrave.Screens;

/// <summary>A game's first page: decks, recent duels, this week, friends, create a lobby.</summary>
public partial class Home : Screen
{
    public override void Build() => AddChild(Ui.Pad(Ui.Panel("Home", new Control()), 16, 6, 16, 16).Fill());
}
