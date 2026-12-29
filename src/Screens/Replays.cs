using Godot;

namespace Omnigrave.Screens;

/// <summary>Every kept duel, all games.</summary>
public partial class Replays : Screen
{
    public override void Build() => AddChild(Ui.Pad(Ui.Panel("Replays", new Control()), 16, 6, 16, 16).Fill());
}
